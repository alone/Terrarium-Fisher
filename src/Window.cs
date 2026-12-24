// Terrarium Fisher's window: Window.xaml holds the layout, Pond draws the live scene at the top.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// A small pixel-art pond, drawn at a third of its size and enlarged. It mirrors the real bobber.
public class Pond : Image
{
    const int Scale = 3;
    class Particle { public double X, Y, Vx, Vy, Life; public int Color; }
    class Swimmer { public Sprite Sprite; public double X, Y, Vx, Vy, Life, Gravity; }

    readonly Random rng = new Random(7);
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly List<Particle> particles = new List<Particle>();
    readonly List<Swimmer> swimmers = new List<Swimmer>();
    readonly bool still = !SystemParameters.ClientAreaAnimation; // "animation effects" off in Windows
    WriteableBitmap bitmap; int[] px; int w, h, surface;
    double t, night, blood, bobX, bobY, lastFrame;
    Phase phase = Phase.Offline; Sprite hooked; bool enemy, placed, nightTarget, bloodTarget;

    static readonly string[] Fish = { "..xxxx..x", ".xxxxxxxx", "xxxxxxxx.", ".xxxxxxxx", "..xxxx..x" };
    static readonly string[] Float = { "..k..", ".rrr.", "rrrrr", "rrrrr", "wwwww", ".www." };

    public Pond()
    {
        Stretch = Stretch.Fill;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        CompositionTarget.Rendering += delegate
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now - lastFrame < (still ? 0.5 : 0.031) || !IsVisible) return;
            Window win = Window.GetWindow(this);
            if (win != null && win.WindowState == WindowState.Minimized) return;
            Frame(Math.Min(0.1, now - lastFrame)); lastFrame = now;
        };
    }

    // An Image without a picture asks for no space; this one fills whatever it is given.
    protected override Size MeasureOverride(Size room) { return new Size(double.IsInfinity(room.Width) ? 0 : room.Width, double.IsInfinity(room.Height) ? 0 : room.Height); }
    protected override Size ArrangeOverride(Size room) { return room; }

    public void Show(View v, Sprite onHook)
    {
        Phase was = phase; phase = v.Phase; nightTarget = v.Night; bloodTarget = v.BloodMoon;
        if (phase == Phase.Biting) { hooked = onHook; enemy = v.Hooked < 0; }
        if (was == phase) return;
        if (phase == Phase.Biting || phase == Phase.Waiting && was != Phase.Biting) Splash(phase == Phase.Biting ? 10 : 6);
        if (was == Phase.Biting && phase == Phase.Waiting && hooked != null) // it got away
            swimmers.Add(new Swimmer { Sprite = hooked, X = bobX, Y = bobY + 14, Vx = -26, Vy = 8, Life = 1.6 });
    }

    public void Leap(Sprite s)
    {
        if (s != null) swimmers.Add(new Swimmer { Sprite = s, X = bobX, Y = surface, Vx = 34, Vy = -92, Gravity = 120, Life = 1.5 });
        for (int i = 0; i < 16; i++) Add(0xFFFFD84A, 30, 75);
        Splash(12);
    }

    void Splash(int n) { for (int i = 0; i < n; i++) Add(0xFFD5F1FF, 18, 42); }
    void Add(uint color, double spread, double up)
    {
        if (still) return;
        particles.Add(new Particle { X = bobX, Y = surface, Vx = (rng.NextDouble() - .5) * 2 * spread, Vy = -(.4 + .6 * rng.NextDouble()) * up, Life = 1, Color = unchecked((int)color) });
    }

    static int Mix(int a, int b, double f)
    {
        f = f < 0 ? 0 : f > 1 ? 1 : f; int r = 255 << 24;
        for (int s = 0; s <= 16; s += 8) { int x = a >> s & 255, y = b >> s & 255; r |= (int)(x + (y - x) * f) << s; }
        return r;
    }
    int Light(int day, int dark, int red) { return Mix(Mix(day, dark, night), red, blood * night); }
    void Set(int x, int y, int c) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c; }
    int Wave(double x) { return surface + (int)Math.Round(Math.Sin(x * .09 + t * 1.3) * .9 + Math.Sin(x * .031 - t * .8) * 1.2); }

    public void Frame(double dt)
    {
        int nw = Math.Max(1, (int)Math.Ceiling(ActualWidth / Scale)), nh = Math.Max(1, (int)Math.Ceiling(ActualHeight / Scale));
        if (ActualWidth < 30) return;
        if (nw != w || nh != h || bitmap == null)
        {
            w = nw; h = nh; px = new int[w * h]; surface = h * 58 / 100;
            bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null); Source = bitmap;
        }
        if (!still) t += dt;
        double ease = still ? 1 : Math.Min(1, dt * 1.5);
        night += ((nightTarget ? 1 : 0) - night) * ease; blood += ((bloodTarget ? 1 : 0) - blood) * ease;

        Scenery(); Move(dt); Line();
        for (int i = swimmers.Count - 1; i >= 0; i--)
        {
            Swimmer s = swimmers[i];
            s.Vy += s.Gravity * dt; s.X += s.Vx * dt; s.Y += s.Vy * dt; s.Life -= dt;
            if (s.Life <= 0) swimmers.RemoveAt(i); else Draw(s.Sprite, s.X, s.Y, Math.Min(1, s.Life * 2));
        }
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            Particle p = particles[i];
            p.Vy += 130 * dt; p.X += p.Vx * dt; p.Y += p.Vy * dt; p.Life -= dt * 1.1;
            if (p.Life <= 0 || p.Vy > 0 && p.Y > surface + 2) particles.RemoveAt(i); else Set((int)p.X, (int)p.Y, p.Color);
        }
        bitmap.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);
    }

    void Scenery()
    {
        int skyTop = Light(0x1F4E9E, 0x0F1536, 0x230A1C), skyLow = Light(0x78BDEB, 0x3D4B8C, 0x9C3543);
        int far = Light(0x2F7F86, 0x1D2A5C, 0x401A35), near = Light(0x2C7A4B, 0x16254A, 0x2C1029);
        int top = Light(0x2F93CC, 0x2B4B94, 0x6E2C52), shine = Light(0xBFE9FA, 0x7F9BDC, 0xE08A8F);
        const int bed = 0x26315F;
        for (int x = 0; x < w; x++)
        {
            int f = surface - 7 - (int)(6 * Math.Sin(x * .021 + 1) + 4 * Math.Sin(x * .055));
            int n = surface - 1 - (int)(4 * Math.Sin(x * .034 + 4) + 3 * Math.Sin(x * .083 + 2));
            int wave = Wave(x);
            for (int y = 0; y < h; y++)
            {
                int c;
                if (y < wave)
                {
                    double d = (double)y / surface; d = Math.Floor(d * d * 9) / 9; // flat bands, as in pixel art
                    c = y >= n ? near : y >= f ? far : Mix(skyTop, skyLow, d);
                }
                else if (y == wave) c = shine;
                else c = Mix(top, bed, Math.Min(1, Math.Floor((double)Math.Max(0, y - surface) / (h - surface) * 9) / 8));
                px[y * w + x] = c | 255 << 24;
            }
        }
        // stars at night
        if (night > .3)
            for (int i = 0; i < 40; i++)
                Set((i * 97 + 13) % w, (i * 53 + 5) % Math.Max(1, surface - 18), Mix(skyTop, 0xFFFFFF, (night - .3) * (.5 + .4 * Math.Sin(t * 1.5 + i))));
        // passing fish
        for (int i = 0; i < 4; i++)
        {
            double speed = 3 + i * 1.7, x = w + 20 - (t * speed + i * 83 + 40) % (w + 40);
            int y = surface + 10 + i * (h - surface - 16) / 5 + (int)(1.5 * Math.Sin(t + i * 2));
            Stamp(Fish, (int)x, y, 0x1D2C62, .55);
        }
    }

    void Stamp(string[] shape, int x0, int y0, int color, double alpha)
    {
        for (int y = 0; y < shape.Length; y++)
            for (int x = 0; x < shape[y].Length; x++)
                if (shape[y][x] == 'x' && x0 + x >= 0 && x0 + x < w && y0 + y >= 0 && y0 + y < h)
                    Set(x0 + x, y0 + y, Mix(px[(y0 + y) * w + x0 + x], color, alpha));
    }

    double RodX { get { return w + 2; } }
    double RodY { get { return surface * .5; } }
    bool Out { get { return phase == Phase.Waiting || phase == Phase.Biting; } }

    void Move(double dt)
    {
        double tx = Out ? w * .74 : RodX, ty = RodY;
        if (Out)
        {
            ty = Wave(bobX) - 2;
            if (phase == Phase.Biting) ty += 5 + 1.6 * Math.Sin(t * 22);
        }
        if (!placed || still) { bobX = tx; bobY = ty; placed = true; return; }
        bobX += (tx - bobX) * Math.Min(1, dt * 5); bobY += (ty - bobY) * Math.Min(1, dt * (Out ? 11 : 6));
    }

    void Line()
    {
        if (!Out && bobX > w - 4) return;
        double sag = phase == Phase.Waiting ? 9 : 1;
        int n = w;
        for (int i = 0; i <= n; i++)
        {
            double f = (double)i / n, x = bobX + (RodX - bobX) * f, y = bobY - 3 + (RodY - bobY + 3) * f + sag * 4 * f * (1 - f);
            Set((int)x, (int)y, Light(0xF2F4FF, 0xC5CEF5, 0xF0C9CF) | 255 << 24);
        }
        if (phase == Phase.Biting)
        {
            if (hooked != null) Draw(hooked, bobX, bobY + 14 + Math.Sin(t * 9), 1);
            else if (enemy) Stamp(Fish, (int)bobX - 4, (int)bobY + 9, 0xE5484D, 1);
        }
        for (int y = 0; y < Float.Length; y++)
            for (int x = 0; x < 5; x++)
            {
                char c = Float[y][x];
                if (c != '.') Set((int)bobX - 2 + x, (int)bobY - 3 + y, c == 'r' ? unchecked((int)0xFFE5484D) : c == 'w' ? -1 : unchecked((int)0xFF1B2347));
            }
    }

    // Terraria draws each art pixel as 2x2, so every second pixel gives the original art.
    void Draw(Sprite s, double cx, double cy, double alpha)
    {
        int sw = s.W / 2, sh = s.H / 2, x0 = (int)cx - sw / 2, y0 = (int)cy - sh / 2;
        for (int y = 0; y < sh; y++)
            for (int x = 0; x < sw; x++)
            {
                int c = s.Pixels[y * 2 * s.W + x * 2], X = x0 + x, Y = y0 + y;
                if ((c >> 24 & 255) > 127 && X >= 0 && Y >= 0 && X < w && Y < h) Set(X, Y, Mix(px[Y * w + X], c, alpha));
            }
    }
}

public class ItemView
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Note { get; set; }
    public ImageSource Image { get; set; }
    public Sprite Sprite;
    public override string ToString() { return Name; } // read out by screen readers
}

public class MainWindow
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    class Row { public FrameworkElement Root; public TextBlock Count, Total; public ScaleTransform Bar; }

    public readonly Window Window;
    public readonly Pond Pond = new Pond();
    readonly Engine engine;
    readonly string savePath;
    readonly Stats stats = new Stats();
    readonly Dictionary<int, ItemView> items = new Dictionary<int, ItemView>();
    readonly Dictionary<int, Row> rows = new Dictionary<int, Row>();
    readonly Dictionary<string, TextBlock> numbers = new Dictionary<string, TextBlock>();
    List<ItemView> all = new List<ItemView>();
    View view = new View { Phase = Phase.Connecting };
    bool loading = true, saveFailed, keyTaken; DateTime lastTick;

    T Get<T>(string name) where T : class { return (T)Window.FindName(name); }
    RadioButton everything, one; CheckBox enemies, stopAfter; TextBox search, activity; ListBox list;

    public MainWindow(Engine engine, string savePath)
    {
        this.engine = engine; this.savePath = savePath;
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml")) Window = (Window)XamlReader.Load(s);
        Get<Border>("PondHost").Child = Pond;
        everything = Get<RadioButton>("Everything"); one = Get<RadioButton>("One");
        enemies = Get<CheckBox>("Enemies"); stopAfter = Get<CheckBox>("StopAfter");
        search = Get<TextBox>("Search"); activity = Get<TextBox>("Activity"); list = Get<ListBox>("List");
        foreach (string n in new[] { "Bait left", "Caught", "Per hour", "Let go", "Lost" }) AddNumber(n);

        try { engine.Settings = stats.Load(savePath); }
        catch (Exception e) { AddActivity("Couldn't read your saved totals: " + e.Message); }
        everything.IsChecked = engine.Settings.Everything; one.IsChecked = !engine.Settings.Everything;
        enemies.IsChecked = engine.Settings.Enemies; stopAfter.IsChecked = engine.Settings.StopAfter;
        loading = false;
        Swap(everything.IsChecked == true, Get<FrameworkElement>("EverythingPane"), Get<FrameworkElement>("OnePane"));

        RoutedEventHandler changed = delegate { Apply(); };
        foreach (RadioButton r in new[] { everything, one })
            r.Checked += delegate { Swap(everything.IsChecked == true, Get<FrameworkElement>("EverythingPane"), Get<FrameworkElement>("OnePane")); Apply(); };
        foreach (CheckBox c in new[] { enemies, stopAfter }) { c.Checked += changed; c.Unchecked += changed; }
        list.SelectionChanged += delegate { if (list.SelectedItem != null) Apply(); };
        search.TextChanged += delegate { Filter(); };
        search.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Down && list.Items.Count > 0)
            {
                if (list.SelectedIndex < 0) list.SelectedIndex = 0;
                list.ScrollIntoView(list.SelectedItem); list.UpdateLayout();
                ListBoxItem c = list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) as ListBoxItem;
                if (c != null) c.Focus();
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.Escape) search.Clear();
        };
        RadioButton catches = Get<RadioButton>("CatchesTab");
        foreach (RadioButton r in new[] { catches, Get<RadioButton>("ActivityTab") })
            r.Checked += delegate { Swap(catches.IsChecked == true, Get<FrameworkElement>("CatchesPane"), activity); };

        Get<Button>("Main").Click += delegate { if (view.Fishing) engine.Toggle(); else engine.ShowGame(); };
        Get<Button>("Minimise").Click += delegate { Window.WindowState = WindowState.Minimized; };
        Get<Button>("CloseButton").Click += delegate { Window.Close(); };
        // A maximised borderless window hangs over the screen edges by its resize border.
        Window.StateChanged += delegate { Get<Grid>("Root").Margin = new Thickness(Window.WindowState == WindowState.Maximized ? 7 : 0); };
        Window.SourceInitialized += delegate { HookKey(); };
        Window.Closing += delegate { Save(); };

        engine.Log += t => Ui(() => AddActivity(t));
        engine.Changed += v => Ui(() => Render(v));
        engine.Items += l => Ui(() => SetItems(l));
        engine.Happened += (what, id) => Ui(() => Happen(what, id));

        DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        lastTick = DateTime.UtcNow;
        timer.Tick += delegate
        {
            DateTime now = DateTime.UtcNow;
            if (view.Fishing && view.Blocked == null) { stats.Seconds += Math.Min(5, (now - lastTick).TotalSeconds); ShowNumbers(); }
            lastTick = now;
        };
        timer.Start();
        ShowNumbers(); Render(view);
    }

    void Ui(Action a) { Window.Dispatcher.BeginInvoke(a); }

    void HookKey()
    {
        HwndSource source = (HwndSource)PresentationSource.FromVisual(Window);
        source.AddHook((IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
        {
            if (msg == 0x0312) { engine.Toggle(); handled = true; }
            return IntPtr.Zero;
        });
        keyTaken = !RegisterHotKey(source.Handle, 1, 0x4000, 0x75);
        if (keyTaken) Render(view);
        IntPtr h = source.Handle;
        Window.Closed += delegate { UnregisterHotKey(h, 1); };
    }

    // ---- status

    public void Render(View v)
    {
        view = v;
        ItemView hooked; items.TryGetValue(v.Hooked, out hooked);
        string head, detail, name = v.Hooked < 0 ? "An enemy" : hooked != null ? hooked.Name : "Something";
        string target = engine.Settings.Everything ? "everything" : items.ContainsKey(engine.Settings.Item) ? items[engine.Settings.Item].Name : "one item";
        if (keyTaken) { head = "F6 is already in use"; detail = "If Terrarium Fisher is already open, use that window. Otherwise close the program using F6 and open this again."; }
        else if (v.Phase == Phase.Offline) { head = v.Note == null ? "Terraria isn't running" : "Can't connect"; detail = v.Note ?? "Start the game and this connects by itself."; }
        else if (v.Phase == Phase.Connecting) { head = "Connecting to Terraria"; detail = v.Note ?? "This takes about ten seconds."; }
        else if (v.Fishing && v.Blocked != null) { head = "On hold"; detail = char.ToUpper(v.Blocked[0]) + v.Blocked.Substring(1) + "."; }
        else if (v.Phase == Phase.Biting) { head = name + " is biting"; detail = !v.Fishing ? "Reel it in!" : engine.Settings.Reel(v.Hooked) ? "Reeling it in." : "Letting it go."; }
        else if (v.Phase == Phase.Waiting && v.Fishing) { head = "Waiting for a bite"; detail = "Fishing for " + target + ". Press F6 to stop."; }
        else if (v.Fishing) { head = v.Phase == Phase.Reeling ? "Reeling in" : "Casting"; detail = "Fishing for " + target + ". Press F6 to stop."; }
        else { head = v.Note != null ? "Not fishing" : "Ready to fish"; detail = v.Note ?? "In the game, hold your pole, aim, then press F6."; }

        TextBlock h = Get<TextBlock>("Headline");
        if (h.Text != head)
        {
            h.Text = head;
            FrameworkElement words = Get<FrameworkElement>("Words");
            words.BeginAnimation(UIElement.OpacityProperty, Tween(.25, 1, .2));
            words.RenderTransform.BeginAnimation(TranslateTransform.XProperty, Tween(-8, 0, .22));
        }
        Get<TextBlock>("Detail").Text = detail;
        Button main = Get<Button>("Main");
        main.Content = v.Fishing ? "Stop fishing" : "Switch to Terraria";
        main.Visibility = v.Phase == Phase.Offline || v.Phase == Phase.Connecting ? Visibility.Hidden : Visibility.Visible;
        Pond.Show(v, hooked == null ? null : hooked.Sprite);
        ShowNumbers();
    }

    // ---- choosing

    public void SetItems(List<FishItem> found)
    {
        items.Clear();
        all = found.Select(f => new ItemView { Id = f.Id, Name = f.Name, Note = f.Quest ? "Angler quest" : "", Sprite = f.Sprite, Image = Picture(f.Sprite) }).ToList();
        foreach (ItemView i in all) items[i.Id] = i;
        Get<TextBlock>("SearchHint").Text = "Search " + all.Count + " items";
        Filter();
        foreach (int id in rows.Keys.ToList()) Get<StackPanel>("Catches").Children.Remove(rows[id].Root);
        rows.Clear(); ShowCatches();
    }

    static ImageSource Picture(Sprite s)
    {
        if (s == null) return null;
        BitmapSource b = BitmapSource.Create(s.W, s.H, 96, 96, PixelFormats.Pbgra32, null, s.Pixels, s.W * 4);
        b.Freeze(); return b;
    }

    void Filter()
    {
        string q = search.Text.Trim();
        Get<TextBlock>("SearchHint").Visibility = search.Text == "" ? Visibility.Visible : Visibility.Hidden;
        List<ItemView> shown = all.Where(i => i.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
        list.ItemsSource = shown;
        list.SelectedItem = shown.FirstOrDefault(i => i.Id == engine.Settings.Item);
        if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem);
        TextBlock empty = Get<TextBlock>("ListEmpty");
        empty.Text = all.Count == 0 ? "Items appear here once Terraria is connected." : "No fishable item matches \"" + q + "\".";
        empty.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void Apply()
    {
        if (loading) return;
        ItemView pick = list.SelectedItem as ItemView;
        engine.Settings = new Settings
        {
            Everything = everything.IsChecked == true, Enemies = enemies.IsChecked == true, StopAfter = stopAfter.IsChecked == true,
            Item = pick == null ? engine.Settings.Item : pick.Id // searching can hide the chosen item without unchoosing it
        };
        Save(); Render(view);
    }

    void Save()
    {
        try { stats.Save(savePath, engine.Settings); }
        catch (Exception e) { if (!saveFailed) AddActivity("Couldn't save your totals: " + e.Message); saveFailed = true; }
    }

    // ---- statistics

    void AddNumber(string label)
    {
        TextBlock n = new TextBlock { FontSize = 26, FontWeight = FontWeights.Bold, RenderTransform = new ScaleTransform(), RenderTransformOrigin = new Point(0, .7) };
        StackPanel p = new StackPanel();
        p.Children.Add(n);
        p.Children.Add(new TextBlock { Text = label, FontSize = 13, Foreground = Brush("Muted") });
        Get<Panel>("Numbers").Children.Add(p);
        numbers[label] = n;
    }

    Brush Brush(string key) { return (Brush)Window.FindResource(key); }

    void Number(string label, string value, bool pop)
    {
        TextBlock n = numbers[label];
        if (n.Text == value) return;
        n.Text = value; AutomationProperties.SetName(n, value + " " + label);
        if (!pop) return;
        n.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(1.35, 1, .35));
        n.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, Tween(1.35, 1, .35));
    }

    void ShowNumbers()
    {
        Number("Bait left", view.Bait < 0 ? "–" : view.Bait.ToString(), false);
        numbers["Bait left"].Foreground = view.Bait >= 0 && view.Bait <= 5 ? Brush("Gold") : Brush("Text");
        Number("Caught", stats.Caught.ToString(), stats.Caught > 0);
        Number("Per hour", stats.PerHour == null ? "–" : stats.PerHour.ToString(), false);
        Number("Let go", stats.LetGo.ToString(), stats.LetGo > 0);
        Number("Lost", stats.Lost.ToString(), stats.Lost > 0);
        TimeSpan s = TimeSpan.FromSeconds(stats.Seconds);
        Get<TextBlock>("Time").Text = stats.Seconds < 1 ? "" : ((int)s.TotalHours > 0 ? (int)s.TotalHours + " h " : "") + s.Minutes + " min " + s.Seconds + " s fishing";
    }

    public void Happen(Happening what, int id)
    {
        stats.Add(what, id);
        ShowNumbers();
        if (what != Happening.Caught) return;
        ItemView i; items.TryGetValue(id, out i);
        Pond.Leap(i == null ? null : i.Sprite);
        ShowCatches(); Save();
    }

    void ShowCatches()
    {
        StackPanel panel = Get<StackPanel>("Catches");
        Get<TextBlock>("CatchesEmpty").Visibility = stats.Session.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        int most = stats.Session.Count == 0 ? 1 : stats.Session.Values.Max(), at = 0;
        foreach (KeyValuePair<int, int> c in stats.Session.OrderByDescending(p => p.Value).ThenBy(p => NameOf(p.Key)))
        {
            Row r;
            if (!rows.TryGetValue(c.Key, out r))
            {
                rows[c.Key] = r = NewRow(c.Key); panel.Children.Insert(at, r.Root);
                r.Root.BeginAnimation(FrameworkElement.HeightProperty, Tween(0, 46, .25));
                r.Root.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, .35));
            }
            else if (panel.Children.IndexOf(r.Root) != at) { panel.Children.Remove(r.Root); panel.Children.Insert(at, r.Root); }
            r.Count.Text = c.Value.ToString();
            r.Total.Text = Stats.Of(stats.AllTime, c.Key) + " all time";
            r.Bar.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(r.Bar.ScaleX, (double)c.Value / most, .4));
            at++;
        }
    }

    string NameOf(int id) { ItemView i; return items.TryGetValue(id, out i) ? i.Name : "Item " + id; }

    Row NewRow(int id)
    {
        ItemView i; items.TryGetValue(id, out i);
        Row r = new Row { Bar = new ScaleTransform(0, 1) };
        Image pic = new Image { Width = 40, Height = 34, Margin = new Thickness(0, 0, 12, 0), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Source = i == null ? null : i.Image };
        r.Count = new TextBlock { FontSize = 18, FontWeight = FontWeights.Bold, MinWidth = 34, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0) };
        r.Total = new TextBlock { FontSize = 12, Foreground = Brush("Muted"), VerticalAlignment = VerticalAlignment.Bottom };
        DockPanel words = new DockPanel();
        DockPanel.SetDock(r.Total, Dock.Right); words.Children.Add(r.Total);
        words.Children.Add(new TextBlock { Text = NameOf(id), TextTrimming = TextTrimming.CharacterEllipsis });
        Border bar = new Border { Height = 6, CornerRadius = new CornerRadius(1), Background = Brush("Gold"), RenderTransform = r.Bar, Margin = new Thickness(0, 5, 0, 0) };
        StackPanel middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        middle.Children.Add(words); middle.Children.Add(bar);
        DockPanel d = new DockPanel { Height = 46, ClipToBounds = true };
        DockPanel.SetDock(pic, Dock.Left); DockPanel.SetDock(r.Count, Dock.Right);
        d.Children.Add(pic); d.Children.Add(r.Count); d.Children.Add(middle);
        r.Root = d;
        return r;
    }

    void AddActivity(string t)
    {
        if (activity.LineCount > 2000) activity.Clear();
        activity.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + t + Environment.NewLine);
        activity.ScrollToEnd();
    }

    // ---- motion

    static DoubleAnimation Tween(double from, double to, double seconds)
    {
        if (!SystemParameters.ClientAreaAnimation) seconds = 0; // follows Windows' "animation effects" setting
        return new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
    }

    static void Swap(bool first, FrameworkElement a, FrameworkElement b)
    {
        FrameworkElement show = first ? a : b, hide = first ? b : a;
        if (show.Visibility == Visibility.Visible && hide.Visibility != Visibility.Visible) return;
        hide.Visibility = Visibility.Collapsed; show.Visibility = Visibility.Visible;
        show.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, .18));
    }
}

public static class Program
{
    [STAThread]
    public static void Main()
    {
        string save = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AutoFisher.save");
        Engine engine = new Engine();
        MainWindow main = new MainWindow(engine, save);
        main.Window.Loaded += delegate { engine.Start(); };
        new Application().Run(main.Window);
    }
}
