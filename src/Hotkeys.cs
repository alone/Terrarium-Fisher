// Hotkeys for the ten hotbar slots. They only exist while Terraria is in front and you're playing,
// so typing in chat or in another program is never affected.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

public class Hotkey
{
    public int Key, Mods;   // Windows' virtual key; 1 Alt, 2 Ctrl, 4 Shift
    public bool Back;       // use the item once, then return to the previous slot
    public bool Mouse { get { return Key >= 4 && Key <= 6; } }

    static readonly Dictionary<int, string> names = new Dictionary<int, string>
    {
        { 4, "Middle mouse" }, { 5, "Mouse 4" }, { 6, "Mouse 5" }, { 8, "Backspace" }, { 0x14, "Caps Lock" }, { 0x20, "Space" }, { 0x21, "Page Up" }, { 0x22, "Page Down" }, { 0x23, "End" }, { 0x24, "Home" },
        { 0x25, "Left" }, { 0x26, "Up" }, { 0x27, "Right" }, { 0x28, "Down" }, { 0x2D, "Insert" }, { 0x2E, "Delete" }, { 0x6A, "Num *" }, { 0x6B, "Num +" }, { 0x6D, "Num -" }, { 0x6E, "Num ." }, { 0x6F, "Num /" },
    };

    public string Name
    {
        get
        {
            string k;
            if (!names.TryGetValue(Key, out k))
                k = Key >= 0x41 && Key <= 0x5A ? ((char)Key).ToString() : Key >= 0x60 && Key <= 0x69 ? "Num " + (Key - 0x60) : Key >= 0x70 && Key <= 0x87 ? "F" + (Key - 0x6F) : Printed(Key);
            return ((Mods & 2) != 0 ? "Ctrl+" : "") + ((Mods & 1) != 0 ? "Alt+" : "") + ((Mods & 4) != 0 ? "Shift+" : "") + k;
        }
    }

    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint how);
    static string Printed(int key) // what this keyboard has printed on the key, such as ç or ;
    {
        char c = (char)(MapVirtualKey((uint)key, 2) & 0x7FFF);
        return c > ' ' ? char.ToUpper(c).ToString() : "Key " + key;
    }

    // Why a key can't be used, or null.
    public static string Refuse(int key, int mods)
    {
        if (key >= 0x30 && key <= 0x39) return "The number keys already pick hotbar slots. Choose another key.";
        if (key == 0x75) return "F6 starts and stops fishing. Choose another key.";
        if (key == 0x7B) return "Windows keeps F12 for itself. Choose another key.";
        if (key == 0x0D || key == 0x1B || key == 0x09 || key == 0x5B || key == 0x5C || key == 0x5D) return "Terraria or Windows needs that key. Choose another one.";
        if ((mods & 1) != 0 && key == 0x73) return "Alt+F4 closes the game. Choose another key.";
        if (key == 1 || key == 2) return "The left and right mouse buttons are needed for playing.";
        return null;
    }

    // What the key does in Terraria unless you changed it, or null.
    public string Replaces
    {
        get
        {
            if (Mods != 0) return null;
            switch (Key)
            {
                case 0x57: case 0x41: case 0x53: case 0x44: return "moving";
                case 0x20: return "jumping"; case 0x45: return "the grappling hook"; case 0x52: return "your mount"; case 0x48: return "quick heal"; case 0x4A: return "quick mana";
                case 0x42: return "quick buff"; case 0x54: return "throwing items"; case 0x4D: return "the map"; case 0x70: case 0x71: case 0x72: return "switching loadouts";
                default: return null;
            }
        }
    }

    public override string ToString() { return Key + "," + Mods + "," + (Back ? 1 : 0); }
    public static Hotkey Parse(string s)
    {
        int k, m, b; string[] p = (s ?? "").Split(',');
        return p.Length == 3 && int.TryParse(p[0], out k) && int.TryParse(p[1], out m) && int.TryParse(p[2], out b) && k > 2 && k < 255 && m >= 0 && m < 8 && Refuse(k, m) == null ? new Hotkey { Key = k, Mods = m, Back = b == 1 } : null;
    }
}

// The steps of one hotkey press. The game is behind a few methods, so this can be tested.
public abstract class Switcher
{
    protected abstract int Selected { get; }
    protected abstract bool Using { get; }
    protected abstract bool Held { get; }     // is the player holding the attack button?
    protected abstract void Press(int slot);
    protected abstract void Mouse(bool down);
    protected abstract void Wait(int ms);

    public bool Go(int slot, bool back)
    {
        int before = Selected;
        if (before != slot && !SwitchTo(slot)) return false;
        if (!back) return true;
        bool held = Held;
        if (held) { Mouse(false); Wait(50); } // the game only starts a new use on a fresh click
        Mouse(true);
        try { Wait(50); for (int t = 0; t < 250 && !Using; t += 15) Wait(15); }
        finally { if (!held) Mouse(false); }
        return before == slot || before < 0 || before > 9 || SwitchTo(before);
    }

    // The game holds a switch back until the current swing ends, so check it happened and ask again if not.
    bool SwitchTo(int slot)
    {
        for (int t = 0; t < 2000; t += 15)
        {
            if (t % 300 == 0) Press(slot);
            if (Selected == slot) return true;
            Wait(15);
        }
        return false;
    }
}

public class Hotkeys
{
    [StructLayout(LayoutKind.Sequential)] struct Msg { public IntPtr Hwnd; public uint Id; public IntPtr W, L; public uint Time; public int X, Y; }
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] static extern bool PeekMessage(out Msg m, IntPtr hwnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjects(uint n, IntPtr handles, bool all, uint ms, uint mask);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

    public class Setup { public bool On = true; public Hotkey[] Slots = new Hotkey[10]; }
    public volatile Setup Current = new Setup(); // replaced as a whole when anything changes
    public event Action<int> Pressed = delegate { };          // slot, raised on this class's thread
    public event Action<List<int>> Taken = delegate { };      // slots whose key another program already has

    readonly Engine engine;
    readonly List<int> ids = new List<int>();
    public Hotkeys(Engine engine) { this.engine = engine; }
    public void Start() { new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal }.Start(); }

    void Run()
    {
        Setup live = null; bool[] down = new bool[7]; Stopwatch clock = Stopwatch.StartNew(); long next = 0;
        while (true)
        {
            MsgWaitForMultipleObjects(0, IntPtr.Zero, false, 15, 0x04FF);
            if (clock.ElapsedMilliseconds >= next || live != null && live != Current)
            {
                next = clock.ElapsedMilliseconds + 60;
                Setup want = Ready() ? Current : null;
                if (want != live) { Drop(); if (want != null) Register(want); live = want; }
            }
            Msg m;
            while (PeekMessage(out m, IntPtr.Zero, 0, 0, 1))
                if (m.Id == 0x0312 && live != null) { Do(live, m.W.ToInt32() / 4); break; }
            for (int b = 4; b <= 6; b++)
            {
                bool now = GetAsyncKeyState(b) < 0, fresh = now && !down[b]; down[b] = now;
                if (!fresh || live == null) continue;
                int mods = (GetAsyncKeyState(0x12) < 0 ? 1 : 0) | (GetAsyncKeyState(0x11) < 0 ? 2 : 0) | (GetAsyncKeyState(0x10) < 0 ? 4 : 0);
                int slot = Array.FindIndex(live.Slots, k => k != null && k.Key == b && k.Mods == mods);
                if (slot < 0) slot = Array.FindIndex(live.Slots, k => k != null && k.Key == b && k.Mods == 0);
                if (slot >= 0) Do(live, slot);
            }
        }
    }

    protected virtual bool Ready()
    {
        GameMemory memory = engine.Memory;
        if (memory == null || !Current.On || Current.Slots.All(k => k == null) || !Engine.Focused(engine.GameId)) return false;
        for (int attempt = 0; attempt < 3; attempt++)
            try { return memory.Playing; }
            catch (IOException) { Thread.Sleep(5); } // the game is tidying its memory
            catch (Exception) { return false; }      // a version of the game this doesn't know
        return false;
    }

    void Register(Setup s)
    {
        List<int> taken = new List<int>();
        for (int i = 0; i < 10; i++)
        {
            Hotkey k = s.Slots[i];
            if (k == null || k.Mouse) continue;
            if (!Add(i * 4, k.Mods, k.Key)) taken.Add(i);
            if (k.Mods != 0) continue;
            // Shift and Ctrl are often held while playing, so a plain key works with them too.
            foreach (int extra in new[] { 4, 2 })
                if (!s.Slots.Any(o => o != null && o.Key == k.Key && o.Mods == extra)) Add(i * 4 + extra / 2, extra, k.Key);
        }
        Taken(taken);
    }

    bool Add(int id, int mods, int key)
    {
        if (!RegisterHotKey(IntPtr.Zero, id, (uint)mods | 0x4000, (uint)key)) return false;
        ids.Add(id); return true;
    }
    void Drop() { foreach (int id in ids) UnregisterHotKey(IntPtr.Zero, id); ids.Clear(); }

    void Do(Setup s, int slot)
    {
        Hotkey k = slot >= 0 && slot < 10 ? s.Slots[slot] : null;
        if (k == null || !Ready()) return;
        try { Use(slot, k.Back); Pressed(slot); }
        catch (IOException) { } // lost sight of the game: stop pressing things
        Msg m; while (PeekMessage(out m, IntPtr.Zero, 0x0312, 0x0312, 1)) { } // presses made meanwhile are stale
    }

    protected virtual void Use(int slot, bool back)
    {
        GameMemory memory = engine.Memory;
        if (memory != null) new Live { Memory = memory, Pid = engine.GameId }.Go(slot, back);
    }

    class Live : Switcher
    {
        public GameMemory Memory; public int Pid;
        T Read<T>(Func<T> f)
        {
            for (int i = 0; ; i++) try { return f(); } catch (IOException) { if (i == 5) throw; Thread.Sleep(5); }
        }
        protected override int Selected { get { return Read(() => Memory.SelectedSlot); } }
        protected override bool Using { get { return Read(() => Memory.UsingItem); } }
        protected override bool Held { get { return GetAsyncKeyState(1) < 0; } }
        protected override void Wait(int ms) { Thread.Sleep(ms); }
        void Check() { if (!Engine.Focused(Pid)) throw new IOException("Terraria isn't in front any more"); }
        protected override void Press(int slot)
        {
            Check();
            byte key = (byte)(slot == 9 ? 0x30 : 0x31 + slot), scan = (byte)(2 + slot);
            keybd_event(key, scan, 0, UIntPtr.Zero);
            try { Thread.Sleep(40); } finally { keybd_event(key, scan, 2, UIntPtr.Zero); }
        }
        protected override void Mouse(bool down)
        {
            if (down) Check(); // letting go is always allowed, so the button can't stay stuck
            mouse_event(down ? 2u : 4u, 0, 0, 0, UIntPtr.Zero);
        }
    }
}
