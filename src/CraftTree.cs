// The crafting tree on an item's page, drawn as a tree: the item at the top, a branch to everything it's made of,
// and leaves where something is simply gathered. Branches grow when opened. Drag to look around, Ctrl and the wheel to zoom.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class CraftTree : Grid
{
    const double Wide = 96, Slot = 54, RootSlot = 72, Stem = 12, Pill = 24, Branch = 46, Rung = Stem + Pill + Branch, GapX = 6, Seconds = .26;

    class Knot
    {
        public Node Node; public Knot Parent; public List<Knot> Parts = new List<Knot>(); public string Path; public int Depth; public bool Open, Leaving;
        public double X, Y, Tx, Ty, Fx, Fy, A, Ta, Fa;       // now, target and where it set off from; A is how grown it is
        public FrameworkElement Face, Sign; public Button Fold; public double Size { get { return Depth == 0 ? RootSlot : Slot; } }
        public double High { get { return Size + 36; } } public double SignWide, Under; public bool Low; // Under: where the name ends. Low: hangs a level further down
        public bool Crafted { get { return Node.Recipe != null; } }
    }

    readonly Hub hub; readonly Canvas world = new Canvas(); readonly Border window; readonly Wood wood; readonly Knot root; readonly HashSet<string> open; readonly bool remembered;
    readonly List<Knot> knots = new List<Knot>(); readonly MatrixTransform view = new MatrixTransform(); readonly Stopwatch clock = Stopwatch.StartNew(); readonly TextBlock hint, percent; readonly Button all;
    double zoom = 1, ox, oy, zoomFrom, oxFrom, oyFrom, zoomTo = 1, oxTo, oyTo, started = -9; bool running, ready, dragging, moved; Point grabbed; double grabX, grabY;

    // open: the branches the player has opened, kept while the amount changes.
    public CraftTree(Hub hub, Node tree, HashSet<string> open)
    {
        this.hub = hub; this.open = open; remembered = open.Count > 0;
        root = Grow(tree, null, tree.Need.Item.Id.ToString(), 0);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        DockPanel bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = true }; StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(tools, Dock.Right); bar.Children.Add(tools);
        all = hub.Quiet("Open everything", delegate { bool on = knots.Any(k => k.Crafted && !k.Open) || Folded(root); Everything(on); }); Tool(tools, all, null);
        Tool(tools, hub.Quiet("Fit", () => Fit(true)), "Show the whole tree"); Tool(tools, hub.Quiet("−", () => Zoom(1 / 1.25, null)), "Zoom out");
        percent = hub.Words("100%", 13, "Muted"); percent.Width = 42; percent.TextAlignment = TextAlignment.Center; percent.VerticalAlignment = VerticalAlignment.Center; tools.Children.Add(percent);
        Tool(tools, hub.Quiet("+", () => Zoom(1.25, null)), "Zoom in");
        hint = hub.Words("", 13, "Muted"); hint.VerticalAlignment = VerticalAlignment.Center; bar.Children.Add(hint); Children.Add(bar);

        wood = new Wood(this); world.Children.Add(wood); world.RenderTransform = view;
        window = new Border { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(2), ClipToBounds = true, Child = world, Height = 300, Cursor = Cursors.SizeAll }; window.SetResourceReference(Border.BackgroundProperty, "Inset"); window.SetResourceReference(Border.BorderBrushProperty, "Raised");
        Grid.SetRow(window, 1); Children.Add(window);

        window.PreviewMouseLeftButtonDown += (s, e) => { grabbed = e.GetPosition(window); grabX = oxTo; grabY = oyTo; dragging = true; moved = false; };
        window.PreviewMouseMove += (s, e) =>
        {
            if (!dragging) return; if (e.LeftButton != MouseButtonState.Pressed) { Release(); return; }
            Vector d = e.GetPosition(window) - grabbed; if (!moved && d.Length < 5) return; // a click on an item still counts as one
            if (!moved) { moved = true; Mouse.Capture(window); }
            Look(zoomTo, grabX + d.X, grabY + d.Y, false); e.Handled = true;
        };
        window.PreviewMouseLeftButtonUp += (s, e) => { if (moved) e.Handled = true; Release(); };
        window.LostMouseCapture += delegate { dragging = false; };
        window.PreviewMouseWheel += (s, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control) { Zoom(e.Delta > 0 ? 1.15 : 1 / 1.15, e.GetPosition(window)); e.Handled = true; }
            else if (Keyboard.Modifiers == ModifierKeys.Shift) { Look(zoomTo, oxTo + e.Delta * .6, oyTo, false); e.Handled = true; } // otherwise the page scrolls
        };
        window.PreviewGotKeyboardFocus += (s, e) => { Knot k = knots.FirstOrDefault(x => x.Face != null && x.Face.IsAncestorOf((DependencyObject)e.NewFocus)); if (k != null && !dragging && Mouse.LeftButton != MouseButtonState.Pressed) Reveal(k); };
        SizeChanged += (s, e) =>
        {
            if (!e.WidthChanged || window.ActualWidth < 50) return;
            if (ready) { Look(zoomTo, oxTo + (e.NewSize.Width - e.PreviousSize.Width) / 2, oyTo, false); return; }
            ready = true; if (!remembered) Choose(); Layout(); Settle(); Fit(false);
        };
        // The driver only runs while something moves. A page that is left behind lets go of it.
        Unloaded += delegate { Stop(); };
    }

    void Release() { dragging = false; if (moved) { moved = false; if (Mouse.Captured == window) Mouse.Capture(null); } }

    void Tool(StackPanel to, Button b, string tip) { b.Margin = new Thickness(6, 0, 0, 0); b.Padding = new Thickness(11, 4, 11, 4); if (tip != null) { b.ToolTip = tip; AutomationProperties.SetName(b, tip); } to.Children.Add(b); }

    // ---- growing and folding

    Knot Grow(Node n, Knot parent, string path, int depth)
    {
        Knot k = new Knot { Node = n, Parent = parent, Path = path, Depth = depth, Open = n.Recipe != null && (depth == 0 || open.Contains(path)) };
        if (n.Recipe != null) k.SignWide = Measure(At(n)) + 34; k.Under = k.Size + 7 + ((n.Need.Any != null || n.Need.Swaps == null ? Measure(n.Need.Label) : n.Need.Swaps.Max(s => Measure(s.Label))) > Wide - 4 ? 29 : 14.5);
        if (k.Open) Fill(k); return k;
    }
    void Fill(Knot k) { if (k.Parts.Count == 0) for (int i = 0; i < k.Node.Parts.Count; i++) { Knot p = Grow(k.Node.Parts[i], k, k.Path + "/" + i, k.Depth + 1); p.Low = k.Node.Parts.Count > 7 && i % 2 == 1; k.Parts.Add(p); } }
    string At(Node n) { return (n.Recipe.Station < 0 ? "By hand" : hub.Wiki.Station(n.Recipe.Station)) + (n.Extra == "" ? "" : ", " + n.Extra); }
    static readonly Typeface Face = new Typeface("Trebuchet MS");
    static double Measure(string text) { return new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 12, Brushes.White).Width; }
    static bool Folded(Knot k) { return k.Crafted && (!k.Open || k.Parts.Any(Folded)); }
    static IEnumerable<Knot> Shown(Knot k) { return k.Open ? new[] { k }.Concat(k.Parts.SelectMany(Shown)) : new[] { k }; }

    // Opens as many branches as fit without getting small, nearest to the item first.
    void Choose()
    {
        Queue<Knot> next = new Queue<Knot>(root.Parts);
        while (next.Count > 0)
        {
            Knot k = next.Dequeue(); if (!k.Crafted) continue;
            k.Open = true; Fill(k); Place(); Rect r = Bounds();
            if (r.Width * .8 > window.ActualWidth - 24 || r.Height * .8 > 600) { k.Open = false; continue; }
            foreach (Knot x in k.Parts) next.Enqueue(x);
        }
        foreach (Knot k in Shown(root)) if (k.Open) open.Add(k.Path);
    }

    void Everything(bool on)
    {
        Action<Knot> go = null; go = k => { if (!k.Crafted) return; if (on) Fill(k); k.Open = on || k == root; if (k.Open) open.Add(k.Path); else open.Remove(k.Path); foreach (Knot x in k.Parts) go(x); }; go(root); Layout(); Fit(true);
    }

    void Toggle(Knot k)
    {
        if (moved) return;
        k.Open = !k.Open; if (k.Open) { Fill(k); open.Add(k.Path); } else open.Remove(k.Path);
        double sx = k.Tx * zoomTo + oxTo, sy = k.Ty * zoomTo + oyTo; Layout();
        // what was clicked stays under the cursor, unless its new branches would grow out of view
        double nx = sx - k.Tx * zoomTo, ny = sy - k.Ty * zoomTo; Rect r = Bounds(k);
        if (r.Width * zoomTo < window.ActualWidth - 24) nx = Math.Max(12 - r.Left * zoomTo, Math.Min(window.ActualWidth - 12 - r.Right * zoomTo, nx));
        Look(zoomTo, nx, ny, true); Size(true);
    }

    // ---- layout: every branch as close to the next as their outlines allow

    void Place()
    {
        Dictionary<Knot, double> off = new Dictionary<Knot, double>(); Pack(root, off);
        Action<Knot, double, double> put = null; put = (k, x, y) => { k.Tx = x + (k.Parent == null ? 0 : off[k]); k.Ty = y; if (k.Open) foreach (Knot p in k.Parts) put(p, k.Tx, y + k.High + Rung + (p.Low ? Slot + 36 + Rung : 0)); }; put(root, 0, 0);
    }

    // Returns the outline as left and right edges for each level below.
    List<double[]> Pack(Knot k, Dictionary<Knot, double> off)
    {
        double half = Math.Max(Wide, k.Size) / 2; List<double[]> mine = new List<double[]> { new[] { -half, half } }; if (!k.Open || k.Parts.Count == 0) return mine;
        mine[0] = new[] { -Math.Max(half, k.SignWide / 2), Math.Max(half, k.SignWide / 2) }; List<double[]> row = null; List<double> at = new List<double>();
        foreach (Knot p in k.Parts)
        {
            List<double[]> o = Pack(p, off); double x = 0; if (p.Low) o.Insert(0, new[] { -8.0, 8.0 }); // only its branch passes the first tier
            if (row == null) row = o.Select(e => (double[])e.Clone()).ToList();
            else
            {
                x = Enumerable.Range(0, Math.Min(row.Count, o.Count)).Max(i => row[i][1] - o[i][0]) + GapX;
                for (int i = 0; i < o.Count; i++) if (i < row.Count) row[i][1] = o[i][1] + x; else row.Add(new[] { o[i][0] + x, o[i][1] + x });
            }
            at.Add(x);
        }
        double mid = (at[0] + at[at.Count - 1]) / 2; for (int i = 0; i < at.Count; i++) off[k.Parts[i]] = at[i] - mid;
        mine.AddRange(row.Select(e => new[] { e[0] - mid, e[1] - mid })); return mine;
    }

    Rect Bounds(Knot of = null)
    {
        Rect r = Rect.Empty; foreach (Knot k in Shown(of ?? root)) { double half = Math.Max(Wide, k.Open ? k.SignWide : 0) / 2; r.Union(new Rect(k.Tx - half, k.Ty, half * 2, k.High)); } return r;
    }

    void Layout()
    {
        Place(); List<Knot> now = Shown(root).ToList(); HashSet<Knot> on = new HashSet<Knot>(now);
        foreach (Knot k in now) if (k.Face == null) { Make(k); k.X = k.Parent == null ? k.Tx : k.Parent.X; k.Y = k.Parent == null ? k.Ty : k.Parent.Y + k.Parent.High; k.A = 0; } // new ones grow out of the branch they hang from
        foreach (Knot k in knots) { k.Fx = k.X; k.Fy = k.Y; k.Fa = k.A; k.Leaving = !on.Contains(k); k.Ta = k.Leaving ? 0 : 1; if (k.Leaving) { Knot p = k.Parent; while (!on.Contains(p)) p = p.Parent; k.Tx = p.Tx; k.Ty = p.Ty + p.High; } k.Face.IsHitTestVisible = !k.Leaving; Mark(k); }
        hint.TextTrimming = TextTrimming.CharacterEllipsis; hint.TextWrapping = TextWrapping.NoWrap; all.Content = Folded(root) ? "Open everything" : "Close all"; Start();
    }

    // ---- what a knot looks like

    void Make(Knot k)
    {
        Need need = k.Node.Need; string label = need.Label; Item i = need.Item; double size = k.Size; Canvas c = new Canvas { Width = Wide, Height = k.High, RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1, Wide / 2, 0), new TranslateTransform() } } };
        Grid g = new Grid(); Image pic = Hub.Picture(hub.Pictures.Item(i.Id), size - 16, size - 16); g.Children.Add(pic);
        TextBlock n = null; if (need.Count > 1) { n = hub.Words(need.Count.ToString(), 14, null, true); n.HorizontalAlignment = HorizontalAlignment.Right; n.VerticalAlignment = VerticalAlignment.Bottom; n.Margin = new Thickness(0, 0, 4, 1); n.Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 4, Opacity = 1, Color = Colors.Black }; g.Children.Add(n); }
        Item now = i; Button b = hub.Slot(i, 1, size, () => now); b.Style = (Style)hub.Window.FindResource("TreeSlot"); b.Content = g; b.Margin = new Thickness(0); b.BorderBrush = k.Crafted ? Wood.Light : Wood.Leaf; b.Cursor = Cursors.Hand;
        AutomationProperties.SetName(b, need.Count + " " + (need.Swaps == null ? label : Hub.Swappable(need)) + (k.Crafted ? ", made " + hub.Wiki.At(k.Node.Recipe) : ", gathered")); Canvas.SetLeft(b, (Wide - size) / 2); c.Children.Add(b);
        TextBlock name = hub.Words(label, 12); name.Width = Wide; name.TextAlignment = TextAlignment.Center; name.MaxHeight = 32; name.TextTrimming = TextTrimming.CharacterEllipsis; name.LineHeight = 14.5; name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; name.Foreground = Hub.Rarity(i); name.IsHitTestVisible = false; Canvas.SetTop(name, size + 4); c.Children.Add(name);
        if (need.Swaps != null) hub.Turns(c, need.Swaps.Count, at => { Need s = need.Swaps[at]; now = s.Item; pic.Source = hub.Pictures.Item(now.Id); if (n != null) n.Text = s.Count.ToString(); if (need.Any == null) { name.Text = now.Name; name.Foreground = Hub.Rarity(now); } b.ToolTip = hub.Tip(now); }, pic, need.Any == null ? name : null);
        if (k.Crafted && k.Parent != null)
        {
            k.Fold = new Button { Style = (Style)hub.Window.FindResource("Fold"), Width = 24, Height = 24, Cursor = Cursors.Hand }; k.Fold.Click += delegate { Toggle(k); }; Canvas.SetLeft(k.Fold, (Wide + size) / 2 - 14); Canvas.SetTop(k.Fold, -9); c.Children.Add(k.Fold);
        }
        k.Face = c; world.Children.Add(c); knots.Add(k);
        if (!k.Crafted) return;
        // the station hangs where the branches part
        StackPanel p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; Item st; hub.Wiki.StationItems.TryGetValue(k.Node.Recipe.Station, out st); ImageSource art = st == null ? null : hub.Pictures.Item(st.Id);
        if (art != null) { Image im = Hub.Picture(art, 18, 16); im.Margin = new Thickness(0, 0, 5, 0); p.Children.Add(im); }
        TextBlock t = hub.Words(At(k.Node), 12); t.Foreground = Wood.Pale; t.TextWrapping = TextWrapping.NoWrap; t.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(t);
        Border sign = new Border { Height = Pill, Width = k.SignWide, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(2), Background = Wood.Dark, BorderBrush = Wood.Light, Child = p, IsHitTestVisible = false, RenderTransform = new TranslateTransform() }; k.Sign = sign; world.Children.Add(sign);
    }

    void Mark(Knot k) { if (k.Fold == null) return; k.Fold.Content = k.Open ? "−" : "+"; AutomationProperties.SetName(k.Fold, (k.Open ? "Hide" : "Show") + " what " + k.Node.Need.Label + " is made of"); }

    // ---- motion: one clock moves everything, and can be sent somewhere else at any time

    void Start() { started = clock.Elapsed.TotalSeconds; zoomFrom = zoom; oxFrom = ox; oyFrom = oy; if (running) return; running = true; CompositionTarget.Rendering += Tick; }
    void Stop() { if (!running) return; running = false; CompositionTarget.Rendering -= Tick; }
    void Tick(object s, EventArgs e)
    {
        double f = SystemParameters.ClientAreaAnimation ? Math.Min(1, (clock.Elapsed.TotalSeconds - started) / Seconds) : 1; Step(1 - Math.Pow(1 - f, 4)); if (f >= 1) Stop();
    }
    void Settle() { Step(1); Stop(); }

    void Step(double f)
    {
        for (int i = knots.Count - 1; i >= 0; i--)
        {
            Knot k = knots[i]; k.X = k.Fx + (k.Tx - k.Fx) * f; k.Y = k.Fy + (k.Ty - k.Fy) * f; k.A = k.Fa + (k.Ta - k.Fa) * f;
            if (f >= 1 && k.Leaving) { world.Children.Remove(k.Face); if (k.Sign != null) world.Children.Remove(k.Sign); k.Face = k.Sign = null; k.Fold = null; k.Leaving = false; knots.RemoveAt(i); continue; }
            TransformGroup g = (TransformGroup)k.Face.RenderTransform; ScaleTransform z = (ScaleTransform)g.Children[0]; TranslateTransform m = (TranslateTransform)g.Children[1];
            z.ScaleX = z.ScaleY = .6 + .4 * k.A; m.X = k.X - Wide / 2; m.Y = k.Y; k.Face.Opacity = k.A;
            if (k.Sign == null) continue;
            double show = k.Parts.Count == 0 ? 0 : k.Parts.Max(p => p.Face == null ? 0 : p.A); k.Sign.Opacity = show; k.Sign.Visibility = show > .01 ? Visibility.Visible : Visibility.Hidden; TranslateTransform h = (TranslateTransform)k.Sign.RenderTransform; h.X = k.X - k.SignWide / 2; h.Y = k.Y + k.High + Stem;
        }
        zoom = zoomFrom + (zoomTo - zoomFrom) * f; ox = oxFrom + (oxTo - oxFrom) * f; oy = oyFrom + (oyTo - oyFrom) * f; view.Matrix = new Matrix(zoom, 0, 0, zoom, ox, oy); percent.Text = Math.Round(zoomTo * 100) + "%"; wood.InvalidateVisual();
    }

    // ---- looking around

    void Look(double z, double x, double y, bool glide)
    {
        Rect r = Bounds(); double w = window.ActualWidth, h = window.Height; Func<double, double, double, double, double> hold = (at, lo, hi, room) => // part of the tree always stays in view
            Math.Max(Math.Min(60, room * .2) - hi * z, Math.Min(room - Math.Min(60, room * .2) - lo * z, at));
        hint.Text = r.Width * z > w || r.Height * z > h || z < .7 ? "Drag to move, Ctrl+wheel to zoom." : knots.Any(k => k.Crafted && !k.Open && !k.Leaving) ? "+ opens a branch. Select an item for its page." : "Select an item to see its page.";
        zoomTo = z; oxTo = hold(x, r.Left, r.Right, w); oyTo = hold(y, r.Top, r.Bottom, h);
        if (glide) { foreach (Knot k in knots) { k.Fx = k.X; k.Fy = k.Y; k.Fa = k.A; } Start(); }
        else if (running) { zoomFrom = zoomTo; oxFrom = oxTo; oyFrom = oyTo; } else { zoomFrom = zoom = zoomTo; oxFrom = oxTo; oyFrom = oyTo; Step(1); }
    }

    void Zoom(double by, Point? at)
    {
        double z = Math.Max(.3, Math.Min(1.6, zoomTo * by)); Point p = at ?? new Point(window.ActualWidth / 2, window.Height / 2); by = z / zoomTo; Look(z, p.X - (p.X - oxTo) * by, p.Y - (p.Y - oyTo) * by, true); Size(true);
    }

    void Fit(bool glide)
    {
        Rect r = Bounds(); double w = window.ActualWidth - 28, z = Math.Max(.3, Math.Min(1, Math.Min(w / r.Width, 590 / r.Height))); zoomTo = z; Size(glide);
        Look(z, r.Width * z <= w ? window.ActualWidth / 2 - (r.Left + r.Right) / 2 * z : window.ActualWidth / 2, 20 - r.Top * z, glide);
    }

    // The window is as tall as the tree needs, within reason.
    void Size(bool glide) { Rect r = Bounds(); window.Height = Math.Round(Math.Max(190, Math.Min(620, r.Height * zoomTo + 40))); }

    void Reveal(Knot k)
    {
        double l = k.Tx * zoomTo + oxTo - 60, r = l + 120, t = k.Ty * zoomTo + oyTo - 12, b = t + k.High * zoomTo + 24, x = l < 0 ? -l : r > window.ActualWidth ? window.ActualWidth - r : 0, y = t < 0 ? -t : b > window.Height ? window.Height - b : 0; if (x != 0 || y != 0) Look(zoomTo, oxTo + x, oyTo + y, true);
    }

    // For the tests: how many items are showing, and whether any overlap.
    public int Count { get { return Shown(root).Count(); } }
    public bool Tidy { get { List<Knot> k = Shown(root).ToList(); return !k.Any(a => k.Any(b => a != b && a.Ty == b.Ty && Math.Abs(a.Tx - b.Tx) < Wide)); } }
    public void OpenAll() { Everything(true); Settle(); }

    // ---- the wood

    class Wood : FrameworkElement
    {
        static SolidColorBrush B(int c) { SolidColorBrush b = new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c)); b.Freeze(); return b; }
        public static readonly Brush Dark = B(0x4A2E24), Bark = B(0x8A5A3C), Light = B(0xB57F52), Pale = B(0xFBEBD3), Leaf = B(0x5FAE4B), LeafDark = B(0x3C7A3A), LeafLight = B(0x93D65E);
        readonly CraftTree tree; public Wood(CraftTree t) { tree = t; IsHitTestVisible = false; }

        protected override void OnRender(DrawingContext dc)
        {
            foreach (Knot k in tree.knots)
            {
                if (k.Parts.Count == 0) continue; List<Knot> on = k.Parts.Where(p => p.Face != null && p.A > .02).ToList(); if (on.Count == 0) continue;
                double y = k.Y + k.High, top = k.Y + k.Under, show = on.Max(p => p.A), thick = Thick(k); dc.PushOpacity(show);
                Limb(dc, new Point(k.X, top), new Point(k.X, y + Stem + 4), thick, thick, 0); dc.Pop();
            }
            foreach (Knot k in tree.knots)
            {
                if (k.Parent == null || k.A < .02) continue; Knot p = k.Parent; Point a = new Point(p.X + Math.Max(-p.SignWide / 2 + 14, Math.Min(p.SignWide / 2 - 14, (k.X - p.X) * .18)), p.Y + p.High + Stem + Pill - 5), b = new Point(k.X, k.Y + 1);
                dc.PushOpacity(k.A); Limb(dc, a, b, Thick(p) * .78, Thick(k) * (k.Crafted ? .8 : .55), k.Low ? Math.Max(0, b.Y - p.Y - p.High - Rung) : 0); if (!k.Crafted) Leaves(dc, k, a, b); else if (!k.Open) Bud(dc, b); dc.Pop();
            }
        }

        static double Thick(Knot k) { return Math.Max(5, 15 - k.Depth * 2.6); }

        // A branch that gets thinner on its way, dark at the edge and lit from the left.
        static void Limb(DrawingContext dc, Point a, Point b, double w0, double w1, double straight)
        {
            dc.DrawGeometry(Dark, null, Shape(a, b, w0 + 4, w1 + 4, 0, straight)); dc.DrawGeometry(Bark, null, Shape(a, b, w0, w1, 0, straight)); dc.DrawGeometry(Light, null, Shape(a, b, w0 * .28, w1 * .28, -.24, straight));
        }

        static Geometry Shape(Point a, Point b, double w0, double w1, double side, double straight)
        {
            Point end = b; b.Y -= straight; double last = w1; if (straight > 0) w1 = (w0 + w1) / 2; // the last stretch hangs straight down, between its neighbours
            const int N = 14; Point[] l = new Point[N + 1], r = new Point[N + 1]; double my = (b.Y - a.Y) * .55;
            for (int i = 0; i <= N; i++)
            {
                double t = (double)i / N, u = 1 - t, x = a.X * (u * u * u + 3 * u * u * t) + b.X * (3 * u * t * t + t * t * t), y = u * u * u * a.Y + 3 * u * u * t * (a.Y + my) + 3 * u * t * t * (b.Y - my) + t * t * t * b.Y;
                double dx = 6 * u * t * (b.X - a.X), dy = 3 * u * u * my + 6 * u * t * (b.Y - a.Y - 2 * my) + 3 * t * t * my, d = Math.Sqrt(dx * dx + dy * dy) + .001, w = (w0 + (w1 - w0) * t) / 2, off = side * (side == 0 ? 0 : w * 7);
                double nx = -dy / d, ny = dx / d; if (nx > 0) { nx = -nx; ny = -ny; } x += -nx * off; y += -ny * off; l[i] = new Point(x + nx * w, y + ny * w); r[N - i] = new Point(x - nx * w, y - ny * w);
            }
            if (straight > 0) { double w = last / 2, x = end.X + side * w * 7; l[N] = new Point(l[N].X, b.Y); r[0] = new Point(r[0].X, b.Y); l = l.Concat(new[] { new Point(x - w, end.Y) }).ToArray(); r = new[] { new Point(x + w, end.Y) }.Concat(r).ToArray(); }
            StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(l[0], true, true); c.PolyLineTo(l.Skip(1).Concat(r).ToArray(), false, true); } g.Freeze(); return g;
        }

        static void Leaves(DrawingContext dc, Knot k, Point a, Point b)
        {
            double side = b.X >= a.X ? 1 : -1; One(dc, new Point(b.X + side * 4, b.Y - 13), side * 38, 1); One(dc, new Point(b.X - side * 4, b.Y - 8), -side * 52, .85); if (k.Node.Need.Item.Id % 2 == 0) One(dc, new Point(b.X - side * 3, b.Y - 21), -side * 30, .7);
        }
        static void Bud(DrawingContext dc, Point b) { One(dc, new Point(b.X + 6, b.Y - 12), 40, .7); }

        static readonly Geometry leaf = Geometry.Parse("M0,0 C5,-3 8,-9 0,-18 C-8,-9 -5,-3 0,0 Z"), half = Geometry.Parse("M0,-1 C4,-4 6,-9 0,-16 Z");
        static void One(DrawingContext dc, Point at, double turn, double size)
        {
            dc.PushTransform(new TranslateTransform(at.X, at.Y)); dc.PushTransform(new RotateTransform(turn + (turn > 0 ? 40 : -40))); dc.PushTransform(new ScaleTransform(size, size)); dc.DrawGeometry(Leaf, new Pen(LeafDark, 2), leaf); dc.DrawGeometry(LeafLight, null, half); dc.Pop(); dc.Pop(); dc.Pop();
        }
    }
}
