using System;
using System.Collections.Generic;
using System.Linq;

// A tiny pretend Terraria that follows the rules read from the game's code.
class Sim
{
    public Fisher F; public List<string> Log = new List<string>();
    public long T; public int Clicks; public bool Stopped;
    public Snapshot S = new Snapshot { BaitLeft = 5 };
    public int Hook = 100, Bait = 1; public bool Snap, Dry, CastWorks = true, Bites = true;
    long castAt, gone;
    public Settings Set = new Settings(); public HashSet<int> Got = new HashSet<int>();
    public Sim(int item = 0) { if (item != 0) { Set.Everything = false; Set.Items.Add(item); } F = new Fisher(i => "item" + i, i => Set.Reel(i, Got), i => { Got.Add(i); return Set.Finish(Got); }, Log.Add); }
    public void Run(int ms)
    {
        for (long end = T + ms; T < end && !Stopped; T += 25)
        {
            Bobber b = S.Bobbers.FirstOrDefault();
            if (b != null)
            {
                if (b.State > 0) { if (T >= gone) S.Bobbers.Clear(); }
                else
                {
                    b.Wet = !Dry && T - castAt > 800;
                    long c = (T - castAt) % 8000;
                    bool bite = Bites && b.Wet && c > 5000 && c < 7000;
                    b.BiteTimer = bite ? -100 : 0; b.Hooked = bite ? Hook : 300; b.Bait = Bait;
                }
            }
            Act a = F.Step(S, T);
            if (a == Act.Stop) Stopped = true;
            if (a == Act.Click) Click();
        }
    }
    void Click()
    {
        Clicks++;
        Bobber b = S.Bobbers.FirstOrDefault();
        if (b == null) { if (CastWorks) { S.Bobbers.Add(new Bobber { Id = 7, Hooked = 0 }); castAt = T; } return; }
        if (b.State > 0) return;
        gone = T + 500; b.State = 1;
        if (b.BiteTimer < 0) { S.BaitLeft--; if (Snap || b.Hooked < 0) b.State = 2; else b.BiteTimer = b.Hooked; }
    }
}

static partial class Tests
{
    static int fails;
    static void Ok(string what, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }

    static void Saved()
    {
        string f = System.IO.Path.GetTempFileName();
        var a = new Stats(); a.Add(Happening.Caught, 7); a.Add(Happening.Caught, 7); a.Add(Happening.Caught, 9); a.Add(Happening.LetGo, 1); a.Add(Happening.Snapped, 1);
        Ok("counts add up", a.Caught == 3 && a.Session[7] == 2 && a.LetGo == 1 && a.Lost == 1);
        a.Seconds = 30; bool early = a.PerHour == null; a.Seconds = 1800;
        Ok("rate waits a minute, then is right", early && a.PerHour == 6);
        a.Save(f, new Settings { Everything = false, Items = new HashSet<int> { 2341 }, StopAfter = false }); a.Save(f, new Settings { Everything = false, Items = new HashSet<int> { 2341 }, StopAfter = false });
        var b = new Stats(); Settings s = b.Load(f);
        Ok("totals and choices survive a restart", b.AllTime[7] == 2 && b.AllTime[9] == 1 && b.Session.Count == 0 && !s.Everything && s.Items.Contains(2341) && !s.StopAfter);
        System.IO.File.WriteAllText(f, "garbage\nitem=abc\nitems=,x,\ncaught.x=1\n=");
        Ok("a damaged save file is ignored", new Stats().Load(f).Everything);
        System.IO.File.Delete(f);
    }

    // The real window connected to the running game, off-screen. F6 is never pressed, so nothing is clicked.
    // Live data is checked first; then made-up events are shown to photograph each state.
    static void Live(string dir)
    {
        var faults = Faults();
        string save = dir + "/test.save"; System.IO.File.Delete(save);
        var e = new Engine(); List<FishItem> got = null; View seen = null;
        var m = new MainWindow(e, save); var w = m.Window;
        w.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual; w.Left = -4000; w.Top = 0; w.ShowInTaskbar = false; w.ShowActivated = false;
        e.Items += l => got = l; e.Changed += v => seen = v;
        w.Show(); Pump(400); typeof(MainWindow).GetField("keyTaken", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(m, false); m.Render(new View { Phase = Phase.Offline }); Pump(300); Shot(w, dir + "/w0.png");
        e.Start();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 30000 && (got == null || seen == null || seen.Bait < 0)) Pump(50);
        Ok("connected in " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s", got != null && seen != null && seen.Bait >= 0);
        if (got == null) return;
        Console.WriteLine("live: " + seen.Phase + ", bait " + seen.Bait + ", night " + seen.Night + ", blood moon " + seen.BloodMoon + ", " + (seen.Blocked ?? "not blocked"));
        Ok(got.Count + " items, all with pictures", got.Count == 128 && got.All(g => g.Sprite != null));
        Ok("sorted by name", got.Select(g => g.Name).SequenceEqual(got.Select(g => g.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)));
        for (int i = 0; i < 100 && e.Memory == null; i++) Pump(50);
        string readings = ""; bool readable = false;
        for (int i = 0; i < 20 && !readable; i++) try { int[] bag = e.Memory.ReadInventory(); readings = "playing " + e.Memory.Playing + ", in a world " + e.Memory.InWorld + ", slot " + e.Memory.SelectedSlot + ", using " + e.Memory.UsingItem + ", " + bag.Count(x => x > 0) + " items"; readable = bag.All(x => x >= 0 && x < 7000); } catch (System.IO.IOException) { Pump(30); }
        Ok("hotbar can be read: " + readings, readable && !(e.Memory.Playing && !e.Memory.InWorld));
        Sheet(got, dir + "/sheet.png");
        Pump(600); Shot(w, dir + "/w1.png");
        var pic = m.Pond.Source as System.Windows.Media.Imaging.WriteableBitmap; var colours = new int[pic == null ? 1 : pic.PixelWidth * pic.PixelHeight];
        if (pic != null) pic.CopyPixels(colours, pic.PixelWidth * 4, 0);
        Ok("the pond is drawn across the window", pic != null && pic.PixelWidth * 3 >= w.ActualWidth - 20 && colours.Distinct().Count() > 12);

        // detach live updates so the staged states stay put
        typeof(Engine).GetField("Changed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(e, (Action<View>)(v => { }));
        ((System.Windows.Controls.RadioButton)w.FindName("Some")).IsChecked = true;
        var list = (System.Windows.Controls.ListBox)w.FindName("List"); var search = (System.Windows.Controls.TextBox)w.FindName("Search");
        search.Text = "shark"; Pump(50);
        Ok("search finds the two sharks", list.Items.Count == 2);
        m.Toggle((ItemView)list.Items[0]); Pump(50);
        Ok("ticking an item sets the target", !e.Settings.Everything && e.Settings.Items.SetEquals(new[] { 2341 }));
        search.Text = "crate"; Pump(50); m.Toggle((ItemView)list.Items[0]); m.Toggle((ItemView)list.Items[1]); Pump(50);
        Ok("searching elsewhere keeps the first and adds more", e.Settings.Items.Count == 3 && e.Settings.Items.Contains(2341));
        m.Toggle((ItemView)list.Items[1]); search.Text = ""; Pump(50);
        Ok("ticking again removes it", e.Settings.Items.Count == 2 && list.Items.Cast<ItemView>().Count(x => x.Chosen) == 2);
        Ok("the stop switch follows the number of items", ((System.Windows.Controls.CheckBox)w.FindName("StopAfter")).Content.ToString() == "Stop once I have one of each");
        m.Render(new View { Phase = Phase.Waiting, Fishing = true, Bait = 13 }); Pump(1500);
        foreach (int id in new[] { 2290, 2290, 2290, 2334, 2290, 2297, 2334, 2336 }) m.Happen(Happening.Caught, id);
        m.Happen(Happening.LetGo, 2300); m.Happen(Happening.Snapped, 2300); Pump(1800);
        m.Render(new View { Phase = Phase.Biting, Fishing = true, Bait = 12, Hooked = 2341 }); Pump(700); Shot(w, dir + "/w2.png");
        m.Render(new View { Phase = Phase.Reeling, Fishing = true, Bait = 4, Night = true }); m.Happen(Happening.Caught, 2341); Pump(420); Shot(w, dir + "/w3.png");
        Pump(2500);
        ((System.Windows.Controls.RadioButton)w.FindName("Everything")).IsChecked = true;
        m.Render(new View { Phase = Phase.Waiting, Fishing = true, Blocked = "close your inventory", Bait = 4, Night = true, BloodMoon = true }); Pump(2500); Shot(w, dir + "/w4.png");
        Press(w, "Reset"); Pump(400); Shot(w, dir + "/w5.png"); Press(w, "ResetSession"); Pump(300);
        var kept = new Stats(); kept.Load(save);
        Ok("reset clears the session and keeps all time", ((System.Windows.Controls.StackPanel)w.FindName("Catches")).Children.Count == 0 && kept.AllTime[2290] == 4);
        Press(w, "Reset"); Press(w, "ResetAll"); Pump(100); kept = new Stats(); kept.Load(save);
        Ok("reset all clears the saved totals", kept.AllTime.Count == 0);
        w.Close(); NoFaults(faults);
        Ok("choices saved on close", new Stats().Load(save).Items.Count == 2);
    }
    static void Press(System.Windows.Window w, string button) { ((System.Windows.Controls.Button)w.FindName(button)).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }
    static T Hidden<T>(object of, string field) { return (T)of.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(of); }

    // The other three tabs, photographed and checked.
    static void Pages(System.Windows.Window w, MainWindow m, string dir)
    {
        Action<string> go = n => { ((System.Windows.Controls.RadioButton)w.FindName(n)).IsChecked = true; Pump(700); };
        Func<string, string> text = n => ((System.Windows.Controls.TextBlock)w.FindName(n)).Text;
        Hub hub = Hidden<Hub>(m, "hub"); HotkeysTab keys = Hidden<HotkeysTab>(m, "hotkeys");
        for (int i = 0; i < 100 && hub.Text == null; i++) Pump(50);
        Ok("pictures and descriptions found", hub.Text != null && hub.Text.Tooltip(hub.Wiki.Find("Rod of Discord")).Contains("Teleports"));

        go("HotkeysTab"); Shot(w, dir + "/h1.png");
        var held = new int[58]; int[] ids = { 757, 1326, 3541, 1571, 2294, 3467, 499, 50, 0, 3384 }; ids.CopyTo(held, 0);
        hub.Carried = held; keys.Carry(held, 0);
        System.Reflection.MethodInfo assign = typeof(HotkeysTab).GetMethod("Assign", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Action<int, int> give = (slot, key) => { Hidden<System.Windows.Controls.Button[]>(keys, "bar")[slot].RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); keys.Listen(true); assign.Invoke(keys, new object[] { key }); };
        give(2, 0x56); give(6, 0x5A); give(1, 5); give(1, 0x52); Pump(300); Shot(w, dir + "/h2.png");
        Ok("hotkeys: a teleport defaults to use once, a weapon to staying", hub.Stats.Other["hotkey.1"] == "82,0,1" && hub.Stats.Other["hotkey.2"] == "86,0,0");
        Ok("hotkeys: warns when replacing one of Terraria's keys", text("KeyNote").Contains("your mount"));
        give(2, 0x52);
        Ok("hotkeys: a key moves rather than being on two slots", !hub.Stats.Other.ContainsKey("hotkey.1") && hub.Stats.Other["hotkey.2"] == "82,0,0" && text("KeyNote").Contains("was on slot 2"));
        keys.Listen(true); assign.Invoke(keys, new object[] { 0x31 }); Pump(200); Shot(w, dir + "/h3.png");
        Ok("hotkeys: number keys are refused with a reason", keys.Listening && text("KeyNote").Contains("number keys")); keys.Listen(false);

        go("WikiTab"); Pump(400); Shot(w, dir + "/k1.png");
        int n2 = 2; foreach (string name in new[] { "Night's Edge", "Rod of Discord", "Wood", "Zenith", "Shroomite Helmet", "Golden Crate", "Hermes Boots" })
        { hub.OpenItem(hub.Wiki.Find(name)); Pump(700); Shot(w, dir + "/k" + n2++ + ".png"); }
        var search = (System.Windows.Controls.TextBox)w.FindName("WikiSearch"); var list = (System.Windows.Controls.ListBox)w.FindName("WikiList");
        search.Text = "terra"; Pump(100); Ok("wiki search puts names that start with it first", ((WikiRow)list.Items[0]).Name.StartsWith("Terra")); Pump(300); Shot(w, dir + "/k9.png");
        Press(w, "Back"); Ok("wiki: back returns to the last item", text("GuideSays").StartsWith("Golden Crate") || text("GuideSays").Contains("Golden Crate")); search.Text = "";

        go("BossesTab"); Pump(600); Shot(w, dir + "/b1.png"); var scroll = (System.Windows.Controls.ScrollViewer)w.FindName("BossScroll"); scroll.ScrollToVerticalOffset(560); Pump(200); Shot(w, dir + "/b2.png");
        for (int i = 1; i < hub.Guide.Bosses.Count; i++) { hub.OpenBoss(hub.Guide.Bosses[i]); Pump(650); Shot(w, dir + "/boss" + i.ToString("00") + ".png"); }

        go("FishingTab");
    }
    static System.IO.StringWriter Faults()
    {
        var faults = new System.IO.StringWriter(); System.Diagnostics.PresentationTraceSources.Refresh(); // broken bindings and colour names in the layout
        foreach (var src in new[] { System.Diagnostics.PresentationTraceSources.DataBindingSource, System.Diagnostics.PresentationTraceSources.ResourceDictionarySource }) { src.Switch.Level = System.Diagnostics.SourceLevels.Warning; src.Listeners.Add(new System.Diagnostics.TextWriterTraceListener(faults)); }
        return faults;
    }
    static void NoFaults(System.IO.StringWriter faults) // WPF's own list style is noisy about alignment, so that is left out
    {
        string wrong = string.Join("\n", faults.ToString().Split('\n').Where(l => l.Contains("Error") && !l.Contains("ContentAlignment")));
        Ok("no broken bindings in the layout " + wrong, wrong == "");
    }

    // The other tabs. They don't need the game to be running.
    static void Tour(string dir)
    {
        var faults = Faults(); string save = dir + "/tour.save"; System.IO.File.Delete(save); var m = new MainWindow(new Engine(), save); var w = m.Window;
        w.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual; w.Left = -4000; w.Top = 0; w.ShowInTaskbar = false; w.ShowActivated = false; w.Show();
        Pages(w, m, dir);
        var me = System.Diagnostics.Process.GetCurrentProcess(); var now = (System.Windows.Media.Imaging.WriteableBitmap)m.Pond.Source; var before = new int[now.PixelWidth * now.PixelHeight]; var after = new int[before.Length]; now.CopyPixels(before, now.PixelWidth * 4, 0); double c0 = me.TotalProcessorTime.TotalSeconds; Pump(4000); me.Refresh();
        Console.WriteLine("CPU while animating: " + ((me.TotalProcessorTime.TotalSeconds - c0) / 4 * 100).ToString("0") + "% of one core, memory " + me.PrivateMemorySize64 / 1048576 + " MB");
        now = (System.Windows.Media.Imaging.WriteableBitmap)m.Pond.Source; now.CopyPixels(after, now.PixelWidth * 4, 0); Ok("the pond is still moving after visiting every tab", !after.SequenceEqual(before));
        w.Close(); NoFaults(faults);
    }

    // Draws one item page out of every "of", and every boss page. Several of these run side by side.
    static void Everything(int part, int of)
    {
        var m = new MainWindow(new Engine(), System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TerrariumFisherTest" + part + ".save")); var w = m.Window; Hub hub = Hidden<Hub>(m, "hub");
        w.WindowStartupLocation = System.Windows.WindowStartupLocation.Manual; w.Left = -4000; w.ShowInTaskbar = false; w.ShowActivated = false; w.Show();
        for (int i = 0; i < 200 && hub.Text == null; i++) Pump(50);
        ((System.Windows.Controls.RadioButton)w.FindName("WikiTab")).IsChecked = true; Pump(300);
        var sw = System.Diagnostics.Stopwatch.StartNew(); var bad = new List<string>(); var times = new List<KeyValuePair<long, string>>(); WikiTab wiki = Hidden<WikiTab>(m, "wiki");
        for (int i = part; i < hub.Wiki.Sorted.Count; i += of)
        {
            Item it = hub.Wiki.Sorted[i]; long t0 = sw.ElapsedMilliseconds; try { wiki.Open(it); w.UpdateLayout(); } catch (Exception x) { bad.Add(it.Name + ": " + x.Message); }
            times.Add(new KeyValuePair<long, string>(sw.ElapsedMilliseconds - t0, it.Name));
        }
        times = times.OrderByDescending(x => x.Key).ToList();
        Ok("part " + part + ": " + times.Count + " item pages draw, " + times[times.Count / 2].Key + " ms typical, slowest " + string.Join(", ", times.Take(3).Select(x => x.Value + " " + x.Key + " ms")) + " " + string.Join("; ", bad.Take(3)), bad.Count == 0);
        if (part == 0)
        {
            BossesTab bosses = Hidden<BossesTab>(m, "bosses"); ((System.Windows.Controls.RadioButton)w.FindName("BossesTab")).IsChecked = true;
            for (int c = 0; c < 4; c++) { typeof(BossesTab).GetField("role", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(bosses, c); foreach (Boss b in hub.Guide.Bosses) { bosses.Open(b); w.UpdateLayout(); } }
            Ok("every boss page draws for every class", true);
        }
        w.Close();
    }
    static void Pump(int ms)
    {
        var f = new System.Windows.Threading.DispatcherFrame();
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start();
        System.Windows.Threading.Dispatcher.PushFrame(f);
    }
    static void Shot(System.Windows.Window w, string file)
    {
        var root = (System.Windows.FrameworkElement)w.Content;
        var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen()) dc.DrawRectangle(w.Background, null, new System.Windows.Rect(0, 0, root.ActualWidth, root.ActualHeight));
        b.Render(dv); b.Render(root); Png(b, file);
    }
    static void Sheet(List<FishItem> items, string file)
    {
        var dv = new System.Windows.Media.DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(System.Windows.Media.Brushes.SlateBlue, null, new System.Windows.Rect(0, 0, 960, 480));
            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i].Sprite; if (s == null) continue;
                var b = System.Windows.Media.Imaging.BitmapSource.Create(s.W, s.H, 96, 96, System.Windows.Media.PixelFormats.Pbgra32, null, s.Pixels, s.W * 4);
                dc.DrawImage(b, new System.Windows.Rect(i % 16 * 60 + 4, i / 16 * 60 + 4, s.W, s.H));
            }
        }
        var r = new System.Windows.Media.Imaging.RenderTargetBitmap(960, 480, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); r.Render(dv); Png(r, file);
    }
    static void Png(System.Windows.Media.Imaging.BitmapSource b, string file)
    {
        var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b));
        using (var f = System.IO.File.Create(file)) e.Save(f);
    }
    static void Check(string what, bool ok, Sim s)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
        if (!ok) { fails++; Console.WriteLine("   clicks=" + s.Clicks + " stopped=" + s.Stopped + " log=" + string.Join(" / ", s.Log)); }
    }
    [STAThread] static int Main()
    {
        string[] parts = Environment.GetCommandLineArgs();
        if (parts.Length == 3) { Tour(parts[2]); return fails; }
        if (parts.Length == 4) { Everything(int.Parse(parts[2]), int.Parse(parts[3])); return fails; }
        Sim s = new Sim(); s.Run(120000);
        Check("fishes until bait runs out: 5 catches, 10 clicks, stops", s.F.Catches == 5 && s.Clicks == 10 && s.Stopped && s.Log.Last() == "Out of bait.", s);
        s = new Sim { Bites = false }; s.Run(60000);
        Check("no bite: casts once and waits", s.Clicks == 1 && !s.Stopped, s);
        s = new Sim(100); s.Run(60000);
        Check("stops after landing the wanted item", s.F.Catches == 1 && s.Clicks == 2 && s.Stopped && s.S.Bobbers.Count == 0, s);
        s = new Sim(100) { Snap = true }; s.Run(15000);
        Check("snapped line isn't a catch and it carries on", s.F.Catches == 0 && s.Clicks >= 3 && s.Log.Any(l => l.Contains("snapped")), s);
        s = new Sim { Hook = -586 }; s.Run(30000);
        Check("enemy bites are let go", s.Clicks == 1 && !s.Stopped && s.Log.Count(l => l.Contains("enemy")) == 4, s);
        s = new Sim { Hook = -586 }; s.Set.Enemies = true; s.Run(15000);
        Check("enemies are reeled in when asked, and not called a snapped line", s.Clicks >= 3 && s.Log.Contains("Reeled in an enemy.") && !s.Log.Any(l => l.Contains("snapped")), s);
        Saved(); Choices(); Bar(); Loop(); Knowledge();
        s = new Sim(555); s.Run(30000);
        Check("only-this-item: others let go, no bait used, no recast", s.Clicks == 1 && s.S.BaitLeft == 5 && !s.Stopped && s.Log.Count(l => l == "Let go: item100") >= 3, s);
        s.Hook = 555; s.Run(9000);
        Check("only-this-item: then catches it and stops", s.F.Catches == 1 && s.Clicks == 2 && s.Stopped && s.S.BaitLeft == 4, s);
        s = new Sim(100); s.Set.StopAfter = false; s.Run(120000);
        Check("only-this-item without stopping: keeps going until bait is gone", s.F.Catches == 5 && s.Stopped, s);
        s = new Sim(555); s.Run(9000); s.Set.Everything = true; s.Run(9000);
        Check("changing the menu mid-session takes effect", s.F.Catches >= 1, s);
        s = new Sim { Bait = 2673 }; s.Run(30000);
        Check("Truffle Worm never reeled in", s.Clicks == 1 && s.Stopped, s);
        s = new Sim { CastWorks = false }; s.Run(30000);
        Check("gives up after 3 failed casts", s.Clicks == 3 && s.Stopped, s);
        s = new Sim { Dry = true }; s.Run(120000);
        Check("gives up when it keeps missing the water", s.Stopped && s.Clicks <= 6, s);
        s = new Sim(); s.S.Blocked = "inventory"; s.Run(30000);
        Check("never clicks while blocked", s.Clicks == 0, s);
        s.S.Blocked = null; s.Run(9000);
        Check("resumes once unblocked", s.F.Catches == 1, s);
        s = new Sim(100); s.Set.Items.Add(200); s.Run(20000); int first = s.F.Catches; s.Hook = 200; s.Run(20000);
        Check("two wanted items: lands one of each, then stops", first == 1 && s.F.Catches == 2 && s.Stopped && s.S.BaitLeft == 3, s);
        if (Environment.GetCommandLineArgs().Length > 1) Live(Environment.GetCommandLineArgs()[1]);
        return fails;
    }
}
