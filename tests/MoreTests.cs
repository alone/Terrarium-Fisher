using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// A pretend hotbar: switches wait for the current swing to end, and a new use needs a fresh click.
class FakeBar : Switcher
{
    public int Slot, Wanted = -1, T, SwingEnds; public bool Button, Fresh = true, PlayerHolds, Deaf; public List<string> Did = new List<string>();
    protected override int Selected { get { return Slot; } }
    protected override bool Using { get { return T < SwingEnds; } }
    protected override bool Held { get { return PlayerHolds; } }
    protected override void Press(int s) { if (!Deaf) Wanted = s; Tick(); }
    protected override void Mouse(bool down) { if (!down) Fresh = true; Button = down; Tick(); }
    protected override void Wait(int ms) { T += ms; Tick(); }
    void Tick()
    {
        if (T < SwingEnds) return;
        if (Wanted >= 0) { Slot = Wanted; Wanted = -1; }
        if (Button && Fresh) { Did.Add("used " + Slot); SwingEnds = T + 400; Fresh = false; }
    }
}

// The real hotkey thread, with the game left out.
class LoopedHotkeys : Hotkeys
{
    public volatile bool Play; public List<string> Did = new List<string>();
    public LoopedHotkeys() : base(new Engine()) { }
    protected override bool Ready() { return Play && Current.On; }
    protected override void Use(int slot, bool back) { lock (Did) Did.Add(slot + (back ? " once" : "")); }
}

static partial class Tests
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    // Uses F24, which no keyboard has, and only while it is registered, so no other program sees it.
    static void Loop()
    {
        var h = new LoopedHotkeys(); var s = new Hotkeys.Setup(); s.Slots[3] = new Hotkey { Key = 0x87, Back = true }; h.Current = s; h.Start(); System.Threading.Thread.Sleep(200);
        bool free = RegisterHotKey(IntPtr.Zero, 9, 0, 0x87); if (free) UnregisterHotKey(IntPtr.Zero, 9);
        Ok("hotkeys: no key is taken while you're not playing", free);
        h.Play = true; System.Threading.Thread.Sleep(250);
        bool taken = !RegisterHotKey(IntPtr.Zero, 9, 0, 0x87); if (!taken) UnregisterHotKey(IntPtr.Zero, 9);
        var sw = System.Diagnostics.Stopwatch.StartNew(); long quick = -1;
        if (taken) { keybd_event(0x87, 0, 0, UIntPtr.Zero); while (sw.ElapsedMilliseconds < 1000 && h.Did.Count == 0) System.Threading.Thread.Sleep(1); quick = sw.ElapsedMilliseconds; keybd_event(0x87, 0, 2, UIntPtr.Zero); }
        Ok("hotkeys: a real key press gets through in " + quick + " ms", taken && string.Join(",", h.Did) == "3 once" && quick < 60);
        h.Play = false; System.Threading.Thread.Sleep(250);
        free = RegisterHotKey(IntPtr.Zero, 9, 0, 0x87); if (free) UnregisterHotKey(IntPtr.Zero, 9);
        Ok("hotkeys: the key is given back when you stop playing", free);
    }

    static void Choices()
    {
        var got = new HashSet<int>(); var s = new Settings { Everything = false, StopAfter = true, Items = new HashSet<int> { 5, 6 } };
        Ok("several items: wanted ones are reeled in, others aren't", s.Reel(5, got) && s.Reel(6, got) && !s.Reel(7, got) && !s.Reel(-3, got));
        got.Add(5);
        Ok("several items: one of each, then stop", !s.Finish(got) && !s.Reel(5, got) && s.Reel(6, got)); got.Add(6);
        Ok("several items: finished once all are landed", s.Finish(got));
        s.StopAfter = false;
        Ok("several items: without stopping, all keep counting", !s.Finish(got) && s.Reel(5, got));
        Ok("nothing chosen never counts as finished", !new Settings { Everything = false }.Finish(got));

        string f = System.IO.Path.GetTempFileName();
        System.IO.File.WriteAllText(f, "everything=False\nenemies=False\nstopafter=True\nitem=2341\ncaught.2290=9\n");
        var st = new Stats(); Settings old = st.Load(f);
        Ok("a version 1 save still loads", !old.Everything && old.Items.SetEquals(new[] { 2341 }) && st.AllTime[2290] == 9);
        st.Other["hotkey.4"] = new Hotkey { Key = 0x52, Mods = 2, Back = true }.ToString(); old.Items.Add(5); st.Save(f, old);
        var again = new Stats(); Settings s2 = again.Load(f); Hotkey k = Hotkey.Parse(again.Other["hotkey.4"]);
        Ok("several items and hotkeys survive a restart", s2.Items.SetEquals(new[] { 2341, 5 }) && k.Key == 0x52 && k.Mods == 2 && k.Back && k.Name == "Ctrl+R");
        again.Add(Happening.Caught, 2290); again.Reset(false);
        Ok("resetting the session keeps the all-time totals", again.Caught == 0 && again.Session.Count == 0 && again.AllTime[2290] == 10);
        again.Reset(true); again.Save(f, s2); var clean = new Stats(); clean.Load(f);
        Ok("resetting everything clears the saved totals but not the choices", clean.AllTime.Count == 0 && clean.Other.ContainsKey("hotkey.4"));
        System.IO.File.Delete(f);
    }

    static void Bar()
    {
        var b = new FakeBar { Slot = 2 };
        Ok("hotkey: switches and stays", b.Go(5, false) && b.Slot == 5 && b.Did.Count == 0);
        b = new FakeBar { Slot = 2 };
        Ok("hotkey: uses once and returns", b.Go(5, true) && b.Slot == 2 && string.Join(",", b.Did) == "used 5" && !b.Button);
        b = new FakeBar { Slot = 2, SwingEnds = 700 };
        Ok("hotkey: waits for the current swing to finish", b.Go(5, true) && b.Slot == 2 && string.Join(",", b.Did) == "used 5");
        b = new FakeBar { Slot = 2, SwingEnds = 300, Button = true, PlayerHolds = true, Fresh = false };
        Ok("hotkey: works while attack is held, and leaves it held", b.Go(5, true) && b.Slot == 2 && b.Did[0] == "used 5" && b.Button);
        b = new FakeBar { Slot = 5 };
        Ok("hotkey: using the slot already in hand", b.Go(5, true) && b.Slot == 5 && b.Did.Count == 1);
        b = new FakeBar { Slot = 2, Deaf = true };
        Ok("hotkey: never uses the wrong item if the switch fails", !b.Go(5, true) && b.Did.Count == 0);
        Ok("hotkey: number keys, F6 and F12 are refused", Hotkey.Refuse(0x31, 0) != null && Hotkey.Refuse(0x75, 0) != null && Hotkey.Refuse(0x7B, 0) != null && Hotkey.Refuse(0x52, 0) == null);
        Ok("hotkey: damaged settings are ignored", Hotkey.Parse("x") == null && Hotkey.Parse("49,0,1") == null && Hotkey.Parse(null) == null);
    }

    static void Knowledge()
    {
        var w0 = System.Diagnostics.Stopwatch.StartNew(); var w = new Wiki(); var g = new Guide(w); long ms = w0.ElapsedMilliseconds;
        Ok("wiki loads: " + w.Items.Count + " items in " + ms + " ms", w.Items.Count > 6000 && ms < 1500);
        Item edge = w.Find("Night's Edge"); Recipe r = w.Main(edge);
        Ok("Night's Edge is made from four swords at an altar", r.Needs.Count == 4 && w.Station(r.Station) == "Demon or Crimson Altar");
        var raw = w.Raw(w.Find("Molten Pickaxe"), 1); Console.WriteLine("   Molten Pickaxe: " + string.Join(", ", raw.Select(n => n.Count + " " + n.Label)));
        Ok("raw materials reach the ore", raw.Any(n => n.Item.Name == "Hellstone") && raw.Any(n => n.Item.Name == "Obsidian"));
        Ok("recipes that make several are counted right", w.Raw(w.Find("Torch"), 3).Sum(n => n.Count) == 2 && w.Raw(w.Find("Torch"), 4).Sum(n => n.Count) == 4 && w.Raw(w.Find("Torch"), 4).Any(n => n.Label == "Any Wood"));
        Ok("Wood is raw, not made from platforms", w.Main(w.Find("Wood")) == null);
        w0.Restart(); int trees = 0; foreach (Item i in w.Sorted) { if (w.Tree(i, 1).Recipe != null) trees++; w.Raw(i, 1); }
        Ok(trees + " crafting trees all come to an end, " + w0.ElapsedMilliseconds + " ms", trees > 2500);
        Ok("Rod of Discord: dropped by Chaos Elemental", w.Sources(w.Find("Rod of Discord")).Any(s => s.Kind == "drop" && s.Who == "Chaos Elemental"));
        Ok("Reaver Shark: fished at the Ocean", w.Sources(w.Find("Reaver Shark")).Any(s => s.Kind == "fish" && s.Detail.Contains("Ocean")));
        Ok("Minishark: sold by the Arms Dealer for 35 gold", w.Sources(w.Find("Minishark")).Any(s => s.Who == "Arms Dealer" && s.Detail.StartsWith("35 gold")));
        Ok("Hermes Boots: chests are explained", w.Place(w.Find("Hermes Boots")).Contains("chest"));
        Ok("Any Iron Bar counts for lead too", w.UsedIn(w.Find("Lead Bar")).Any(x => x.Needs.Any(n => n.Any == "Any Iron Bar")));

        // every {name} and gear list entry in the texts must be a real item
        var wrong = new List<string>();
        foreach (string line in Wiki.Lines("bosses.txt").Concat(Wiki.Lines("places.txt")))
        {
            foreach (Match m in Regex.Matches(line, "\\{(.+?)\\}")) if (w.Find(m.Groups[1].Value) == null) wrong.Add(m.Groups[1].Value);
            var gear = Regex.Match(line, "^\\w+\\.(weapons|accessories|buffs|ammo|armor) (.*)$");
            if (gear.Success) foreach (string part in gear.Groups[2].Value.Split(gear.Groups[1].Value == "armor" ? new[] { '|', ',' } : new[] { ';' }))
                { string n = part.Contains(":") ? part.Split(':')[1].Trim() : part.Trim(); if (w.Find(n) == null) wrong.Add(n); }
        }
        foreach (string line in Wiki.Lines("places.txt")) foreach (string n in line.Split('\t')[0].Split(';').Select(x => x.Trim())) if (!n.Contains("*") && w.Find(n) == null) wrong.Add(n);
        Ok("every item named in the guides exists " + string.Join(", ", wrong.Distinct()), wrong.Count == 0);
        Ok("18 bosses, each with a scene, steps, tips and gear for every class", g.Bosses.Count == 19 && g.Bosses.All(b => b.Scene != null && b.Tips.Count > 1 && b.Where != null && (b.Npcs.Length == 0 || b.How.Count > 0 && b.After != null)
            && Guide.Classes.All(c => { string k = c.ToLowerInvariant(); return g.Gear(b, k + ".weapons").Count > 4 && g.Armor(b, k + ".armor").Count > 0 && g.Gear(b, k + ".accessories").Count > 0 && g.Text(b, k + ".combo") != ""; })));

        // before or after the Wall of Flesh
        Func<string, bool?> late = n => w.Hardmode(w.Find(n));
        var odd = "Night's Edge;Hermes Boots;Molten Pickaxe;Shield of Cthulhu;Bee Keeper;Magic Mirror;Cell Phone;Terraspark Boots;Golden Crate;Iron Bar;Fishing Potion;Water Bucket;Demon Conch;Minishark".Split(';').Where(n => late(n) != false)
            .Concat("Terra Blade;Zenith;Rod of Discord;Megashark;Ankh Shield;Hallowed Bar;Excalibur;Cobalt Ore;Luminite;Soul of Light;Warrior Emblem;Breaker Blade;Titanium Crate;Mimic Banner;Plantera Mask;Angel Wings;Drill Containment Unit".Split(';').Where(n => late(n) != true)).ToArray();
        Ok("well-known items are on the right side of Hardmode " + string.Join(", ", odd), odd.Length == 0);
        var none = w.Sorted.Where(i => w.Hardmode(i) == null).Select(i => i.Name).ToArray(); Ok("every item says whether it's a Hardmode item " + string.Join(", ", none.Take(5)), none.Length == 0);
        var mixed = w.Sorted.Where(i => w.Hardmode(i) == false && w.Recipes(i).Count > 0 && w.Sources(i).Count == 0 && w.Place(i) == null && w.Recipes(i).All(way => way.Needs.Any(n => n.Others == null && w.Hardmode(n.Item) == true))).Select(i => i.Name).ToArray();
        Ok("nothing made only from Hardmode items counts as early " + string.Join(", ", mixed.Take(5)), mixed.Length == 0);

        // names, notes and headings on every page's colours
        var faint = new List<string>();
        foreach (int page in BossStage.Pages.Concat(new[] { HallowStage.Page, HouseStage.Page }))
        {
            var c = Hub.Shades(page); Action<string, System.Windows.Media.Color, System.Windows.Media.Color, double> see = (n, a, b, least) => { double q = Contrast(a, b); if (q < least) faint.Add(page.ToString("X6") + " " + n + " " + q.ToString("0.0")); };
            foreach (string on in new[] { "Bed", "Inset", "Raised", "Hover" }) { see("Muted on " + on, c["Muted"], c[on], 4.5); see("Text on " + on, System.Windows.Media.Color.FromRgb(0xF2, 0xF4, 0xFF), c[on], 4.5); }
            foreach (var name in Hub.NameColours) see("name " + name.ToString().Substring(3) + " on Raised", name, c["Raised"], 4.5); see("Gold on Bed", System.Windows.Media.Color.FromRgb(0xFF, 0xD8, 0x4A), c["Bed"], 4.5); see("Line on Inset", c["Line"], c["Inset"], 3);
        }
        Ok("all text stands out on every page (" + faint.Count + " don't) " + string.Join("; ", faint.Take(14)), faint.Count == 0);

        // nothing may be recommended for a boss if you can only get it by beating that boss or a later one
        var early = new List<string>(); var memo = new Dictionary<int, int>();
        for (int at = 0; at < g.Bosses.Count; at++)
            foreach (string c in Guide.Classes.Select(x => x.ToLowerInvariant()).Concat(new[] { "all" }))
                foreach (Item i in g.Gear(g.Bosses[at], c + ".weapons").Concat(g.Gear(g.Bosses[at], c + ".accessories")).Concat(g.Gear(g.Bosses[at], c + ".buffs")).Concat(g.Gear(g.Bosses[at], c + ".ammo")).Concat(g.Armor(g.Bosses[at], c + ".armor").SelectMany(a => a.Pieces)))
                { int need = After(w, g, i, new HashSet<int>()); if (need >= at && need < 99) early.Add(g.Bosses[at].Name + ": " + i.Name); }
        Ok("no gear is recommended before you can get it " + string.Join(", ", early.Distinct()), early.Count == 0);
        Ok("every recommended item says how to get it", g.Bosses.SelectMany(b => Guide.Classes.Select(x => x.ToLowerInvariant()).Concat(new[] { "all" }).SelectMany(c => g.Gear(b, c + ".weapons").Concat(g.Gear(b, c + ".accessories")).Concat(g.Gear(b, c + ".buffs")).Concat(g.Armor(b, c + ".armor").SelectMany(a => a.Pieces))))
            .All(i => w.Recipes(i).Count > 0 || w.Sources(i).Count > 0 || w.Place(i) != null));
    }

    static double Contrast(System.Windows.Media.Color a, System.Windows.Media.Color b) { double x = Bright(a), y = Bright(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
    static double Bright(System.Windows.Media.Color c) { Func<byte, double> f = v => { double u = v / 255.0; return u <= .03928 ? u / 12.92 : Math.Pow((u + .055) / 1.055, 2.4); }; return .2126 * f(c.R) + .7152 * f(c.G) + .0722 * f(c.B); }

    // The earliest boss (by position) that must fall before an item can be had, or -1.
    static int After(Wiki w, Guide g, Item i, HashSet<int> above)
    {
        if (!above.Add(i.Id)) return 99;
        int best = 100;
        foreach (Recipe r in w.Recipes(i)) best = Math.Min(best, r.Needs.Max(n => After(w, g, n.Item, above)));
        foreach (Source s in w.Sources(i))
        {
            string bag = s.Kind == "bag" ? Regex.Match(s.Who, "Treasure Bag \\((.+)\\)").Groups[1].Value.Replace("The ", "") : "";
            int at = s.Kind == "drop" && s.Npc != null ? g.Bosses.FindIndex(b => b.Npcs.Contains(s.Npc.Id)) : bag != "" ? g.Bosses.FindIndex(b => b.Name.Replace("The ", "") == bag) : -1;
            best = Math.Min(best, at);
        }
        above.Remove(i.Id);
        return best == 100 ? -1 : best;
    }
}
