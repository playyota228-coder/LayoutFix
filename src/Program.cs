// LayoutFix: a small tray program that repairs text typed in the wrong keyboard layout (Russian and English).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("LayoutFix")]
[assembly: AssemblyProduct("LayoutFix")]
[assembly: AssemblyDescription("Repairs text typed in the wrong keyboard layout")]
[assembly: AssemblyCopyright("MIT License")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace LayoutFix
{
    static class Program
    {
        public const string Version = "1.0";

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest") return SelfTest.Run();
            bool first;
            using (new Mutex(true, "LayoutFix.OneCopy", out first))
            {
                if (!first) return 0;
                Native.SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                using (var tray = new Tray()) Application.Run(tray);
            }
            return 0;
        }
        /// <summary>The first decisions are slow because .NET compiles the code then. Better now than at the first word of the person.</summary>
        public static void WarmUp(Model m)
        {
            var e = new Engine(m); foreach (Lang l in new[] { Lang.En, Lang.Ru }) foreach (char c in "ghbdtn rjynhjkkth f bvtyyj~ ntrcn/ ") { Stroke s; if (c == ' ') e.End(Boundary.Space); else if (Keys47.Find(c, Lang.En, out s)) e.Key(s, l, false); }
            e.Pause(); e.Backspace(); e.Reset(true);
        }
        public static Model LoadModel() { using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("model.bin")) return new Model(s); }
    }

    sealed class Tray : ApplicationContext
    {
        readonly Settings set = Settings.Load(); readonly Desk desk = new Desk(); readonly Pump pump; readonly Hook hook;
        readonly NotifyIcon icon = new NotifyIcon(); readonly MenuItem on, automatic, start; readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); Form open;

        public Tray()
        {
            Model model = Program.LoadModel(); Program.WarmUp(model); var engine = new Engine(model); pump = new Pump(engine, desk) { ConsolePause = set.ConsolePause };
            foreach (string w in set.Exceptions) engine.Exceptions.Add(w);
            engine.ExceptionChanged += delegate { var copy = engine.Exceptions.ToList(); ThreadPool.QueueUserWorkItem(delegate { set.Exceptions = copy; set.Save(); }); };
            desk.Silent = new HashSet<string>(set.Silent, StringComparer.OrdinalIgnoreCase); hook = new Hook(pump);

            on = new MenuItem(Texts.On, delegate { set.On = !set.On; Apply(true); });
            automatic = new MenuItem(Texts.Automatic, delegate { set.Automatic = !set.Automatic; Apply(true); });
            start = new MenuItem(Texts.Start, delegate { Settings.StartsWithWindows = !Settings.StartsWithWindows; });
            var menu = new ContextMenu(new[] { on, automatic, start, new MenuItem("-"),
                new MenuItem(Texts.Silent, delegate { Edit(Texts.Silent, Texts.SilentHelp, set.Silent, delegate(List<string> l) { set.Silent = l; desk.Silent = new HashSet<string>(l, StringComparer.OrdinalIgnoreCase); }); }),
                new MenuItem(Texts.Exceptions, delegate { Edit(Texts.Exceptions, Texts.ExceptionsHelp, set.Exceptions, delegate(List<string> l) { set.Exceptions = l; lock (pump.Gate) { engine.Exceptions.Clear(); foreach (string w in l) engine.Exceptions.Add(w); } }); }),
                new MenuItem("-"), new MenuItem(Texts.About, delegate { MessageBox.Show(Texts.AboutText, "LayoutFix"); }), new MenuItem(Texts.Exit, delegate { ExitThread(); }) });
            menu.Popup += delegate { start.Checked = Settings.StartsWithWindows; };
            icon.ContextMenu = menu; icon.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { set.On = !set.On; Apply(true); } };
            Apply(false); icon.Visible = true; timer.Interval = 60000; timer.Tick += delegate { if (set.On) hook.Refresh(); }; timer.Start();
            if (Desk.Find(Lang.Ru) == IntPtr.Zero || Desk.Find(Lang.En) == IntPtr.Zero) icon.ShowBalloonTip(8000, "LayoutFix", Texts.NoLayout, ToolTipIcon.Warning);
            else if (!set.Seen) { set.Seen = true; set.Save(); icon.ShowBalloonTip(6000, "LayoutFix", Texts.Hello, ToolTipIcon.None); }
        }
        void Apply(bool save)
        {
            on.Checked = set.On; automatic.Checked = set.Automatic; automatic.Enabled = set.On;
            lock (pump.Gate) { pump.On = set.On; pump.Automatic = set.Automatic; }
            if (set.On) hook.Start(); else hook.Stop();
            Icon old = icon.Icon; int s = SystemInformation.SmallIconSize.Width; using (Bitmap b = Look.Draw(s, set.On)) icon.Icon = Icon.FromHandle(b.GetHicon());
            if (old != null) { Native.DestroyIcon(old.Handle); old.Dispose(); }
            icon.Text = set.On ? Texts.TipOn : Texts.TipOff; if (save) set.Save();
        }
        void Edit(string title, string help, List<string> list, Action<List<string>> done)
        {
            if (open != null) { open.Activate(); return; }
            var f = new Form { AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi, Text = "LayoutFix: " + title.TrimEnd('.'), ClientSize = new Size(420, 380), StartPosition = FormStartPosition.CenterScreen, MinimizeBox = false, MaximizeBox = false, Font = new Font("Segoe UI", 10f), Icon = icon.Icon, Padding = new Padding(12), TopMost = true };
            var box = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Dock = DockStyle.Fill, Text = string.Join("\r\n", list) };
            var top = new Label { Text = help, Dock = DockStyle.Top, Height = 66 };
            var row = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 0) };
            var no = new Button { Text = Texts.Cancel, DialogResult = DialogResult.Cancel, AutoSize = true }; var yes = new Button { Text = Texts.Save, AutoSize = true };
            yes.Click += delegate { done(box.Lines.Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList()); set.Save(); f.Close(); };
            no.Click += delegate { f.Close(); };
            row.Controls.Add(no); row.Controls.Add(yes); f.Controls.Add(box); f.Controls.Add(top); f.Controls.Add(row); f.CancelButton = no; f.FormClosed += delegate { open = null; }; open = f; f.Show(); box.Select(box.TextLength, 0);
        }
        protected override void ExitThreadCore() { hook.Stop(); Thread.Sleep(50); icon.Visible = false; timer.Stop(); base.ExitThreadCore(); }
        protected override void Dispose(bool all) { if (all) { icon.Dispose(); timer.Dispose(); } base.Dispose(all); }
    }

    /// <summary>LayoutFix.exe --selftest: no hook, no window, nothing is sent. Prints the result when the output goes to a file or a pipe.</summary>
    static class SelfTest
    {
        public static int Run()
        {
            int bad = 0; Action<string, bool> ok = delegate(string name, bool good) { if (!good) bad++; Console.WriteLine((good ? "ok   " : "BAD  ") + name); };
            try
            {
                Model m = Program.LoadModel(); ok("model: " + m.En.WordCount + " English and " + m.Ru.WordCount + " Russian words", m.En.WordCount > 40000 && m.Ru.WordCount > 40000);
                var e = new Engine(m); Repair r = null; string screen = "";
                foreach (char c in "ghbdtn") { Stroke s; Keys47.Find(c, Lang.En, out s); r = e.Key(s, Lang.En, false); if (r != null) break; screen += c; }
                if (r == null) r = e.End(Boundary.Space); ok("a word is repaired", r != null && r.Backspaces == screen.Length && "привет".StartsWith(r.Text));
                bool drawn = true; foreach (int size in new[] { 16, 20, 24, 32, 48 }) foreach (bool on in new[] { true, false }) using (Bitmap b = Look.Draw(size, on)) { int n = 0; for (int x = 0; x < size; x++) for (int y = 0; y < size; y++) if (b.GetPixel(x, y).A > 200) n++; drawn &= n > size * size / 2; } ok("the icon is drawn", drawn);
                bool was = Texts.Russian; Texts.Russian = false; string[] en = Texts.All; Texts.Russian = true; string[] ru = Texts.All; Texts.Russian = was;
                ok("texts in two languages", en.Length == ru.Length && en.All(x => x.Length > 0 && !x.Any(c => c >= 'а' && c <= 'я')) && ru.All(x => x.Any(c => c >= 'а' && c <= 'я')) && en[7].Length < 64 && ru[7].Length < 64);
                Native.Input[] a = Native.ToInput(Plan.Build(new Repair { Backspaces = 1, Text = "я", Layout = Lang.Ru }, false, 0)[0].Events);
                ok("event list", a.Length == 4 && a[0].Data.Key.Vk == 8 && a[1].Data.Key.Flags == 2 && a[2].Data.Key.Scan == 'я' && a[2].Data.Key.Flags == 4 && a[3].Data.Key.Flags == 6 && a.All(x => x.Type == 1 && x.Data.Key.Extra == Native.Mark));
                ok("size of one event " + Marshal.SizeOf(typeof(Native.Input)), Marshal.SizeOf(typeof(Native.Input)) == (IntPtr.Size == 8 ? 40 : 28));
                var d = new Desk(); d.Refresh(); var w = System.Diagnostics.Stopwatch.StartNew(); bool sh, co; for (int i = 0; i < 1000; i++) { d.Refresh(); d.Modifiers(out sh, out co); Lang? l = d.Layout; } double us = w.Elapsed.TotalMilliseconds; Thread.Sleep(700);
                Console.WriteLine("info active window: console " + d.Console + ", layout " + (d.Layout.HasValue ? d.Layout.Value.ToString() : "unknown") + ", field " + d.Leave + "; reading it takes " + us.ToString("0.0") + " microseconds");
                Console.WriteLine("info keyboards in Windows: Russian " + (Desk.Find(Lang.Ru) != IntPtr.Zero) + ", English " + (Desk.Find(Lang.En) != IntPtr.Zero));
            }
            catch (Exception x) { bad++; Console.WriteLine("BAD  " + x); }
            Console.WriteLine(bad == 0 ? "selftest passed" : "selftest failed: " + bad); Console.Out.Flush(); return bad;
        }
    }
}
