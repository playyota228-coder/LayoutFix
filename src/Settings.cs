// Settings and exceptions in %APPDATA%\LayoutFix. Typed text is never written anywhere.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace LayoutFix
{
    sealed class Settings
    {
        public bool On = true, Automatic = true, Seen; public int ConsolePause = 40;
        public List<string> Silent = new List<string>("KeePass.exe KeePassXC.exe 1Password.exe Bitwarden.exe mstsc.exe vmware.exe vmconnect.exe VirtualBoxVM.exe AnyDesk.exe TeamViewer.exe RobloxPlayerBeta.exe".Split(' '));
        public List<string> Exceptions = new List<string>();
        static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LayoutFix");
        static readonly string file = Path.Combine(folder, "settings.txt"), words = Path.Combine(folder, "exceptions.txt");
        readonly object gate = new object();

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (File.Exists(file))
                    foreach (string l in File.ReadAllLines(file, Encoding.UTF8))
                    {
                        int q = l.IndexOf('='); if (q < 0) continue; string k = l.Substring(0, q), v = l.Substring(q + 1); int n;
                        if (k == "on") s.On = v != "0"; else if (k == "automatic") s.Automatic = v != "0"; else if (k == "seen") s.Seen = v != "0";
                        else if (k == "consolepause") { if (int.TryParse(v, out n)) s.ConsolePause = Math.Max(0, Math.Min(300, n)); }
                        else if (k == "silent") s.Silent = v.Split('|').Where(x => x.Length > 0).ToList();
                    }
                if (File.Exists(words)) s.Exceptions = File.ReadAllLines(words, Encoding.UTF8).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            }
            catch (Exception) { }
            return s;
        }
        public void Save()
        {
            lock (gate)
                try
                {
                    Directory.CreateDirectory(folder);
                    File.WriteAllLines(file, new[] { "on=" + (On ? 1 : 0), "automatic=" + (Automatic ? 1 : 0), "seen=" + (Seen ? 1 : 0), "consolepause=" + ConsolePause, "silent=" + string.Join("|", Silent) }, Encoding.UTF8);
                    File.WriteAllLines(words, Exceptions, Encoding.UTF8);
                }
                catch (Exception) { }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool StartsWithWindows
        {
            get { try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("LayoutFix") != null; } catch (Exception) { return false; } }
            set
            {
                try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) if (value) k.SetValue("LayoutFix", "\"" + System.Windows.Forms.Application.ExecutablePath + "\""); else k.DeleteValue("LayoutFix", false); }
                catch (Exception) { }
            }
        }
    }
}
