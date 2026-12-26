// A world cut open from the side, the way the game's own map shows it. Point at a place to see its name, click to read about it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class WorldMap : FrameworkElement
{
    const int W = 290, H = 116;
    static readonly string[] Spots = { "", "sky", "forest", "underground", "caverns", "snow", "icecave", "desert", "udesert", "ocean", "evil", "jungle", "ujungle", "hive", "mushroom", "granite", "marble", "spider", "meteor", "aether", "dungeon", "underworld", "hallow", "temple", "crimson" };
    static byte[] place; static int[] colour;
    static readonly KeyValuePair<string, int>[] Layers = { new KeyValuePair<string, int>("Sky", 9), new KeyValuePair<string, int>("Surface", 27), new KeyValuePair<string, int>("Underground", 41), new KeyValuePair<string, int>("Caverns", 73), new KeyValuePair<string, int>("Underworld", 107) };
    static readonly int[] edges = { 19, 34, 49, 97 };

    readonly Atlas atlas; Biome current; int over = -1; readonly Dictionary<int, BitmapSource> pictures = new Dictionary<int, BitmapSource>(); double lit;
    public Action<Biome> Go = delegate { };

    public WorldMap(Atlas atlas) { this.atlas = atlas; Cursor = Cursors.Arrow; Focusable = false; System.Windows.Automation.AutomationProperties.SetName(this, "Map of a world. The list on the left has the same places."); Draw(); }
    public Biome Current { get { return current; } set { current = value; over = -1; InvalidateVisual(); } }
    public static bool Has(string spot) { Draw(); int n = Array.IndexOf(Spots, spot); return n > 0 && place.Contains((byte)n); }

    // ---- the world

    static void Draw()
    {
        if (place != null) return; byte[] p = new byte[W * H]; int[] c = new int[W * H]; Random r = new Random(11); double[] bump = Enumerable.Range(0, 24).Select(i => r.NextDouble() * 6.28).ToArray();
        Func<int, double> ground = x => { double sea = Math.Max(0, Math.Max(20 - x, x - (W - 21))) * .75; return 27 + 2.2 * Math.Sin(x * .07 + bump[0]) + 1.2 * Math.Sin(x * .19 + bump[1]) + .6 * Math.Sin(x * .5 + bump[2]) + sea; };
        Func<double, double, int> hash = (x, y) => { int h = (int)x * 374761393 + (int)y * 668265263; h = (h ^ h >> 13) * 1274126177; return (h ^ h >> 16) & 255; };
        Func<double, double, double> cloud = (x, y) => { double f = 0, a = .5; for (int o = 0; o < 3; o++) { double u = x / (12 >> o), v = y / (8 >> o); int i = (int)u, j = (int)v; double s = u - i, t = v - j; s = s * s * (3 - 2 * s); t = t * t * (3 - 2 * t); f += a * ((hash(i + o * 90, j) * (1 - s) + hash(i + 1 + o * 90, j) * s) * (1 - t) + (hash(i + o * 90, j + 1) * (1 - s) + hash(i + 1 + o * 90, j + 1) * s) * t) / 255; a /= 2; } return f; };
        Action<int, int, string, int> put = (x, y, spot, col) => { if (x < 0 || y < 0 || x >= W || y >= H) return; int n = hash(x, y) % 3; double f = .92 + n * .06; p[y * W + x] = (byte)Array.IndexOf(Spots, spot); c[y * W + x] = Mul(col, f); };
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double g = ground(x), q = cloud(x, y); if (y < g) { double s = y / 34.0; c[y * W + x] = Mix(0x0E1A4A, 0x79AEEA, Math.Min(1, s)); p[y * W + x] = (byte)(y < 17 ? 1 : 2); if (y >= 17 && (x < 20 || x > W - 21)) p[y * W + x] = 9; continue; }
            bool cave = q > .56 && y > g + 5; double wave = 1.6 * Math.Sin(x * .3) + 1.1 * Math.Sin(x * .11 + 2);
            if (y > 97 + wave * .6) { bool roof = y < 100 + wave + 2 * Math.Sin(x * .5), lava = y > 109; bool isle = y > 106 + 3 * Math.Sin(x * .17) && !lava || y > 104 && y < 109 && x % 29 > 22; put(x, y, "underworld", lava ? 0xF0641E : roof || isle ? 0x4A3A44 : 0x2A1014); continue; }
            // the big biomes are slanted columns
            double lean = (y - 27) * .22; string spot; int col;
            if (y > 34 + wave && y < 49 + wave || y <= 34 + wave) { spot = y > 34 + wave ? "underground" : "forest"; col = y < g + 1.2 ? 0x3FA03A : y < 34 + wave ? 0x8A5F42 : 0x7A543C; } else { spot = "caverns"; col = q > .42 ? 0x6E6A72 : 0x7C6552; }
            double edge = 2.2 * Math.Sin(y * .35) + 1.4 * Math.Sin(y * .9);
            if (x > 52 - lean * .4 + edge && x < 88 + lean * .5 + edge && y < 86) { bool deep = y > 36 + wave; spot = deep ? "icecave" : "snow"; col = deep ? (q > .4 ? 0x7FA8E0 : 0xA8C8F0) : 0xE8F0FA; }
            if (x > 208 - lean * .5 + edge && x < 252 + lean * .3 + edge) { bool deep = y > 36 + wave; spot = deep ? "ujungle" : "jungle"; col = y < g + 1.5 ? 0x7CC022 : q > .5 ? 0x6A9A20 : 0x5E4650; }
            if (x > 98 + edge * .5 && x < 114 + edge * .5 && y < 60) { spot = "evil"; col = y < g + 1.5 ? 0x9A6ACB : 0x6C5A8C; if ((x == 103 || x == 104 || x == 109 || x == 110) && y < 56) { col = 0x241A34; cave = false; } if (y > 53 && y < 57 && x > 101 && x < 112) { col = 0x241A34; cave = false; } if (y == 55 && (x == 105 || x == 108)) col = 0xE070FF; }
            if (x > 119 + edge * .5 && x < 137 + edge * .5 && y < 62)
            {
                spot = "crimson"; col = y < g + 1.5 ? 0xD84848 : q > .5 ? 0x96383C : 0x7E3034; cave = false; double hx = x - 128, hy = y - 45, d = Math.Sqrt(hx * hx + hy * hy * 1.4); // one shaft down to a hollow, and tendrils that end in hearts
                bool shaft = Math.Abs(hx - 1.6 * Math.Sin(y * .5)) < 2 && y < 42, tendril = Math.Abs(Math.Abs(hx) - (hy + 3) * .9) < 1 && hy > 0 && hy < 11 || Math.Abs(hx) < 1.2 && hy > 0 && hy < 13; if (shaft || d < 5.4 || tendril) col = 0x2C0C12; if (Math.Abs(hx) > 5 && Math.Abs(hx) < 8 && y == 52 || Math.Abs(hx) < 2 && y == 56) col = 0xFF6A5C;
            }
            if (Math.Abs(x - 190 + (y - 27) * .5 - edge * .5) < 6 && y < 78) { spot = "hallow"; col = y < g + 1.5 ? 0x5FD8E8 : q > .45 ? 0xB8A0D0 : 0x9C86BC; }
            if (y < g + 5 && x > 152 + edge && x < 180 + edge) { spot = "desert"; col = 0xDCC878; }
            double ux = (x - 166) / 15.0, uy = (y - 55) / 24.0; if (ux * ux + uy * uy < 1 + .1 * Math.Sin(y * .8) || Math.Abs(x - 166) < 4 && y > g && y < 40) { spot = "udesert"; col = q > .5 ? 0xB08A4A : 0xC8A05A; if (Math.Abs(x - 166) < 2 && y < 36) { col = 0x4A3820; } }
            if (cave && spot != "desert" && y < 97) col = Mul(col, .34);
            if (x < 20 || x > W - 21) if (y < g + 5) { spot = "ocean"; col = 0xDCC878; }
            put(x, y, spot, col);
        }
        // the sea, clouds, and small places
        for (int x = 0; x < W; x++) if (x < 20 || x > W - 21) for (int y = 28; y < ground(x); y++) put(x, y, "ocean", 0x2458C8);
        Action<string, int, int, double, double, int, int> blob = (spot, x0, y0, rx, ry, a, b) => { for (int y = (int)(y0 - ry - 2); y <= y0 + ry + 2; y++) for (int x = (int)(x0 - rx - 2); x <= x0 + rx + 2; x++) { double u = (x - x0) / rx, v = (y - y0) / ry, d = u * u + v * v; if (d < 1 + .22 * Math.Sin(x * 1.1 + y * .7)) put(x, y, spot, d > .55 || cloud(x * 2, y * 2) > .55 ? a : b); } };
        blob("mushroom", 132, 69, 9, 4, 0x5470E8, 0x18205A); blob("mushroom", 72, 90, 8, 4, 0x5470E8, 0x18205A); blob("mushroom", 196, 88, 9, 4, 0x5470E8, 0x18205A);
        blob("granite", 144, 84, 8, 5, 0x3C4488, 0x161A3C); blob("granite", 36, 72, 7, 5, 0x3C4488, 0x161A3C); blob("marble", 118, 80, 9, 5, 0xE4E8F4, 0x787E98); blob("marble", 24, 88, 7, 4, 0xE4E8F4, 0x787E98);
        blob("spider", 142, 56, 6, 4, 0x8C7A6A, 0x2A2228); blob("spider", 96, 72, 6, 4, 0x8C7A6A, 0x2A2228); blob("spider", 176, 92, 6, 3, 0x8C7A6A, 0x2A2228);
        blob("hive", 220, 60, 5, 4, 0xF0B020, 0xC87810); blob("hive", 242, 48, 5, 4, 0xF0B020, 0xC87810); blob("hive", 214, 84, 5, 4, 0xF0B020, 0xC87810);
        for (int y = 68; y < 80; y++) for (int x = 226; x < 246; x++) put(x, y, "temple", y == 68 || y == 79 || x == 226 || x == 245 || (y - 68) % 4 == 0 && x % 7 != 2 ? 0x9A5A1C : 0x3C2410);
        blob("aether", 272, 68, 7, 5, 0xA878E8, 0x2A1C50); for (int x = 267; x < 278; x++) for (int y = 69; y < 72; y++) put(x, y, "aether", 0xF4B0F0);
        blob("meteor", 145, (int)ground(145) + 1, 5, 3, 0xB0503C, 0x702E2A);
        for (int y = 18; y < 78; y++) for (int x = 27; x < 47; x++) { bool tower = y < 34; if (tower && (x < 32 || x > 42)) continue; if (!tower && y > 72 && x < 32) continue; put(x, y, "dungeon", y == 18 || tower && (x == 32 || x == 42) || !tower && ((y - 34) % 9 < 2 && x % 10 != 4 || (x - 27) % 10 == 0 && (y - 34) % 9 != 5) ? 0x5A6EC0 : 0x202850); }
        foreach (int x0 in new[] { 74, 128, 206 }) for (int x = -8; x <= 8; x++) { int top = 11 + (x0 & 1), deep = (int)(3.4 - Math.Abs(x) * .42); for (int y = 0; y <= deep; y++) put(x0 + x, top + y, "sky", y == 0 && Math.Abs(x) < 6 ? 0x4FB040 : 0xF0F4FF); if (x > -3 && x < 3) for (int y = 1; y < 4; y++) put(x0 + x, top - y, "sky", y == 3 ? 0xE0B040 : 0x50A0D8); }
        foreach (int x in new[] { 92, 96, 117, 184, 199, 203, 60, 66, 74, 82, 213, 219, 226, 233, 240, 246 }) { bool snow = x < 90, wild = x > 200; int g = (int)Math.Ceiling(ground(x)); for (int y = 1; y < 4; y++) put(x, g - y, wild ? "jungle" : snow ? "snow" : "forest", 0x7A4E2C); for (int u = -1; u < 2; u++) for (int v = 4; v < 7; v++) put(x + u, g - v, wild ? "jungle" : snow ? "snow" : "forest", snow ? 0xE8F0FA : wild ? 0x58A818 : 0x2F8C34); }
        colour = c; place = p;
    }
    static int Mul(int c, double f) { return Math.Min(255, (int)((c >> 16 & 255) * f)) << 16 | Math.Min(255, (int)((c >> 8 & 255) * f)) << 8 | Math.Min(255, (int)((c & 255) * f)); }
    static int Mix(int a, int b, double f) { int r = 0; for (int s = 0; s <= 16; s += 8) { int x = a >> s & 255, y = b >> s & 255; r |= (int)(x + (y - x) * f) << s; } return r; }

    // The world with one place lit up, and everything else dimmed.
    BitmapSource Picture(int spot)
    {
        BitmapSource b; if (pictures.TryGetValue(spot, out b)) return b; int[] px = new int[W * H];
        for (int i = 0; i < px.Length; i++)
        {
            bool on = place[i] == spot; int x = i % W, y = i / W, own = colour[i], col = spot <= 0 || on ? own : Mul(Mix(own, 0x20264A, .35), .62);
            if (spot > 0 && !on && (x > 0 && place[i - 1] == spot || x < W - 1 && place[i + 1] == spot || y > 0 && place[i - W] == spot || y < H - 1 && place[i + W] == spot)) col = 0xFFFFFF;
            px[i] = unchecked((int)0xFF000000) | col;
        }
        b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, px, W * 4); b.Freeze(); return pictures[spot] = b;
    }

    // ---- on the page

    static int Fit(double wide) { return Math.Max(1, Math.Min(3, (int)(wide - 96) / W)); } // pixels a block, never so big that the map fills the window
    int Cell { get { return Fit(ActualWidth > 0 ? ActualWidth : lit); } }
    protected override Size MeasureOverride(Size room) { lit = double.IsInfinity(room.Width) ? 680 : room.Width; int cell = Fit(lit); return new Size(Math.Min(lit, W * cell + 96), H * cell); }

    int Spot { get { return current == null ? 0 : Array.IndexOf(Spots, current.Spot); } }
    protected override void OnRender(DrawingContext dc)
    {
        int cell = Cell, show = over > 0 ? over : Spot; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        dc.DrawImage(Picture(show), new Rect(0, 0, W * cell, H * cell)); Brush muted = TryFindResource("Muted") as Brush ?? Brushes.White;
        foreach (KeyValuePair<string, int> l in Layers) { FormattedText t = Words(l.Key, 13, muted, false); dc.DrawText(t, new Point(W * cell + 12, l.Value * cell - t.Height / 2)); }
        Pen line = new Pen(muted, 1); foreach (int y in edges) dc.DrawLine(line, new Point(W * cell, y * cell + .5), new Point(W * cell + 8, y * cell + .5));
        if (show <= 0) return; string name = over > 0 ? Biomes(over) : current.Name; int n = 0; double sx = 0, top = H; for (int i = 0; i < place.Length; i++) if (place[i] == show) { n++; sx += i % W; top = Math.Min(top, i / W); }
        if (show == 9) sx = n * 20; // both seas: the name goes on the left one
        FormattedText label = Words(name, 14, Brushes.White, true); double x = Math.Max(4, Math.Min(W * cell - label.Width - 18, sx / Math.Max(1, n) * cell - label.Width / 2 - 7)), at = top * cell - label.Height - 10; if (at < 4) at = Math.Min(H * cell - 30, (top + 12) * cell);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0xE0, 0x0E, 0x15, 0x33)), null, new Rect(x, at, label.Width + 14, label.Height + 4), 3, 3); dc.DrawText(label, new Point(x + 7, at + 2));
    }
    FormattedText Words(string text, double size, Brush b, bool bold) { return new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), size, b); }
    string Biomes(int spot) { List<Biome> l = At(spot); return l.Count == 0 ? "" : l[0].Name; }
    List<Biome> At(int spot) { return atlas.Biomes.Where(b => b.Spot == Spots[spot]).ToList(); }

    int Under(Point p) { int cell = Cell, x = (int)(p.X / cell), y = (int)(p.Y / cell); return x < 0 || y < 0 || x >= W || y >= H ? -1 : place[y * W + x]; }
    protected override void OnMouseMove(MouseEventArgs e) { int n = Under(e.GetPosition(this)); if (n == over) return; over = n; Cursor = n > 0 ? Cursors.Hand : Cursors.Arrow; InvalidateVisual(); }
    protected override void OnMouseLeave(MouseEventArgs e) { over = -1; InvalidateVisual(); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { Press(e.GetPosition(this)); }
    public void Press(Point p) { int n = Under(p); if (n <= 0) return; List<Biome> l = At(n); if (l.Count > 0) Go(l[0]); }
    public Point Middle(string spot) { int n = Array.IndexOf(Spots, spot), i = Enumerable.Range(0, place.Length).Where(k => place[k] == n).Skip(place.Count(q => q == n) / 2).First(); return new Point((i % W + .5) * Cell, (i / W + .5) * Cell); }
}
