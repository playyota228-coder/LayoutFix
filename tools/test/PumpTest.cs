// Checks of the sending part without sending anything: a pretend window takes the events, keys keep coming while a repair is on its way.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LayoutFix;

static class PumpTest
{
    sealed class FakeDesk : IDesk
    {
        public readonly StringBuilder Text = new StringBuilder(); public Lang Now = Lang.En; public Lang? Asked; public bool Con, Refuse; public Leave State = Leave.Allowed; public int Window = 1, Seen = 1;
        public Action Busy = delegate { }; public readonly List<string> Log = new List<string>(); readonly HashSet<int> held = new HashSet<int>(); public int Stuck { get { return held.Count; } }
        public bool Refresh() { bool c = Window != Seen; Seen = Window; return c; }
        public void Moved() { } public void WordStart() { }
        public Leave Leave { get { return State; } } public Lang? Layout { get { return Now; } } public bool Console { get { return Con; } } public bool SameWindow { get { return Window == Seen; } }
        public void Modifiers(out bool shift, out bool command) { shift = held.Contains(0xA0); command = held.Contains(0xA2); }
        public void Send(Ev[] e) { Log.Add("send " + e.Length); foreach (Ev x in e) { Take(x); } Busy(); }
        public void AskLayout(Lang l) { Log.Add("layout " + l); Asked = l; Busy(); }
        public bool WaitLayout(Lang l) { Busy(); if (Refuse) return false; if (Asked != null) Now = Asked.Value; Asked = null; Busy(); return true; }
        public void Sleep(int ms) { Log.Add("sleep"); Busy(); }
        public void Take(Ev e)
        {
            bool up = (e.Flags & Ev.Up) != 0;
            if ((e.Flags & Ev.Unicode) != 0) { if (!up) Text.Append((char)e.Scan); return; }
            if (up) { held.Remove(e.Vk); return; } held.Add(e.Vk);
            if (e.Vk == 8) { if (Text.Length == 0) throw new Exception("backspace on empty text"); Text.Length--; }
            else if (e.Vk == 13) Text.Append(held.Contains(0xA0) ? '\v' : '\n'); else if (e.Vk == 32) Text.Append(' ');
            else if (e.Vk < 0xA0 || e.Vk > 0xA5) { int k = Keys47.FromScan(e.Scan, false); if (k >= 0) Text.Append(Keys47.Read(new Stroke((byte)k, held.Contains(0xA0), false), Now)); }
        }
    }

    static Raw Key(int vk, int scan, bool up) { return new Raw { Vk = vk, Scan = scan, Up = up }; }
    // key presses of a person who believes the layout is "meant"
    static List<Raw> Keys(string text, Lang meant)
    {
        var o = new List<Raw>(); var scans = Enumerable.Range(0, 128).Where(x => Keys47.FromScan(x, false) >= 0 && Keys47.FromScan(x, false) < 47).ToDictionary(x => Keys47.FromScan(x, false));
        foreach (char c in text)
        {
            int vk, scan; bool shift = false; Stroke s;
            if (c == ' ') { vk = 32; scan = 0x39; } else if (c == '\n') { vk = 13; scan = 0x1C; } else if (c == '<') { vk = 8; scan = 0x0E; } else if (c == '^') { vk = 0x13; scan = 0x45; }
            else { if (!Keys47.Find(c, meant, out s)) throw new Exception("no key"); shift = s.Shift; scan = scans[s.Key]; char us = Keys47.Read(new Stroke(s.Key, false, false), Lang.En); vk = us >= 'a' && us <= 'z' ? us - 32 : us >= '0' && us <= '9' ? us : 0xBA; }
            if (shift) o.Add(Key(0xA0, 0x2A, false)); o.Add(Key(vk, scan, false)); o.Add(Key(vk, scan, true)); if (shift) o.Add(Key(0xA0, 0x2A, true));
        }
        return o;
    }
    // fast fingers: the next key goes down before the last one is up
    static void Overlap(List<Raw> k, Random r)
    {
        for (int i = 1; i + 1 < k.Count; i++) if (k[i].Up && !k[i + 1].Up && k[i].Vk != k[i + 1].Vk && k[i].Vk < 0xA0 && k[i + 1].Vk < 0xA0 && r.Next(2) == 0) { Raw t = k[i]; k[i] = k[i + 1]; k[i + 1] = t; i++; }
    }

    static string Play(Model m, List<Raw> keys, Random r, FakeDesk d, Action<Pump, int> between)
    {
        var p = new Pump(new Engine(m), d); bool ready = false; p.WorkReady = delegate { ready = true; }; int at = 0;
        Action next = delegate { Raw k = keys[at++]; if (between != null) between(p, at); if (!p.Event(k)) d.Take(k.ToEvent()); };
        d.Busy = delegate { if (r == null) return; for (int n = r.Next(4); n > 0 && at < keys.Count; n--) next(); };
        while (at < keys.Count) { next(); if (ready) { if (r != null) for (int n = r.Next(3); n > 0 && at < keys.Count; n--) next(); ready = false; p.Work(); } }
        if (d.Stuck > 0) return "a key stayed down"; return d.Text.ToString();
    }

    public static int All(Model m)
    {
        int bad = 0, all = 0; Action<string, string, string> eq = delegate(string n, string want, string got) { all++; if (want != got) { bad++; Console.WriteLine("PUMP {0}: want [{1}] got [{2}]", n, want, got); } };
        // the list of events itself
        var rep = new Repair { Backspaces = 2, Text = "да", Layout = Lang.Ru }; List<Step> s = Plan.Build(rep, false, 40);
        eq("one portion", "1", s.Count.ToString()); eq("events", "8/0:2 8/2:2 0/4 0/6 0/4 0/6", string.Join(" ", s[0].Events.Select(e => e.Vk + "/" + e.Flags)).Replace("8/0 8/2 8/0 8/2", "8/0:2 8/2:2"));
        eq("letters", "да", new string(s[0].Events.Where(e => e.Flags == Ev.Unicode).Select(e => (char)e.Scan).ToArray()));
        s = Plan.Build(rep, true, 40); eq("console portions", "4+40 4+40", string.Join(" ", s.Select(x => x.Events.Length + "+" + x.PauseAfter)));
        eq("enter", "13/28/0 13/28/2", string.Join(" ", Plan.Press(Key(13, 0x1C, false)).Select(e => e.Vk + "/" + e.Scan + "/" + e.Flags)));
        // order: text, layout, then Enter
        var d = new FakeDesk { Con = true }; var log = new List<string>(); eq("order", "да\n", Play(m, Keys("да\n", Lang.Ru), null, d, null)); eq("order of steps", "send 4,sleep,send 4,sleep,layout Ru,send 2", string.Join(",", d.Log));
        // keys that come while a repair is on its way
        string[] lines = { "привет, как дела?\n", "а ты завтра придёшь? я уже всё купил\n", "ну и что он сказал\nда ничего\n", "Скоро буду, подожди пять минут!\n", "переделай эту кнопку, она слишком большая\n" };
        for (int seed = 0; seed < 400; seed++) foreach (bool con in new[] { false, true }) foreach (string l in lines) { var r = new Random(seed); var k = Keys(l, Lang.Ru); Overlap(k, r); eq("keys during a repair", l, Play(m, k, r, new FakeDesk { Con = con }, null)); }
        for (int seed = 0; seed < 200; seed++) { var r = new Random(seed); var k = Keys("the train was late, so we took a taxi\n", Lang.En); Overlap(k, r); eq("the other way", "the train was late, so we took a taxi\n", Play(m, k, r, new FakeDesk { Now = Lang.Ru }, null)); }
        for (int seed = 0; seed < 200; seed++) { var r = new Random(seed); eq("window refuses the layout", "привет как дела сегодня\n", Play(m, Keys("привет как дела сегодня\n", Lang.Ru), r, new FakeDesk { Refuse = true }, null)); }
        // backspace, undo, by hand
        eq("backspace", "привет \n", Play(m, Keys("приветт< \n", Lang.Ru), null, new FakeDesk(), null));
        eq("pause takes back", "ghbdtn ", Play(m, Keys("привет ^", Lang.Ru), null, new FakeDesk(), null));
        eq("pause by hand", "руддщ ", Play(m, Keys("hello ^", Lang.En), null, new FakeDesk(), null));
        // silence
        eq("silent program", "ghbdtn ", Play(m, Keys("привет ", Lang.Ru), null, new FakeDesk { State = Leave.Silent }, null));
        eq("field not checked yet", "ghbdtn ", Play(m, Keys("привет ", Lang.Ru), null, new FakeDesk { State = Leave.Unknown }, null));
        eq("switched off", "ghbdtn ", Play(m, Keys("привет ", Lang.Ru), null, new FakeDesk(), delegate(Pump p, int i) { p.On = false; }));
        eq("click in the middle", "ghbdn", Play(m, Keys("привт", Lang.Ru), null, new FakeDesk(), delegate(Pump p, int i) { p.Forget(); }));
        d = new FakeDesk(); eq("window change forgets", "ghbпривет ", Play(m, Keys("припривет ", Lang.Ru), null, d, delegate(Pump p, int i) { if (i == 7) d.Window = 2; }));
        Console.WriteLine("sending: {0} of {1} right", all - bad, all); return bad;
    }
}
