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
    public Settings Set = new Settings();
    public Sim(int item = 0) { if (item != 0) { Set.Everything = false; Set.Item = item; } F = new Fisher(i => "item" + i, i => Set.Reel(i), i => Set.Finish(i), Log.Add); }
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

static class Tests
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
        a.Save(f, new Settings { Everything = false, Item = 2341, StopAfter = false }); a.Save(f, new Settings { Everything = false, Item = 2341, StopAfter = false });
        var b = new Stats(); Settings s = b.Load(f);
        Ok("totals and choices survive a restart", b.AllTime[7] == 2 && b.AllTime[9] == 1 && b.Session.Count == 0 && !s.Everything && s.Item == 2341 && !s.StopAfter);
        System.IO.File.WriteAllText(f, "garbage\nitem=abc\ncaught.x=1\n=");
        Ok("a damaged save file is ignored", new Stats().Load(f).Everything);
        System.IO.File.Delete(f);
    }

    // The real window connected to the running game, off-screen. F6 is never pressed, so nothing is clicked.
    // Live data is checked first; then made-up events are shown to photograph each state.
    static void Live(string dir)
    {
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
        Sheet(got, dir + "/sheet.png");
        Pump(600); Shot(w, dir + "/w1.png");
        var pic = m.Pond.Source as System.Windows.Media.Imaging.WriteableBitmap; var colours = new int[pic == null ? 1 : pic.PixelWidth * pic.PixelHeight];
        if (pic != null) pic.CopyPixels(colours, pic.PixelWidth * 4, 0);
        Ok("the pond is drawn across the window", pic != null && pic.PixelWidth * 3 >= w.ActualWidth - 20 && colours.Distinct().Count() > 12);

        // detach live updates so the staged states stay put
        typeof(Engine).GetField("Changed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(e, (Action<View>)(v => { }));
        ((System.Windows.Controls.RadioButton)w.FindName("One")).IsChecked = true;
        var list = (System.Windows.Controls.ListBox)w.FindName("List"); var search = (System.Windows.Controls.TextBox)w.FindName("Search");
        search.Text = "shark"; Pump(50);
        Ok("search finds the two sharks", list.Items.Count == 2);
        list.SelectedIndex = 0; Pump(50);
        Ok("picking sets the target", !e.Settings.Everything && e.Settings.Item == 2341);
        search.Text = "crate"; Pump(50);
        Ok("searching elsewhere keeps the target", e.Settings.Item == 2341);
        search.Text = ""; Pump(50);
        Ok("clearing the search shows it selected", ((ItemView)list.SelectedItem).Id == 2341);
        m.Render(new View { Phase = Phase.Waiting, Fishing = true, Bait = 13 }); Pump(1500);
        foreach (int id in new[] { 2290, 2290, 2290, 2334, 2290, 2297, 2334, 2336 }) m.Happen(Happening.Caught, id);
        m.Happen(Happening.LetGo, 2300); m.Happen(Happening.Snapped, 2300); Pump(1800);
        m.Render(new View { Phase = Phase.Biting, Fishing = true, Bait = 12, Hooked = 2341 }); Pump(700); Shot(w, dir + "/w2.png");
        m.Render(new View { Phase = Phase.Reeling, Fishing = true, Bait = 4, Night = true }); m.Happen(Happening.Caught, 2341); Pump(420); Shot(w, dir + "/w3.png");
        Pump(2500);
        ((System.Windows.Controls.RadioButton)w.FindName("Everything")).IsChecked = true;
        m.Render(new View { Phase = Phase.Waiting, Fishing = true, Blocked = "close your inventory", Bait = 4, Night = true, BloodMoon = true }); Pump(2500); Shot(w, dir + "/w4.png");
        var me = System.Diagnostics.Process.GetCurrentProcess(); double c0 = me.TotalProcessorTime.TotalSeconds; Pump(4000); me.Refresh();
        Console.WriteLine("CPU while animating and watching the game: " + ((me.TotalProcessorTime.TotalSeconds - c0) / 4 * 100).ToString("0") + "% of one core, memory " + me.PrivateMemorySize64 / 1048576 + " MB");
        w.Close();
        Ok("choices saved on close", new Stats().Load(save).Item == 2341);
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
        Saved();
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
        if (Environment.GetCommandLineArgs().Length > 1) Live(Environment.GetCommandLineArgs()[1]);
        return fails;
    }
}
