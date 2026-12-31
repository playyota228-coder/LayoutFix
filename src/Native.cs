// Windows calls used by LayoutFix. There is nothing for the network here.
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace LayoutFix
{
    static class Native
    {
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] public struct KeyInfo { public int Vk, Scan, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct GuiInfo { public int Size, Flags; public IntPtr Active, Focus, Capture, Menu, MoveSize, Caret; public Rect CaretRect; }
        [StructLayout(LayoutKind.Sequential)] public struct MonitorInfo { public int Size; public Rect All, Work; public int Flags; }
        [StructLayout(LayoutKind.Sequential)] public struct Msg { public IntPtr Hwnd; public uint Id; public IntPtr W, L; public uint Time; public int X, Y; }
        // the mouse part is the largest one of the union, it gives the structure its right size
        [StructLayout(LayoutKind.Sequential)] public struct MouseInput { public int X, Y, Data, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] public struct KeyInput { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)] public struct Both { [FieldOffset(0)] public MouseInput Mouse; [FieldOffset(0)] public KeyInput Key; }
        [StructLayout(LayoutKind.Sequential)] public struct Input { public int Type; public Both Data; }

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] public static extern int GetMessage(out Msg m, IntPtr h, uint a, uint b);
        [DllImport("user32.dll")] public static extern bool PeekMessage(out Msg m, IntPtr h, uint a, uint b, uint remove);
        [DllImport("user32.dll")] public static extern IntPtr DispatchMessage(ref Msg m);
        [DllImport("user32.dll")] public static extern bool PostThreadMessage(uint thread, uint id, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint id, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, Input[] list, int size);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
        [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
        [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] public static extern int GetKeyboardLayoutList(int n, IntPtr[] list);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo i);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("imm32.dll")] public static extern IntPtr ImmGetDefaultIMEWnd(IntPtr h);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr p, int flags, StringBuilder s, ref int n);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);

        public static readonly IntPtr Mark = (IntPtr)0x4C464958;      // our own events carry this number, the hook lets them pass

        public static Input[] ToInput(Ev[] events)
        {
            var a = new Input[events.Length];
            for (int i = 0; i < a.Length; i++)
            {
                a[i].Type = 1;
                a[i].Data.Key = new KeyInput { Vk = events[i].Vk, Scan = events[i].Scan, Flags = events[i].Flags, Extra = Mark };
            }
            return a;
        }
        public static string ClassOf(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
        public static string ProgramOf(uint id)
        {
            IntPtr p = OpenProcess(0x1000, false, id); if (p == IntPtr.Zero) return "";
            try { var s = new StringBuilder(600); int n = 600; return QueryFullProcessImageName(p, 0, s, ref n) ? System.IO.Path.GetFileName(s.ToString()) : ""; } finally { CloseHandle(p); }
        }
    }
}
