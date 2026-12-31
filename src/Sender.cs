// What to press and in which order. No Windows calls here, so the tests can check every list and every order.
using System;
using System.Collections.Generic;

namespace LayoutFix
{
    /// <summary>One keyboard event as SendInput wants it.</summary>
    public struct Ev
    {
        public ushort Vk, Scan; public uint Flags;
        public const uint Extended = 1, Up = 2, Unicode = 4;
        public Ev(int vk, int scan, uint flags) { Vk = (ushort)vk; Scan = (ushort)scan; Flags = flags; }
    }

    /// <summary>A real key event caught by the hook.</summary>
    public struct Raw
    {
        public int Vk, Scan; public bool Ext, Up, Caps;
        public Ev ToEvent() { return new Ev(Vk, Scan, (Ext ? Ev.Extended : 0) | (Up ? Ev.Up : 0)); }
    }

    public sealed class Step { public Ev[] Events; public int PauseAfter; }

    public static class Plan
    {
        const int VkBack = 8, ScanBack = 0x0E;
        /// <summary>
        /// Everything of a repair except the word end key. In a console the erasing and the new text go separately:
        /// programs there read the keyboard in portions, and some of them lose the text that comes in one portion with Backspace.
        /// </summary>
        public static List<Step> Build(Repair r, bool console, int consolePause)
        {
            var back = new List<Ev>(); var text = new List<Ev>();
            for (int i = 0; i < r.Backspaces; i++) { back.Add(new Ev(VkBack, ScanBack, 0)); back.Add(new Ev(VkBack, ScanBack, Ev.Up)); }
            foreach (char c in r.Text) { text.Add(new Ev(0, c, Ev.Unicode)); text.Add(new Ev(0, c, Ev.Unicode | Ev.Up)); }
            var steps = new List<Step>();
            if (!console) { back.AddRange(text); if (back.Count > 0) steps.Add(new Step { Events = back.ToArray() }); return steps; }
            if (back.Count > 0) steps.Add(new Step { Events = back.ToArray(), PauseAfter = consolePause });
            if (text.Count > 0) steps.Add(new Step { Events = text.ToArray(), PauseAfter = consolePause });
            return steps;
        }
        public static Ev[] Press(Raw k) { Raw u = k; u.Up = true; k.Up = false; return new[] { k.ToEvent(), u.ToEvent() }; }
    }

    public enum Leave { Unknown, Allowed, Silent }

    /// <summary>The window the person types into. The real one is Desk.cs, the pretend one is in the tests.</summary>
    public interface IDesk
    {
        bool Refresh();                        // look at the active window; true when it is another one
        void Moved();                          // the caret probably went to another field
        void WordStart();                      // a new word begins: a good moment to check the field again
        Leave Leave { get; }                   // may we work here
        Lang? Layout { get; }                  // layout of the active window; null when it is neither of the two
        bool Console { get; }
        bool SameWindow { get; }               // still the window of the last Refresh
        void Modifiers(out bool shift, out bool command);   // command = Ctrl, Alt or Win
        void Send(Ev[] events);
        void AskLayout(Lang l);
        bool WaitLayout(Lang l);
        void Sleep(int ms);
    }

    /// <summary>Takes the stream of key events, keeps the engine informed and puts repairs into the stream without losing or swapping keys.</summary>
    public sealed class Pump
    {
        sealed class Job { public Repair Repair; public Raw End; public bool HasEnd; }

        public readonly object Gate = new object();
        public readonly Engine Engine; public bool On = true, Automatic = true; public int ConsolePause = 40;
        public Action WorkReady = delegate { };
        readonly IDesk desk; readonly Queue<Raw> waiting = new Queue<Raw>(); readonly HashSet<int> down = new HashSet<int>(), eaten = new HashSet<int>();
        bool sending; Job job;

        public Pump(Engine e, IDesk d) { Engine = e; desk = d; }

        /// <summary>From the hook. True: swallow the key. Must stay quick.</summary>
        public bool Event(Raw k)
        {
            bool eat;
            lock (Gate)
            {
                if (sending) { waiting.Enqueue(k); return true; }
                eat = Handle(k); if (job == null) return eat;
                sending = true;
            }
            WorkReady(); return eat;
        }

        /// <summary>From the sending thread after WorkReady: does the repair and then lets the keys through that were pressed meanwhile.</summary>
        public void Work()
        {
            for (;;)
            {
                Job j; Raw k = new Raw(); bool eat = true;
                lock (Gate)
                {
                    j = job; job = null;
                    if (j == null)
                    {
                        if (waiting.Count == 0) { sending = false; return; }
                        k = waiting.Dequeue(); eat = Handle(k);
                    }
                }
                try { if (j != null) Do(j); else if (!eat) desk.Send(new[] { k.ToEvent() }); }
                catch (Exception) { lock (Gate) Engine.Reset(true); }
            }
        }

        void Do(Job j)
        {
            if (desk.SameWindow)
            {
                foreach (Step s in Plan.Build(j.Repair, desk.Console, ConsolePause)) { desk.Send(s.Events); if (s.PauseAfter > 0) desk.Sleep(s.PauseAfter); }
                desk.AskLayout(j.Repair.Layout);
            }
            if (j.HasEnd) desk.Send(Plan.Press(j.End));
            bool ok = desk.WaitLayout(j.Repair.Layout);
            lock (Gate) Engine.LayoutStuck = !ok;
        }

        public bool HasText { get { lock (Gate) return Engine.HasText; } }
        public void Forget() { lock (Gate) { Engine.Reset(true); desk.Moved(); } }

        const int Back = 0x08, Tab = 0x09, Enter = 0x0D, Pause = 0x13, Space = 0x20;
        bool Handle(Raw k)
        {
            if (k.Up) { down.Remove(k.Vk); return eaten.Remove(k.Vk); }
            bool repeated = !down.Add(k.Vk); eaten.Remove(k.Vk);
            if (IsModifier(k.Vk)) return false;
            if (!On) { if (Engine.HasText) Engine.Reset(true); return false; }
            if (desk.Refresh()) { Engine.Reset(false); Engine.LayoutStuck = false; }
            bool shift, command; desk.Modifiers(out shift, out command);
            if (command) { Engine.Reset(true); desk.Moved(); return false; }
            if (k.Vk >= 0xA6 && k.Vk <= 0xB7) return false;                 // sound and browser keys do not move the caret
            Leave leave = desk.Leave;
            if (leave == Leave.Silent) { if (Engine.HasText) Engine.Reset(true); Touch(k.Vk); if (Typing(k)) desk.WordStart(); return false; }
            Engine.Auto = Automatic && leave == Leave.Allowed;
            Repair r = null; bool end = false;
            switch (k.Vk)
            {
                case Back: Engine.Backspace(); return false;
                case Pause: if (leave != Leave.Allowed) return false; r = Engine.Pause(); if (r == null) return false; break;
                case Space: r = Engine.End(Boundary.Space); end = true; break;
                case Enter: r = Engine.End(Boundary.Enter); end = true; desk.Moved(); break;
                case Tab: r = Engine.End(Boundary.Tab); end = true; desk.Moved(); break;
                default:
                    int key = k.Vk >= 0x60 && k.Vk <= 0x69 ? Keys47.PadDigit(k.Vk - 0x60) : Typing(k) ? Keys47.FromScan(k.Scan, k.Ext) : -1;
                    Lang? lay = desk.Layout;
                    if (key < 0 || lay == null) { Engine.Reset(true); if (key < 0) desk.Moved(); return false; }
                    if (Engine.AtWordStart) desk.WordStart();
                    r = Engine.Key(new Stroke((byte)key, shift, k.Caps), lay.Value, repeated); break;
            }
            if (r == null) return false;
            job = new Job { Repair = r, End = k, HasEnd = end }; eaten.Add(k.Vk); return true;
        }
        void Touch(int vk) { if (vk == Enter || vk == Tab || vk == 0x1B) desk.Moved(); }
        static bool IsModifier(int vk) { return (vk >= 0xA0 && vk <= 0xA5) || (vk >= 0x10 && vk <= 0x12) || vk == 0x5B || vk == 0x5C || vk == 0x14 || vk == 0x90 || vk == 0x91; }
        // letters, digits and signs of the main block, signs of the number pad; not arrows, F keys and so on
        static bool Typing(Raw k) { return (k.Vk >= 0x30 && k.Vk <= 0x39) || (k.Vk >= 0x41 && k.Vk <= 0x5A) || (k.Vk >= 0xBA && k.Vk <= 0xC0) || (k.Vk >= 0xDB && k.Vk <= 0xDF) || k.Vk == 0x6A || k.Vk == 0x6B || k.Vk == 0x6D || k.Vk == 0x6F; }
    }
}
