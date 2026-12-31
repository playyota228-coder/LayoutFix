// The real window the person types into: its layout, whether it is a console, a password field, a full screen game or a program from the silent list.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Automation;

namespace LayoutFix
{
    sealed class Desk : IDesk
    {
        sealed class Place { public IntPtr Window, Focus; public uint LayoutThread; public bool Console, Terminal; public volatile bool Portions; public int Asked; public volatile Leave Leave; }

        // editors with a console inside and consoles of other kinds
        static readonly HashSet<string> WithTerminal = new HashSet<string>("Code.exe Code - Insiders.exe Cursor.exe Windsurf.exe WindowsTerminal.exe alacritty.exe wezterm-gui.exe Hyper.exe Tabby.exe kitty.exe".Split(' '), StringComparer.OrdinalIgnoreCase);
        volatile Place place = new Place(); readonly AutoResetEvent ask = new AutoResetEvent(false); IntPtr stuckWindow;
        /// <summary>Programs where LayoutFix does nothing, for example "game.exe".</summary>
        public volatile HashSet<string> Silent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public Desk()
        {
            var t = new Thread(Check) { IsBackground = true, Name = "field check" }; t.SetApartmentState(ApartmentState.MTA); t.Start();
        }

        // ---- quick part, called from the hook ----
        public bool Refresh()
        {
            IntPtr w = Native.GetForegroundWindow(); if (w == place.Window) return false;
            place = Look(w); ask.Set(); return true;
        }
        static Place Look(IntPtr w)
        {
            var p = new Place { Window = w, Focus = w, Leave = Leave.Unknown, Asked = Environment.TickCount }; if (w == IntPtr.Zero) return p;
            string cls = Native.ClassOf(w); p.Console = cls == "ConsoleWindowClass"; p.Terminal = p.Console || cls == "CASCADIA_HOSTING_WINDOW_CLASS" || cls == "mintty" || cls == "PuTTY";
            uint pid;
            if (p.Console)
            {
                // For a console window Windows names the thread of the program inside (cmd, node...), and that thread has no layout.
                // The window really belongs to conhost.exe, and so does its hidden IME window: ask the thread of that one.
                IntPtr ime = Native.ImmGetDefaultIMEWnd(w); p.LayoutThread = ime == IntPtr.Zero ? 0 : Native.GetWindowThreadProcessId(ime, out pid); return p;
            }
            p.Focus = FocusOf(w); p.LayoutThread = Native.GetWindowThreadProcessId(p.Focus, out pid); return p;
        }
        static IntPtr FocusOf(IntPtr w)
        {
            var g = new Native.GuiInfo(); g.Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.GuiInfo));
            return Native.GetGUIThreadInfo(0, ref g) && g.Focus != IntPtr.Zero ? g.Focus : w;
        }
        // after Enter, Tab or a click the next field may be a password: no repairs until it is checked again
        public void Moved() { Place p = place; if (p.Terminal) return; p.Asked = unchecked(Environment.TickCount - 10000); if (p.Leave == Leave.Allowed) p.Leave = Leave.Unknown; }
        public void WordStart()
        {
            Place p = place; int ago = unchecked(Environment.TickCount - p.Asked);
            if (ago < (p.Leave == Leave.Unknown ? 200 : 1500)) return; p.Asked = Environment.TickCount; ask.Set();
        }
        public Leave Leave { get { return place.Leave; } }
        public bool Console { get { Place p = place; return p.Terminal || p.Portions; } }
        public bool SameWindow { get { return Native.GetForegroundWindow() == place.Window; } }
        public Lang? Layout { get { Place p = place; return p.LayoutThread == 0 ? null : ToLang(Native.GetKeyboardLayout(p.LayoutThread)); } }
        /// <summary>The upper half says which keyboard table is used. Only the two standard ones are known here.</summary>
        static Lang? ToLang(IntPtr layout)
        {
            int table = (int)(((long)layout >> 16) & 0xFFFF); if (table == 0x0409) return Lang.En; if (table == 0x0419) return Lang.Ru; return null;
        }
        public static IntPtr Find(Lang l)
        {
            int n = Native.GetKeyboardLayoutList(0, null); var a = new IntPtr[Math.Max(1, n)]; Native.GetKeyboardLayoutList(n, a);
            foreach (IntPtr h in a) if (h != IntPtr.Zero && ToLang(h) == l) return h; return IntPtr.Zero;
        }
        static bool Down(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; }
        public void Modifiers(out bool shift, out bool command) { shift = Down(0x10); command = Down(0x11) || Down(0x12) || Down(0x5B) || Down(0x5C); }

        // ---- sending part, called from the sending thread ----
        public void Send(Ev[] events) { Native.Input[] a = Native.ToInput(events); Native.SendInput((uint)a.Length, a, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.Input))); }
        public void AskLayout(Lang l)
        {
            IntPtr h = Find(l); Place p = place; if (h != IntPtr.Zero) Native.PostMessage(p.Focus, 0x0050, IntPtr.Zero, h);     // WM_INPUTLANGCHANGEREQUEST
        }
        public bool WaitLayout(Lang l)
        {
            Place p = place; int left = stuckWindow == p.Window ? 30 : 250;
            for (; ; left -= 5)
            {
                Lang? now = Layout; if (now == l) { stuckWindow = IntPtr.Zero; return true; }
                if (left <= 0 || Native.GetForegroundWindow() != p.Window) { stuckWindow = p.Window; return false; }
                Sleep(5);
            }
        }
        public void Sleep(int ms) { Native.timeBeginPeriod(1); Thread.Sleep(ms); Native.timeEndPeriod(1); }

        // ---- slow part, its own thread ----
        void Check()
        {
            for (;;)
            {
                ask.WaitOne(); Place p = place; if (p.Window == IntPtr.Zero) continue;
                Leave v; try { v = Judge(p); } catch (Exception) { v = Leave.Unknown; }
                if (place == p) p.Leave = v;
            }
        }
        Leave Judge(Place p)
        {
            uint pid; Native.GetWindowThreadProcessId(p.Window, out pid);
            if (pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id) return Leave.Silent;
            string name = Native.ProgramOf(pid); if (name.Length > 0 && Silent.Contains(name)) return Leave.Silent;
            if (p.Terminal) return Leave.Allowed; p.Portions = WithTerminal.Contains(name);
            if (FullScreen(p.Window)) return Leave.Silent;
            IntPtr focus = FocusOf(p.Window); uint pf; Native.GetWindowThreadProcessId(focus, out pf);
            string inner = pf == pid ? name : Native.ProgramOf(pf); if (inner.Length > 0 && Silent.Contains(inner)) return Leave.Silent;
            p.Focus = focus; p.LayoutThread = Native.GetWindowThreadProcessId(focus, out pf);
            string cls = Native.ClassOf(focus);
            if (cls.IndexOf("edit", StringComparison.OrdinalIgnoreCase) >= 0) return (Native.GetWindowLong(focus, -16) & 0x20) != 0 ? Leave.Silent : Leave.Allowed;      // ES_PASSWORD
            AutomationElement e = AutomationElement.FocusedElement; if (e == null) return Leave.Unknown;
            object secret = e.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty);
            return secret is bool && (bool)secret ? Leave.Silent : Leave.Allowed;
        }
        static bool FullScreen(IntPtr w)
        {
            int state; if (Native.SHQueryUserNotificationState(out state) == 0 && state == 3) return true;         // a full screen Direct3D program
            string cls = Native.ClassOf(w); if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
            int style = Native.GetWindowLong(w, -16); if ((style & 0x01000000) != 0 || (style & 0x00C00000) == 0x00C00000) return false;       // maximized or with a title bar
            var m = new Native.MonitorInfo(); m.Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.MonitorInfo)); Native.Rect r;
            if (!Native.GetWindowRect(w, out r) || !Native.GetMonitorInfo(Native.MonitorFromWindow(w, 2), ref m)) return false;
            return r.L <= m.All.L && r.T <= m.All.T && r.R >= m.All.R && r.B >= m.All.B;
        }
    }
}
