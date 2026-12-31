// LayoutFix core: everything that decides, nothing that talks to Windows. It can be tested without a keyboard.
// C# 5, .NET Framework 4.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace LayoutFix
{
    public enum Lang { En = 0, Ru = 1 }
    public enum Boundary { Space, Enter, Tab }

    /// <summary>One pressed key: its place on the keyboard, not the letter.</summary>
    public struct Stroke
    {
        public byte Key; public bool Shift, Caps;
        public Stroke(byte key, bool shift, bool caps) { Key = key; Shift = shift; Caps = caps; }
    }

    /// <summary>The standard US and Russian layouts, key by key.</summary>
    public static class Keys47
    {
        const string EnLow = "`1234567890-=qwertyuiop[]\\asdfghjkl;'zxcvbnm,./";
        const string EnUp = "~!@#$%^&*()_+QWERTYUIOP{}|ASDFGHJKL:\"ZXCVBNM<>?";
        const string RuLow = "ё1234567890-=йцукенгшщзхъ\\фывапролджэячсмитьбю.";
        const string RuUp = "Ё!\"№;%:?*()_+ЙЦУКЕНГШЩЗХЪ/ФЫВАПРОЛДЖЭЯЧСМИТЬБЮ,";
        const string Fixed = "0123456789/*-+";          // the number pad, the same in both layouts
        const int FixedBase = 100;
        public const int Count = 47;

        /// <summary>Scan code to key number, or -1.</summary>
        public static int FromScan(int scan, bool extended)
        {
            if (extended) return scan == 0x35 ? FixedBase + 10 : -1;
            if (scan == 0x29) return 0;
            if (scan >= 0x02 && scan <= 0x0D) return scan - 1;
            if (scan >= 0x10 && scan <= 0x1B) return scan - 0x10 + 13;
            if (scan == 0x2B) return 25;
            if (scan >= 0x1E && scan <= 0x28) return scan - 0x1E + 26;
            if (scan >= 0x2C && scan <= 0x35) return scan - 0x2C + 37;
            if (scan == 0x37) return FixedBase + 11;
            if (scan == 0x4A) return FixedBase + 12;
            if (scan == 0x4E) return FixedBase + 13;
            return -1;
        }
        /// <summary>Number pad digit (only with Num Lock on).</summary>
        public static byte PadDigit(int digit) { return (byte)(FixedBase + digit); }

        public static char Read(Stroke s, Lang lang)
        {
            if (s.Key >= FixedBase) return Fixed[s.Key - FixedBase];
            char low = lang == Lang.En ? EnLow[s.Key] : RuLow[s.Key];
            bool up = s.Shift;
            if (s.Caps && char.IsLetter(low)) up = !up;
            return up ? (lang == Lang.En ? EnUp[s.Key] : RuUp[s.Key]) : low;
        }
        public static string Read(IList<Stroke> keys, Lang lang)
        {
            var b = new StringBuilder(keys.Count);
            for (int i = 0; i < keys.Count; i++) b.Append(Read(keys[i], lang));
            return b.ToString();
        }
        /// <summary>Which key gives this character. Used by the tests.</summary>
        public static bool Find(char c, Lang lang, out Stroke s)
        {
            string low = lang == Lang.En ? EnLow : RuLow, up = lang == Lang.En ? EnUp : RuUp;
            int i = low.IndexOf(c); if (i >= 0) { s = new Stroke((byte)i, false, false); return true; }
            i = up.IndexOf(c); if (i >= 0) { s = new Stroke((byte)i, true, false); return true; }
            s = new Stroke(); return false;
        }
    }

    /// <summary>How plausible a word is in one language: known words, known words with one slip, letter triples.</summary>
    public sealed class LangModel
    {
        readonly string abc; readonly int size; readonly byte[] tri;
        readonly string[] words; readonly float[] prob; readonly double[] sum;
        const double Known = 0.90, Slip = 0.05, Free = 0.05;

        public LangModel(BinaryReader r, string alphabet)
        {
            abc = alphabet; size = r.ReadByte();
            if (size != abc.Length + 1) throw new InvalidDataException("model alphabet");
            tri = r.ReadBytes(size * size * size);
            int n = r.ReadInt32(); words = new string[n]; prob = new float[n]; sum = new double[n + 1];
            var cur = new char[64];
            for (int i = 0; i < n; i++)
            {
                int same = r.ReadByte(), rest = r.ReadByte();
                for (int k = 0; k < rest; k++) cur[same + k] = (char)r.ReadByte();
                words[i] = new string(cur, 0, same + rest);
                prob[i] = (float)Math.Exp(-r.ReadByte() / 8.0); sum[i + 1] = sum[i] + prob[i];
            }
        }
        public int WordCount { get { return words.Length; } }

        /// <summary>Letters to alphabet indexes; null when something is not a letter of this language.</summary>
        public string Code(string word)
        {
            var c = new char[word.Length];
            for (int i = 0; i < c.Length; i++)
            {
                char ch = char.ToLowerInvariant(word[i]); if (ch == 'ё') ch = 'е';
                int k = abc.IndexOf(ch); if (k < 0) return null; c[i] = (char)(k + 1);
            }
            return new string(c);
        }
        public bool IsLetter(char ch) { ch = char.ToLowerInvariant(ch); return ch == 'ё' ? abc[0] == 'а' : ch != '\'' && abc.IndexOf(ch) >= 0; }

        int Lower(string w)
        {
            int lo = 0, hi = words.Length;
            while (lo < hi) { int m = (lo + hi) >> 1; if (string.CompareOrdinal(words[m], w) < 0) lo = m + 1; else hi = m; }
            return lo;
        }
        public double KnownP(string code) { int i = Lower(code); return i < words.Length && words[i] == code ? prob[i] : 0; }
        public double PrefixP(string code) { return sum[Lower(code + "\uffff")] - sum[Lower(code)]; }

        double TriLog(string c, bool whole)
        {
            int x = 0, y = 0; double s = 0;
            for (int i = 0; i < c.Length; i++) { int z = c[i]; s -= tri[(x * size + y) * size + z] / 16.0; x = y; y = z; }
            return whole ? s - tri[(x * size + y) * size] / 16.0 : s;
        }
        // probability that this is a known word typed with one slip: two letters swapped, one lost, one extra, one wrong
        double SlipP(string c)
        {
            int n = c.Length; if (n < 4 || n > 24) return 0;
            double p = 0; int letters = size - 1; var b = new char[n + 1];
            for (int i = 0; i + 1 < n; i++)
                if (c[i] != c[i + 1]) { c.CopyTo(0, b, 0, n); b[i] = c[i + 1]; b[i + 1] = c[i]; p += 0.3 / n * KnownP(new string(b, 0, n)); }
            for (int i = 0; i < n; i++) p += 0.2 / n / letters * KnownP(c.Remove(i, 1)) * (i > 0 && c[i] == c[i - 1] ? 12 : 1);
            for (int i = 0; i <= n; i++)
            {
                if (i > 0 && !HasPrefix(c, i)) break;           // no word starts with the first i letters
                c.CopyTo(0, b, 0, i); c.CopyTo(i, b, i + 1, n - i);
                for (int k = 1; k <= letters; k++) { b[i] = (char)k; p += 0.25 / n * KnownP(new string(b, 0, n + 1)); }
                if (i == n) break;
                c.CopyTo(0, b, 0, n);
                for (int k = 1; k <= letters; k++) if (c[i] != k) { b[i] = (char)k; p += 0.25 / n / letters * KnownP(new string(b, 0, n)); }
            }
            return p;
        }
        bool HasPrefix(string c, int n) { string p = c.Substring(0, n); int i = Lower(p); return i < words.Length && words[i].StartsWith(p, StringComparison.Ordinal); }

        /// <summary>log P(word), or log P(a word that starts like this).</summary>
        public double WordLog(string code, bool whole)
        {
            if (code.Length == 0) return whole ? -3 : 0;
            double free = Free * Math.Exp(Math.Max(-600, TriLog(code, whole)));
            if (!whole) return Math.Log(Known * PrefixP(code) + free + 1e-280);
            double p = KnownP(code);
            return Math.Log(Known * p + (p > 0 ? 0 : Slip * SlipP(code)) + free + 1e-280);
        }
    }

    public sealed class Model
    {
        public readonly LangModel En, Ru;
        public Model(Stream packed)
        {
            using (var d = new DeflateStream(packed, CompressionMode.Decompress))
            using (var m = new MemoryStream())
            {
                d.CopyTo(m); m.Position = 0;
                using (var r = new BinaryReader(m))
                {
                    En = new LangModel(r, "abcdefghijklmnopqrstuvwxyz'");
                    Ru = new LangModel(r, "абвгдежзийклмнопрстуфхцчшщъыьэюя");
                }
            }
        }
        public LangModel this[Lang l] { get { return l == Lang.En ? En : Ru; } }

        static readonly string[] Tails = { "'s", "'re", "'ll", "'ve", "'d", "'m", "n't" };
        double Segment(string w, Lang lang, bool whole)
        {
            LangModel m = this[lang]; string c = m.Code(w); if (c == null) return -60;
            double best = m.WordLog(c, whole);
            if (lang == Lang.En && whole && w.IndexOf('\'') > 0)
                foreach (string t in Tails)
                    if (w.Length > t.Length && w.EndsWith(t, StringComparison.OrdinalIgnoreCase))
                    { double v = m.WordLog(m.Code(w.Substring(0, w.Length - t.Length)), true) - 3.5; if (v > best) best = v; }
            return best;
        }

        static double Tail(char c)
        {
            switch (c)
            {
                case '.': return -3; case ',': return -3; case '?': return -3.7; case '!': return -3.7;
                case ')': return -4; case ':': return -4.5; case ';': return -6; case '"': return -5; case '\'': return -6.5; case '-': return -6;
                case '`': return -6.5; case '>': return -7; case ']': return -7; case '}': return -7; case '/': return -8;
                default: return -11;
            }
        }
        static double Head(char c)
        {
            switch (c)
            {
                case '(': return -4.6; case '"': return -4.6; case '\'': return -6; case '-': return -6; case '/': return -6;
                case '@': return -6.5; case '#': return -6.5; case '$': return -7; case '.': return -7.5; case ')': return -7;
                case '`': return -6.5; case '<': return -7; case '[': return -7; case '{': return -7;
                default: return -11;
            }
        }
        static double Inside(char c)
        {
            switch (c)
            {
                case '-': return -4.6; case '.': return -6; case ',': return -6.5; case '/': return -6; case '?': return -8; case '!': return -8;
                case ')': return -8; case '(': return -8; case ':': return -8; case '@': return -8;
                default: return -13;
            }
        }

        /// <summary>The Russian short forms with dots inside.</summary>
        public static bool Dotted(string s)
        {
            return s.Length >= 3 && s.Length <= 5 && (s[0] == 'т' || s[0] == 'Т') && s[1] == '.' && "дпекн".IndexOf(s[2]) >= 0 && (s.Length == 3 || s[3] == '.');
        }

        /// <summary>log P(text | language) for everything between two spaces.</summary>
        public double TokenLog(string text, Lang lang, bool whole)
        {
            LangModel m = this[lang]; int n = text.Length, a = 0, b = n; if (lang == Lang.Ru && Dotted(text)) return -8.5;
            while (a < n && !m.IsLetter(text[a])) a++;
            if (a == n)
            {   // no letters at all
                double q = -4; for (int i = 0; i < n; i++) q += char.IsDigit(text[i]) ? -1 : i > 0 && text[i] == text[i - 1] ? -0.7 : text[i] == '-' ? -1 : -3.5;
                return q;
            }
            while (b > a && !m.IsLetter(text[b - 1])) b--;
            double s = 0;
            for (int i = 0; i < a; i++) s += i > 0 && text[i] == text[i - 1] ? -0.7 : Head(text[i]);
            for (int i = b; i < n; i++) s += i > b && text[i] == text[i - 1] ? -0.7 : i > b ? Tail(text[i]) / 2 - 1 : Tail(text[i]);
            int from = a;
            for (int i = a; i <= b; i++)
            {
                bool letter = i < b && (m.IsLetter(text[i]) || (lang == Lang.En && text[i] == '\''));
                if (letter) continue;
                if (i == b) { s += Segment(text.Substring(from, i - from), lang, whole || b < n); break; }
                if (i > from) s += Segment(text.Substring(from, i - from), lang, true);
                s += i > from ? Inside(text[i]) : text[i] == text[i - 1] ? -0.7 : Inside(text[i]) / 2;
                from = i + 1;
            }
            return s;
        }
    }

    /// <summary>What has to be sent to the window.</summary>
    public sealed class Repair
    {
        public int Backspaces; public string Text; public Lang Layout; public bool Early, Undo, Manual;
    }

    /// <summary>The line being typed and the decision about it. Lives in memory only.</summary>
    public sealed class Engine
    {
        sealed class Token
        {
            public readonly List<Stroke> Keys = new List<Stroke>();
            public Lang Shown; public int Spaces; public bool ByHand, Held, Locked, LearnAtEnd, Learned; public int Flips;
            // filled by Look()
            public double Wrong; public bool Hard, Quiet, Caps; public int Letters; public double P;
        }
        /// <summary>Numbers that move the decision. Tuned with tools\test.</summary>
        public sealed class Tuning
        {
            public double Start = 0.08, Turn = 0.01, Stay = 0.95, ByHand = 0.004, Stuck = 0.6, Jump = 0.02;
            public double Long = 0.97, Short = 0.97, Pull = 0.60, Early = 0.9998, Early4 = 0.99999;
            public double ShortKnown = 6e-5, ShortBoth = 0.995, Clip = 18;
        }
        public readonly Tuning Tune = new Tuning();
        public bool Auto = true;
        public bool EarlyOn = true;
        /// <summary>The window did not accept the new layout, so the next words come in the wrong one again.</summary>
        public bool LayoutStuck;
        public readonly HashSet<string> Exceptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public event Action<string, bool> ExceptionChanged;   // word, added or removed

        readonly Model model; readonly List<Token> line = new List<Token>();
        bool jump, expectSet; Lang expect; Lang? turnedTo;
        List<Token> last; Token lastTrigger; bool lastManual;    // the last repair, for undo
        const int MaxTokens = 40, MaxKeys = 60, MaxBack = 160;

        static readonly HashSet<string> Commands = new HashSet<string>((
            "jq rg fd tr wc cut uniq sort head tail tee xargs ss ip ifconfig systemctl journalctl findstr netstat robocopy xcopy regedit mklink git npm npx cd ls dir md rd rm cp mv ps py vi vim nano cat pwd ssh scp curl wget grep sed awk sudo su chmod chown tar zip gzip df du ln nc dd fg bg jobs top htop kill man which echo set env export alias " +
            "cls del ren copy move type cmd pwsh bash sh zsh pip conda node yarn pnpm bun deno cargo rustc go gcc cc make cmake java javac dotnet csc msbuild docker kubectl helm code claude gh ffmpeg apt yum brew winget choco scoop reg sc net ipconfig ping tracert nslookup tasklist taskkill adb fastboot sql php ruby perl lua tsc eslint vite jest pytest").Split(' '), StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> Endings = new HashSet<string>((
            "com net org ru io gg tv me ua kz kg by dev app info xyz edu gov exe dll txt json js ts tsx jsx py md html htm css xml yml yaml ini cfg log bat cmd ps1 sh cpp hpp java php sql png jpg jpeg gif svg webp ico mp3 mp4 wav ogg avi mkv webm zip rar 7z tar gz pdf doc docx xls xlsx ppt pptx psd blend iso apk jar lnk sys tmp bak csv").Split(' '), StringComparer.OrdinalIgnoreCase);

        public Engine(Model m) { model = m; line.Add(new Token()); }

        static Lang Other(Lang l) { return l == Lang.En ? Lang.Ru : Lang.En; }
        Token Cur { get { return line[line.Count - 1]; } }
        public bool HasText { get { return line.Count > 1 || Cur.Keys.Count > 0; } }

        public bool AtWordStart { get { return Cur.Keys.Count == 0; } }

        /// <summary>Forget the line. afterMove: the caret went somewhere else, maybe into the middle of a word.</summary>
        public void Reset(bool afterMove)
        {
            foreach (Token t in line) t.Keys.Clear();
            line.Clear(); line.Add(new Token()); jump = afterMove; expectSet = false; last = null; lastTrigger = null;
        }

        /// <summary>A key that types a character. Returns a repair when the word is already clearly wrong; the key itself is then part of the repair text and must be swallowed.</summary>
        public Repair Key(Stroke s, Lang layout, bool repeated)
        {
            Token t = Cur;
            if (t.Keys.Count > 0 && t.Shown != layout)
            {
                if (LayoutStuck && t.Flips > 0 && t.Keys.Count < MaxKeys)
                {   // the word is already turned but the window still types the old letters: put the right letter instead
                    t.Keys.Add(s); return new Repair { Text = Keys47.Read(s, t.Shown).ToString(), Layout = t.Shown, Early = true };
                }
                Reset(true); t = Cur;
            }
            if (t.Keys.Count == 0)
            {
                t.Shown = layout; if (LayoutStuck && layout == turnedTo) LayoutStuck = false;       // it did change, only late
                t.ByHand = expectSet && layout != expect && !LayoutStuck;
            }
            expect = layout; expectSet = true;
            t.Keys.Add(s); if (repeated) t.Held = true;
            if (t.Keys.Count > MaxKeys) t.Locked = true;
            if (!Auto || !EarlyOn || t.Locked || t.Flips > 0 || t.Keys.Count < 4 || t.Keys.Count > 24) return null;
            return Decide(true);
        }

        public Repair End(Boundary b)
        {
            Repair r = null; Token t = Cur;
            if (t.Keys.Count > 0)
            {
                if (Auto && !t.Locked) r = Decide(false);
                if (t.LearnAtEnd) { t.LearnAtEnd = false; t.Learned = Learn(Core(t), true); }
                if (r == null && last != null && !last.Contains(t)) { last = null; lastTrigger = null; }   // a whole word later it is too late to take back
            }
            if (b != Boundary.Space) { Reset(false); return r; }
            if (t.Keys.Count > 0) { t.Spaces++; line.Add(new Token()); }
            else if (line.Count > 1) line[line.Count - 2].Spaces++;
            if (line.Count > MaxTokens) { line[0].Keys.Clear(); line.RemoveAt(0); }
            return r;
        }

        public void Backspace()
        {
            Token t = Cur;
            if (t.Keys.Count > 0)
            {
                t.Keys.RemoveAt(t.Keys.Count - 1);
                if (t.Keys.Count == 0) { t.Locked = t.Held = t.LearnAtEnd = false; t.Flips = 0; if (last != null && last.Contains(t)) last = null; }
                return;
            }
            if (line.Count == 1) { jump = true; return; }
            Token p = line[line.Count - 2]; p.Spaces--;
            if (p.Spaces == 0) line.RemoveAt(line.Count - 1);
        }

        /// <summary>The Pause key: take the last repair back, or turn the last word by hand.</summary>
        public Repair Pause()
        {
            if (last != null && last.Count > 0 && line.Contains(last[0]))
            {
                List<Token> set = last; Token trig = lastTrigger; bool manual = lastManual; last = null; lastTrigger = null;
                // the word begun after a wrong repair was typed blind too, so it goes back together with it
                if (Cur != trig && Cur.Keys.Count > 0 && Cur.Shown == trig.Shown && !set.Contains(Cur)) set.Add(Cur);
                Repair r = Turn(set, Other(trig.Shown)); r.Undo = true; r.Manual = manual;
                foreach (Token t in set) t.Locked = true;
                if (!manual) { if (trig == Cur) trig.LearnAtEnd = true; else trig.Learned = Learn(Core(trig), true); }
                return r;
            }
            for (int i = line.Count - 1; i >= 0 && i >= line.Count - 2; i--)
            {
                Token t = line[i]; if (t.Keys.Count == 0) continue;
                t.LearnAtEnd = false; if (t.Learned) { t.Learned = false; Learn(Core(t), false); }
                var set = new List<Token>(); set.Add(t);
                Repair r = Turn(set, Other(t.Shown)); r.Manual = true; t.Locked = true;
                last = set; lastTrigger = t; lastManual = true; return r;
            }
            return null;
        }

        bool Learn(string word, bool add)
        {
            if (word.Length == 0) return false;
            bool changed = add ? Exceptions.Add(word) : Exceptions.Remove(word);
            if (changed && ExceptionChanged != null) ExceptionChanged(word, add);
            return changed;
        }
        static string Core(Token t) { return Trim(Keys47.Read(t.Keys, t.Shown)); }
        static string Trim(string s)
        {
            int a = 0, b = s.Length; while (a < b && !char.IsLetterOrDigit(s[a])) a++; while (b > a && !char.IsLetterOrDigit(s[b - 1])) b--;
            return s.Substring(a, b - a);
        }

        // ---- decision ----
        Repair Decide(bool early)
        {
            Token c = Cur; int first = Math.Max(0, line.Count - 24);
            for (int i = first; i < line.Count; i++) if (line[i].Keys.Count > 0) { if (i == line.Count - 1 || line[i].Letters == 0) Look(line[i], early && i == line.Count - 1); }
            if (c.Hard || c.Quiet || c.Locked) return null;
            if (early) { if (c.Letters < 4 || !EarlyOk(c)) return null; }
            else if (c.Letters < 2) return null;
            Chain(first);
            double need;
            if (early) need = c.Letters >= 5 ? Tune.Early : Tune.Early4;
            else if (c.Letters >= 4) need = Tune.Long;
            else
            {
                need = Tune.Short;
                Lang o = Other(c.Shown); string there = Keys47.Read(c.Keys, o), w = model[o].Code(Letters(there, o));
                if (o == Lang.Ru && Model.Dotted(there)) { }
                else if (w == null || model[o].KnownP(w) < Tune.ShortKnown) return null;
                string h = model[c.Shown].Code(Letters(Keys47.Read(c.Keys, c.Shown), c.Shown));
                if (h != null && model[c.Shown].KnownP(h) > 3e-6) need = Tune.ShortBoth;      // a real short word both ways
            }
            if (jump && first == 0 && line.Count == 1) need = Math.Max(need, 0.995);
            if (c.Flips > 0) need = Math.Max(need, 0.995);
            if (c.P < need) return null;

            var set = new List<Token>(); int back = 0;
            for (int i = line.Count - 1; i >= first; i--)
            {
                Token t = line[i]; if (t.Keys.Count == 0) continue;
                if (t.Shown != c.Shown) break;
                back += t.Keys.Count + t.Spaces; if (back > MaxBack) break;
                if (t == c || (!t.Hard && !t.Locked && t.Flips == 0 && t.P >= Tune.Pull && (!t.Caps || c.Caps))) set.Insert(0, t);
            }
            Repair r = Turn(set, Other(c.Shown)); r.Early = early; if (early) r.Backspaces--;   // the last key is not on the screen yet
           
            last = set; lastTrigger = c; lastManual = false; return r;
        }

        // rewrite the line from the first word of the set to the caret
        Repair Turn(List<Token> set, Lang to)
        {
            int at = line.IndexOf(set[0]), n = 0; var b = new StringBuilder();
            for (int i = at; i < line.Count; i++) n += line[i].Keys.Count + line[i].Spaces;
            foreach (Token t in set) { t.Shown = to; t.Flips++; t.Wrong = -t.Wrong; }
            for (int i = at; i < line.Count; i++) { b.Append(Keys47.Read(line[i].Keys, line[i].Shown)); b.Append(' ', line[i].Spaces); }
            turnedTo = expect = to; expectSet = true;
            return new Repair { Backspaces = n, Text = b.ToString(), Layout = to };
        }

        // probability of "this word stands in the wrong layout" for every word, using its neighbours on both sides
        void Chain(int first)
        {
            int n = line.Count; var fw = new double[n]; var bw = new double[n]; var stay = new double[n]; var turn = new double[n];
            int prev = -1;
            for (int i = first; i < n; i++)
            {
                Token t = line[i]; if (t.Keys.Count == 0) { fw[i] = -1; continue; }
                double p; stay[i] = turn[i] = -1;
                if (prev < 0) p = jump ? Tune.Jump : Tune.Start;
                else if (line[prev].Shown != t.Shown) p = LayoutStuck ? Tune.Stuck : t.ByHand ? Tune.ByHand : Tune.Turn;
                else { stay[i] = Tune.Stay; turn[i] = Tune.Turn; p = fw[prev] * Tune.Stay + (1 - fw[prev]) * Tune.Turn; }
                fw[i] = Mix(p, t.Wrong); prev = i;
            }
            double back = 0; int next = -1;          // back = log of P(right side | wrong) / P(right side | right)
            for (int i = n - 1; i >= first; i--)
            {
                Token t = line[i]; if (t.Keys.Count == 0) continue;
                if (next >= 0)
                {
                    if (stay[next] < 0) back = 0;
                    else
                    {
                        double e = Math.Exp(Math.Max(-40, Math.Min(40, bw[next] + line[next].Wrong)));
                        back = Math.Log((stay[next] * e + 1 - stay[next]) / (turn[next] * e + 1 - turn[next]));
                    }
                }
                bw[i] = back; t.P = Mix(fw[i], back); next = i;
            }
        }
        static double Mix(double p, double logRatio)
        {
            double o = Math.Log(Math.Max(1e-12, p) / Math.Max(1e-12, 1 - p)) + logRatio;
            return o > 40 ? 1 : o < -40 ? 0 : 1 / (1 + Math.Exp(-o));
        }

        string Letters(string text, Lang l)
        {
            var b = new StringBuilder(); LangModel m = model[l];
            foreach (char ch in text) if (m.IsLetter(ch)) b.Append(ch);
            return b.ToString();
        }

        bool EarlyOk(Token t)
        {
            string here = Keys47.Read(t.Keys, t.Shown); Lang o = Other(t.Shown); LangModel mh = model[t.Shown], mo = model[o];
            string there = Keys47.Read(t.Keys, o);
            if (!mh.IsLetter(here[here.Length - 1]) || !mo.IsLetter(there[there.Length - 1])) return false;
            foreach (string x in Exceptions) if (x.StartsWith(Trim(here), StringComparison.OrdinalIgnoreCase)) return false;
            if (t.Shown == Lang.En) foreach (string x in Commands) if (x.StartsWith(here, StringComparison.OrdinalIgnoreCase)) return false;
            string a = mh.Code(Letters(here, t.Shown)), b = mo.Code(Letters(there, o));
            return mh.PrefixP(a) < 1e-8 && mo.PrefixP(b) > 1e-7;
        }

        // reads the word both ways and fills the flags
        void Look(Token t, bool early)
        {
            Lang o = Other(t.Shown); string here = Keys47.Read(t.Keys, t.Shown), there = Keys47.Read(t.Keys, o);
            t.Hard = t.Quiet = t.Caps = false; t.Wrong = 0;
            LangModel mh = model[t.Shown], mo = model[o]; int lh = 0, lo = 0, upHere = 0, upThere = 0, digits = 0; bool camel = false; int run = 1;
            for (int i = 0; i < here.Length; i++)
            {
                bool a = mh.IsLetter(here[i]), b = mo.IsLetter(there[i]);
                if (a) lh++; if (b) lo++;
                if (a && char.IsUpper(here[i])) upHere++; if (b && char.IsUpper(there[i])) upThere++;
                if (here[i] >= '0' && here[i] <= '9') digits++;
                if (here[i] == '=' || here[i] == '*' || here[i] == '+' || here[i] == '%') t.Quiet = true;     // looks like code or sums
                if (i > 0 && a && char.IsUpper(here[i]) && mh.IsLetter(here[i - 1]) && char.IsLower(here[i - 1])) camel = true;
                run = i > 0 && here[i] == here[i - 1] ? run + 1 : 1; if (run >= 4) t.Quiet = true;
            }
            t.Letters = Math.Max(lo, lh);
            if (lh == 0 && lo == 0) { t.Letters = 0; t.Quiet = true; if (here == there) t.Hard = true; return; }
            if (t.Held) t.Quiet = true;
            if (digits > 0) { t.Hard = true; return; }
            string word = Trim(here);
            if (camel || here.IndexOf('_') >= 0 || Exceptions.Contains(word) || (t.Shown == Lang.En && (Address(here) || Commands.Contains(word))))
            { t.Hard = true; t.Wrong = camel || Exceptions.Contains(word) ? 0 : -3; return; }
            double d = model.TokenLog(there, o, !early) - model.TokenLog(here, t.Shown, !early);
            t.Wrong = Math.Max(-Tune.Clip, Math.Min(Tune.Clip, d));
            if ((upHere >= 2 && upHere == lh) || (upThere >= 2 && upThere == lo)) { t.Caps = true; if (Math.Max(upHere, upThere) <= 5) { t.Quiet = true; t.Wrong = Math.Min(t.Wrong, 0); } }
        }

        static bool Address(string s)
        {
            int n = s.Length;
            if (s.IndexOf("://", StringComparison.Ordinal) >= 0 || s.StartsWith("www.", StringComparison.OrdinalIgnoreCase) || s.IndexOf('\\') >= 0) return true;
            if (n > 1 && (s[0] == '-' || s[0] == '$' || s[0] == '~' || s[0] == '%' || s[0] == '#') && char.IsLetter(s[1])) return true;
            if (s.StartsWith("--", StringComparison.Ordinal) && n > 2) return true;
            if (s.StartsWith("./", StringComparison.Ordinal) || s.StartsWith("../", StringComparison.Ordinal) || s.StartsWith("~/", StringComparison.Ordinal)) return true;
            int at = s.IndexOf('@'); if (at > 0 && at < n - 1 && char.IsLetter(s[at - 1]) && char.IsLetter(s[at + 1])) return true;
            for (int i = 1; i < n - 1; i++)
                if (s[i] == '/' && char.IsLetter(s[i - 1]) && char.IsLetter(s[i + 1]))
                {   // a path, unless it is a chain of single letters such as "т.д."
                    bool singles = true; foreach (string p in s.Split('/')) if (p.Length > 1) singles = false;
                    if (!singles) return true; break;
                }
            string w = s.TrimEnd('.', ',', ')', '!', '?', ':', ';', '"'); int dot = w.LastIndexOf('.');
            return dot >= 2 && char.IsLetterOrDigit(w[dot - 1]) && Endings.Contains(w.Substring(dot + 1));
        }
    }
}
