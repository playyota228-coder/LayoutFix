// Headless checks for LayoutFix: types text into the engine key by key and compares what would stand on the screen.
// Test.exe MODEL COMMAND ...   (see Main)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using LayoutFix;

static class Test
{
    static Model model; static int show = 0; static Action<Engine> setup = delegate { };

    /// <summary>A pretend window with one line of text and a current layout.</summary>
    sealed class Desk
    {
        public readonly StringBuilder Text = new StringBuilder(); public Lang Layout; public readonly Engine Engine; public int Repairs, Early, MaxBack;
        public bool RefusesLayout;
        public Desk(Lang layout) { Layout = layout; Engine = new Engine(model); setup(Engine); }
        void Apply(Repair r)
        {
            Repairs++; if (r.Early) Early++; MaxBack = Math.Max(MaxBack, r.Backspaces);
            if (r.Backspaces > Text.Length) throw new Exception("more backspaces than text");
            Text.Length -= r.Backspaces; Text.Append(r.Text); if (!RefusesLayout) Layout = r.Layout;
        }
        public void Press(Stroke s) { Lang was = Layout; Repair r = Engine.Key(s, Layout, false); if (r == null) Text.Append(Keys47.Read(s, was)); else Apply(r); }
        public void Space() { Repair r = Engine.End(Boundary.Space); if (r != null) Apply(r); Text.Append(' '); }
        public void Enter() { Repair r = Engine.End(Boundary.Enter); if (r != null) Apply(r); }
        public void Back() { Engine.Backspace(); if (Text.Length > 0) Text.Length--; }
        public void Pause() { Repair r = Engine.Pause(); if (r != null) Apply(r); }
        public void Type(string s, Lang meant) { foreach (char c in s) { Stroke k; if (c == ' ') Space(); else if (Keys47.Find(c, meant, out k)) Press(k); else throw new Exception("cannot type " + c); } }
    }

    sealed class Score
    {
        public int Words, Bad, Digits, DigitsBad, Early, Lines, BadLines; public List<string> Misses = new List<string>();
        public double Rate { get { return Words == 0 ? 0 : 100.0 * Bad / Words; } }
    }

    static bool Cyr(char c) { c = char.ToLowerInvariant(c); return (c >= 'а' && c <= 'я') || c == 'ё'; }
    static bool Lat(char c) { c = char.ToLowerInvariant(c); return c >= 'a' && c <= 'z'; }

    // keep only what the keyboard can type in that layout
    static string Clean(string w, Lang l)
    {
        var b = new StringBuilder(); w = w.Replace("«", "\"").Replace("»", "\"").Replace("“", "\"").Replace("”", "\"").Replace("’", "'").Replace("—", "-").Replace("–", "-").Replace("…", "...");
        Stroke s; foreach (char c in w) if (Keys47.Find(c, l, out s)) b.Append(c); return b.ToString();
    }

    /// <summary>meant: language of the text. start: layout that is on at the beginning of every line. mixed: words of the other language are typed after a switch by hand.</summary>
    static Score Run(IEnumerable<string> lines, Lang meant, Lang start, bool mixed)
    {
        var sc = new Score();
        foreach (string raw in lines)
        {
            var d = new Desk(start); var want = new List<string>(); Lang now = meant; bool any = false;
            string[] parts = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string p in parts)
            {
                bool c = p.Any(Cyr), l = p.Any(Lat); if (c && l) continue;
                Lang lang = c ? Lang.Ru : l ? Lang.En : now;
                if (!mixed && lang != meant) continue;
                string w = Clean(p, lang); if (w.Length == 0) continue;
                if (any) d.Space(); any = true;
                if (lang != now) { d.Layout = lang; now = lang; }
                d.Type(w, lang); want.Add(w);
            }
            if (!any) continue; d.Enter();
            string[] got = d.Text.ToString().Split(' '); sc.Early += d.Early; bool bad = false;
            for (int i = 0; i < want.Count; i++)
            {
                string w = want[i], g = i < got.Length ? got[i] : ""; if (!w.Any(char.IsLetter)) continue;
                bool dig = w.Any(char.IsDigit); if (dig) sc.Digits++; else sc.Words++;
                if (w == g) continue; if (dig) { sc.DigitsBad++; continue; } sc.Bad++; bad = true;
                sc.Misses.Add(w + " > " + g);
            }
            sc.Lines++; if (bad) sc.BadLines++;
        }
        return sc;
    }

    static void Say(string name, Score s, bool wrongLayout)
    {
        Console.WriteLine("{0,-46} words {1,6}  {2} {3,5} = {4:0.00} %   lines {5}, with a miss {6}; early {7}; with digits {8}, left alone {9}", name, s.Words, wrongLayout ? "not repaired" : "damaged", s.Bad, s.Rate, s.Lines, s.BadLines, s.Early, s.Digits, s.DigitsBad);
        if (show > 0 && s.Misses.Count > 0) Console.WriteLine("    " + string.Join(" | ", s.Misses.GroupBy(x => x).OrderByDescending(g => g.Count()).Take(show).Select(g => g.Count() > 1 ? g.Key + " x" + g.Count() : g.Key)));
    }

    static readonly string[] Near = { "йцукенгшщзхъ", "фывапролджэ", "ячсмитьбю" };
    /// <summary>Slips of a fast typist: about "rate" of the letters.</summary>
    static string Slips(string line, double rate, Random r)
    {
        var o = new StringBuilder();
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (!Cyr(c) || r.NextDouble() >= rate) { o.Append(c); continue; }
            switch (r.Next(5))
            {
                case 0: break;                                                    // lost letter
                case 1: o.Append(c); o.Append(c); break;                          // double letter
                case 2: if (i + 1 < line.Length && Cyr(line[i + 1])) { o.Append(line[i + 1]); o.Append(c); i++; } else o.Append(c); break;
                case 3:
                    char low = char.ToLowerInvariant(c), n = low;
                    foreach (string row in Near) { int k = row.IndexOf(low); if (k >= 0) { k += r.Next(2) == 0 ? -1 : 1; if (k < 0) k = 1; if (k >= row.Length) k = row.Length - 2; n = row[k]; } }
                    o.Append(n); break;
                case 4: if (i > 0 && Cyr(line[i - 1]) && i + 1 < line.Length && Cyr(line[i + 1])) { if (r.Next(3) == 0) o.Append(' '); o.Append(c); } else o.Append(c); break;
            }
        }
        return o.ToString();
    }

    static string[] Lines(string f) { return File.ReadAllLines(f, Encoding.UTF8).Where(l => l.Trim().Length > 0 && !l.StartsWith("##")).ToArray(); }

    static int Main(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false); Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
        using (var f = File.OpenRead(a[0])) model = new Model(f);
        string here = a[1]; for (int i = 2; i < a.Length; i++) if (a[i].StartsWith("show=")) show = int.Parse(a[i].Substring(5));
        foreach (string x in a.Skip(2)) if (x.StartsWith("set="))      // set=Long:0.95,Start:0.05
            foreach (string y in x.Substring(4).Split(',')) { string[] kv = y.Split(':'); var f = typeof(Engine.Tuning).GetField(kv[0]); double v = double.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture); setup += e => f.SetValue(e.Tune, v); }
        string only = a.Skip(2).FirstOrDefault(x => x.StartsWith("only=")); only = only == null ? "" : only.Substring(5);
        var ru = Lines(Path.Combine(here, "ru_chat.txt")); var en = Lines(Path.Combine(here, "en_chat.txt"));
        int fails = only == "" || only == "rules" ? Rules.All(model, here) + PumpTest.All(model) : 0;
        if (only == "" || only == "own")
        {
            Say("Russian in the English layout", Run(ru, Lang.Ru, Lang.En, false), true);
            Say("the same with slips in 4 % of letters", Run(ru.SelectMany((l, i) => Enumerable.Range(0, 5).Select(k => Slips(l, 0.04, new Random(i * 10 + k)))), Lang.Ru, Lang.En, false), true);
            Say("English in the Russian layout", Run(en, Lang.En, Lang.Ru, false), true);
            Say("Russian in the Russian layout", Run(ru, Lang.Ru, Lang.Ru, true), false);
            Say("the same with slips in 4 % of letters", Run(ru.SelectMany((l, i) => Enumerable.Range(0, 5).Select(k => Slips(l, 0.04, new Random(i * 10 + k)))), Lang.Ru, Lang.Ru, true), false);
            Say("English in the English layout", Run(en, Lang.En, Lang.En, true), false);
            Say("commands and code in the English layout", Run(Lines(Path.Combine(here, "en_code.txt")), Lang.En, Lang.En, true), false);
        }
        foreach (string x in a.Skip(2)) if (x.StartsWith("ru=")) { var l = Lines(x.Substring(3)); string n = Path.GetFileNameWithoutExtension(x.Substring(3)); Say(n + ": wrong layout", Run(l, Lang.Ru, Lang.En, false), true); Say(n + ": right layout", Run(l, Lang.Ru, Lang.Ru, true), false); }
        foreach (string x in a.Skip(2)) if (x.StartsWith("en=")) { var l = Lines(x.Substring(3)); string n = Path.GetFileNameWithoutExtension(x.Substring(3)); Say(n + ": wrong layout", Run(l, Lang.En, Lang.Ru, false), true); Say(n + ": right layout", Run(l, Lang.En, Lang.En, true), false); }
        foreach (string x in a.Skip(2)) if (x.StartsWith("code=")) Say(Path.GetFileName(x) + ": code, right layout", Run(Lines(x.Substring(5)), Lang.En, Lang.En, true), false);
        foreach (string x in a.Skip(2)) if (x.StartsWith("held="))
        {   // words the model has never seen, one on a line
            var l = Lines(x.Substring(5)); var r = l.Where(w => w.StartsWith("ru ")).Select(w => w.Substring(3)).ToArray(); var e = l.Where(w => w.StartsWith("en ")).Select(w => w.Substring(3)).ToArray();
            Say("unseen Russian words, wrong layout", Run(r, Lang.Ru, Lang.En, false), true); Say("unseen English words, wrong layout", Run(e, Lang.En, Lang.Ru, false), true);
            Say("unseen Russian words, right layout", Run(r, Lang.Ru, Lang.Ru, false), false); Say("unseen English words, right layout", Run(e, Lang.En, Lang.En, false), false);
        }
        if (fails > 0) Console.WriteLine("FAILED rules: " + fails);
        return fails;
    }

    /// <summary>Small exact cases.</summary>
    static class Rules
    {
        static int bad, all;
        static void Eq(string name, string want, string got) { all++; if (want != got) { bad++; Console.WriteLine("RULE {0}: want [{1}] got [{2}]", name, want, got); } }
        static string T(string line, Lang meant, Lang on) { var d = new Desk(on); d.Type(line, meant); d.Enter(); return d.Text.ToString(); }
        public static int All(Model m, string here)
        {
            foreach (string l in Lines(Path.Combine(here, "rules.txt")))
            {   // "keep TEXT" typed as it is in the English layout; "keepru TEXT"; "fix LATIN = RUSSIAN"; "fixru CYRILLIC = ENGLISH"
                int sp = l.IndexOf(' '); string k = l.Substring(0, sp), v = l.Substring(sp + 1);
                if (k == "keep") Eq(v, v, T(v, Lang.En, Lang.En));
                else if (k == "keepru") Eq(v, v, T(v, Lang.Ru, Lang.Ru));
                else { int q = v.IndexOf(" = ", StringComparison.Ordinal); string x = v.Substring(0, q), y = v.Substring(q + 3); Lang on = k == "fix" ? Lang.En : Lang.Ru; Eq(x, y, T(x, on, on)); }
            }
            Buffer(); Time();
            Console.WriteLine("rules: {0} of {1} right", all - bad, all); return bad;
        }
        static void Buffer()
        {
            var d = new Desk(Lang.En); d.Type("ghbdtn ", Lang.En); Eq("repair at space", "привет ", d.Text.ToString()); Eq("layout follows", "Ru", d.Layout.ToString());
            d.Pause(); Eq("undo", "ghbdtn ", d.Text.ToString()); Eq("undo layout", "En", d.Layout.ToString()); Eq("learned", "True", d.Engine.Exceptions.Contains("ghbdtn").ToString());
            d.Pause(); Eq("second pause turns again", "привет ", d.Text.ToString()); Eq("forgotten", "False", d.Engine.Exceptions.Contains("ghbdtn").ToString());
            d = new Desk(Lang.En); d.Engine.EarlyOn = false; d.Engine.Exceptions.Add("ghbdtn"); d.Type("ghbdtn ", Lang.En); Eq("exception", "ghbdtn ", d.Text.ToString());
            d = new Desk(Lang.En); d.Type("hello", Lang.En); d.Pause(); Eq("by hand inside a word", "руддщ", d.Text.ToString()); d.Pause(); Eq("and back", "hello", d.Text.ToString()); Eq("nothing learned", "0", d.Engine.Exceptions.Count.ToString());
            d = new Desk(Lang.En); d.Type("hello ", Lang.En); d.Pause(); Eq("by hand after a space", "руддщ ", d.Text.ToString());
            d = new Desk(Lang.En); d.Type("ghbdn", Lang.En); d.Back(); d.Type("tn ", Lang.En); Eq("backspace inside", "привет ", d.Text.ToString());
            d = new Desk(Lang.En); d.Engine.EarlyOn = false; d.Type("f ns  ", Lang.En); d.Back(); d.Back(); d.Back(); d.Type("s ghbdtn ", Lang.En); Eq("backspace into the word before", "а ты привет ", d.Text.ToString());
            d = new Desk(Lang.En); d.RefusesLayout = true; d.Engine.LayoutStuck = true; d.Type("ghbdtn rfr ltkf", Lang.En); d.Enter(); Eq("window refuses the layout", "привет как дела", d.Text.ToString());
            d = new Desk(Lang.En); d.RefusesLayout = true; d.Engine.LayoutStuck = true; d.Type("ghbdtn ", Lang.En); d.Layout = Lang.Ru; d.Type("rfr ", Lang.En); Eq("window was only late", "привет как False", d.Text + d.Engine.LayoutStuck.ToString());
            d = new Desk(Lang.En); d.Engine.Auto = false; d.Type("ghbdtn rfr ", Lang.En); Eq("automatic off", "ghbdtn rfr ", d.Text.ToString()); d.Pause(); Eq("automatic off, by hand", "ghbdtn как ", d.Text.ToString());
            d = new Desk(Lang.En); d.Type("ghbdtn", Lang.En); d.Engine.Reset(true); Eq("nothing after a reset", "", d.Engine.Pause() == null ? "" : "x");
            d = new Desk(Lang.En); d.Type("GHBDTN DCTV", Lang.En); d.Enter(); Eq("capitals", "ПРИВЕТ ВСЕМ", d.Text.ToString());
            for (int i = 0; i < 47; i++) foreach (bool up in new[] { false, true }) foreach (Lang l in new[] { Lang.En, Lang.Ru }) { Stroke s; char c = Keys47.Read(new Stroke((byte)i, up, false), l); if (!Keys47.Find(c, l, out s)) Eq("key", "found", "" + c); }
            Eq("scan codes", "47", Enumerable.Range(0, 128).Select(x => Keys47.FromScan(x, false)).Where(x => x >= 0 && x < 47).Distinct().Count().ToString());
            Eq("scan q", "йQ", "" + Keys47.Read(new Stroke((byte)Keys47.FromScan(0x10, false), false, false), Lang.Ru) + Keys47.Read(new Stroke((byte)Keys47.FromScan(0x10, false), false, true), Lang.En));
            Eq("caps lock leaves the comma", ",Б", "" + Keys47.Read(new Stroke((byte)Keys47.FromScan(0x33, false), false, true), Lang.En) + Keys47.Read(new Stroke((byte)Keys47.FromScan(0x33, false), false, true), Lang.Ru));
        }
        static void Time()
        {
            string s = "ghtlcnfdktybt hfcghtltkbntkmyfz ytecnjqxbdjcnm gthtghjdthbk"; var w = new Stopwatch(); var all = new List<long>();
            for (int k = 0; k < 40; k++)
            {
                var d = new Desk(Lang.En); d.Engine.EarlyOn = k % 2 == 0; d.RefusesLayout = true;
                foreach (char c in s + " ") { Stroke x; w.Restart(); if (c == ' ') d.Space(); else { Keys47.Find(c, Lang.En, out x); d.Press(x); } w.Stop(); if (k > 1) all.Add(w.ElapsedTicks); }
            }
            all.Sort(); double ms = 1000.0 / Stopwatch.Frequency; Console.WriteLine("time per key, ms: middle {0:0.000}, 99 % {1:0.00}, slowest {2:0.00}", all[all.Count / 2] * ms, all[all.Count * 99 / 100] * ms, all[all.Count - 1] * ms);
        }
    }
}
