// Listens to the keyboard. One thread owns the hooks and answers at once, another one sends repairs.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace LayoutFix
{
    sealed class Hook
    {
        readonly Pump pump; readonly Native.HookProc onKey, onMouse; readonly AutoResetEvent work = new AutoResetEvent(false);
        IntPtr keys, mouse; uint thread; volatile int lastKey; readonly ManualResetEvent ready = new ManualResetEvent(false);
        const uint Install = 0x8001, Remove = 0x8002, MouseOn = 0x8003, MouseOff = 0x8004;

        public Hook(Pump p)
        {
            pump = p; onKey = OnKey; onMouse = OnMouse; pump.WorkReady = delegate { work.Set(); };
            var send = new Thread(delegate() { for (;;) { work.WaitOne(); pump.Work(); } }) { IsBackground = true, Name = "sending", Priority = ThreadPriority.AboveNormal }; send.Start();
            var hook = new Thread(Loop) { IsBackground = true, Name = "hook", Priority = ThreadPriority.Highest }; hook.Start(); ready.WaitOne();
        }
        public void Start() { Post(Install); }
        public void Stop() { Post(Remove); }
        /// <summary>Windows drops a hook silently when the computer was too busy once. Put it back while nobody types.</summary>
        public void Refresh() { if (unchecked(Environment.TickCount - lastKey) > 10000) Post(Install); }
        void Post(uint m) { Native.PostThreadMessage(thread, m, IntPtr.Zero, IntPtr.Zero); }

        void Loop()
        {
            Native.Msg m; Native.PeekMessage(out m, IntPtr.Zero, 0, 0, 0); thread = Native.GetCurrentThreadId(); ready.Set();
            while (Native.GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
            {
                if (m.Hwnd != IntPtr.Zero) { Native.DispatchMessage(ref m); continue; }
                IntPtr me = Native.GetModuleHandle(null);
                if (m.Id == Install) { if (keys != IntPtr.Zero) Native.UnhookWindowsHookEx(keys); keys = Native.SetWindowsHookEx(13, onKey, me, 0); }
                else if (m.Id == Remove) { if (keys != IntPtr.Zero) Native.UnhookWindowsHookEx(keys); keys = IntPtr.Zero; DropMouse(); pump.Forget(); }
                else if (m.Id == MouseOn) { if (mouse == IntPtr.Zero) mouse = Native.SetWindowsHookEx(14, onMouse, me, 0); }
                else if (m.Id == MouseOff) DropMouse();
            }
        }
        void DropMouse() { if (mouse != IntPtr.Zero) Native.UnhookWindowsHookEx(mouse); mouse = IntPtr.Zero; }

        IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code < 0) return Native.CallNextHookEx(keys, code, w, l);
            var k = (Native.KeyInfo)Marshal.PtrToStructure(l, typeof(Native.KeyInfo));
            if (k.Extra == Native.Mark) return Native.CallNextHookEx(keys, code, w, l);
            bool eat = false;
            try
            {
                if ((k.Flags & 0x10) != 0) { if ((k.Flags & 0x80) == 0) pump.Forget(); }        // another program is typing: not our business
                else
                {
                    lastKey = Environment.TickCount;
                    eat = pump.Event(new Raw { Vk = k.Vk, Scan = k.Scan & 0xFF, Ext = (k.Flags & 1) != 0, Up = (k.Flags & 0x80) != 0, Caps = (Native.GetKeyState(0x14) & 1) != 0 });
                    if (mouse == IntPtr.Zero && pump.HasText) Post(MouseOn);
                }
            }
            catch (Exception) { }
            return eat ? (IntPtr)1 : Native.CallNextHookEx(keys, code, w, l);
        }
        // the mouse is heard only while there is an unfinished line, and only its buttons matter
        IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            int m = (int)w; if (code >= 0 && (m == 0x201 || m == 0x204 || m == 0x207 || m == 0x20B)) { try { pump.Forget(); } catch (Exception) { } Post(MouseOff); }
            return Native.CallNextHookEx(mouse, code, w, l);
        }
    }
}
