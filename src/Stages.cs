// The scenes built from the installed game's own pictures: what they share, the Underground Hallow and the Guide's house.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Draws itself again and again while it can be seen: smoothly in front, gently while the game is in front.
public abstract class Stage : FrameworkElement
{
    protected static readonly bool still = !SystemParameters.ClientAreaAnimation; // "animation effects" off in Windows
    protected readonly Easel easel = new Easel(); readonly DrawingVisual visual = new DrawingVisual(); readonly Stopwatch clock = Stopwatch.StartNew(); double last;
    protected double Now { get { return clock.Elapsed.TotalSeconds; } }
    public event Action<Brush, int> Arrived = delegate { }; // the ground's texture and the page's colour

    protected Stage()
    {
        ClipToBounds = true; AddVisualChild(visual);
        CompositionTarget.Rendering += delegate
        {
            double t = Now; if (!IsVisible || ActualWidth < 30) return;
            Window win = Window.GetWindow(this); if (win != null && win.WindowState == WindowState.Minimized) return;
            if (t - last < (still ? .5 : win != null && win.IsActive ? .015 : .045)) return;
            last = t; easel.Size = 1; easel.Cx = easel.Cy = 0;
            using (DrawingContext dc = visual.RenderOpen()) { easel.Dc = dc; Paint(dc, t, ActualWidth, ActualHeight); }
        };
    }
    protected override int VisualChildrenCount { get { return 1; } }
    protected override Visual GetVisualChild(int index) { return visual; }
    protected abstract void Paint(DrawingContext dc, double t, double w, double h);

    // Hard pixels, unless the screen's scaling would make them uneven.
    protected void Crisp(bool wanted)
    {
        PresentationSource s = PresentationSource.FromVisual(this); if (s != null && s.CompositionTarget != null) { double dpi = s.CompositionTarget.TransformToDevice.M11; if (Math.Abs(dpi - Math.Round(dpi)) > .01) wanted = false; }
        RenderOptions.SetBitmapScalingMode(visual, wanted ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.Linear);
    }

    // Reads pictures without holding up the window. One in an unknown format costs only the scene.
    protected readonly object desk = new object(); // taken by scenes that change often, so that only one is put together at a time
    protected void Fetch<T>(Func<T> read, Action<T> done)
    {
        ThreadPool.QueueUserWorkItem(delegate { T got; try { got = read(); } catch (Exception) { return; } Dispatcher.BeginInvoke(new Action(delegate { done(got); })); });
    }
    protected void Dress(Brush earth, int page) { Arrived(earth, page); }

    protected static Brush Fade(int color, byte from, byte to, double angle) { LinearGradientBrush b = new LinearGradientBrush(See(color, from), See(color, to), angle); b.Freeze(); return b; }
    static Color See(int c, byte a) { return Color.FromArgb(a, (byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    protected static Brush Tiled(Sprite s) { ImageBrush b = new ImageBrush(Pictures.Of(s)) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, s.W, s.H) }; b.Freeze(); return b; }
    protected static void Fill(DrawingContext dc, Brush b, double x, double y, double w, double h) { if (w > 0 && h > 0) dc.DrawRectangle(b, null, new Rect(x, y, w, h)); }
}

// The Underground Hallow. The hotbar stands on its floor, and a Chaos Elemental teleports to whatever slot gets a key.
public class HallowStage : Stage
{
    public const int Page = 0x30265E;
    class Kit { public Brush Back, Earth; public Sprite Stone; public Frame[] Shards; public Frame[][] Fairies; public Frame[] Elemental, Bat; }
    class Shard { public Frame Picture; public double X, Y, Phase; public int Color; }
    class Spark { public double X, Y, Vx, Vy, Life; public int Color; }
    static readonly int[] Colors = { 0x5FC0FF, 0xFF6AD0, 0xB07CFF }, Wings = { 0xFF9AD8, 0x8AFFC8, 0x9AD4FF };
    static readonly Brush shade = Fade(0x140C34, 0xC8, 0, 0), deep = Fade(0x140C34, 0, 0xA0, 90);
    const double Bar = 880, Shelf = 114; // the hotbar's width, and how high above the bottom its top is
    readonly List<Shard> shards = new List<Shard>(); readonly List<Spark> sparks = new List<Spark>(); readonly Random rng = new Random();
    Kit kit; BitmapSource cave; int caveW, caveH; double before, stood = -9, next = 4, at = .03, was; bool onBar; 

    public void Load(SpriteLoader loader)
    {
        if (loader == null || kit != null) return;
        Fetch(delegate
        {
            Art a = new Art(loader); Kit k = new Kit { Stone = Art.Tint(a.Sheet("Tiles_117"), 0xD8C4F4) };
            k.Back = Tiled(Art.Tint(a.Sheet("Background_206"), 0x5A4A9C)); k.Earth = a.Earth(a.Solid(117, 24, 24), 0x4E3F86, 1);
            Sprite s = a.Sheet("Tiles_129"); k.Shards = Enumerable.Range(0, 36).Select(i => Art.Ready(Art.Brighten(Art.Cut(s, i % 18 * 18, i / 18 * 18, 16, 16), 1.35))).ToArray();
            k.Fairies = new[] { "NPC_583", "NPC_584", "NPC_585" }.Select(n => a.Frames(n, 4)).ToArray(); k.Elemental = a.Frames("NPC_120", 15); k.Bat = a.Frames("NPC_137", 4); return k;
        }, delegate(Kit k) { kit = k; Dress(k.Earth, Page); });
    }

    // Light at a point across the width, 0 to 1, and the elemental comes to see.
    public void Burst(double across)
    {
        if (still || kit == null) return; double w = ActualWidth, y = ActualHeight - Shelf; Light(across * w, y - 24); Leave(); at = across; onBar = true; stood = Now; next = stood + 3.5;
    }
    void Leave() { Point p = Feet(ActualWidth, ActualHeight); Light(p.X, p.Y - 24); }
    Point Feet(double w, double h) { return onBar ? new Point(at * w, h - Shelf) : new Point(at < .5 ? 34 : w - 34, h - 64); }
    void Light(double x, double y) { for (int i = 0; i < 24; i++) sparks.Add(new Spark { X = x + rng.Next(-14, 15), Y = y + rng.Next(-24, 25), Vx = rng.Next(-60, 61), Vy = rng.Next(-90, 20), Life = 1, Color = Colors[1 + i % 2] }); }

    // How many blocks are solid from the bottom and from the top, at a column.
    static int Rise(int x, int wide, double w) { double side = Math.Min(x, wide - 1 - x), room = (w - Bar) / 32; return side < room - 2 ? 4 : side < room - 1 ? 3 : 2; }
    static int Hang(int x, int wide) { double n = Math.Sin(x * .55) + Math.Sin(x * .23 + 1.7) + Math.Sin(x * 1.31); return x > wide - 13 ? 3 : (x < wide * .45 ? 3 : 4) + (n > 1.1 ? 2 : n > .1 ? 1 : 0) - (x < wide * .45 && n > 1.1 ? 1 : 0); }

    void Dig(double w, double h)
    {
        int wide = (int)Math.Ceiling(w / 16), high = (int)Math.Ceiling(h / 16); if (cave != null && wide == caveW && high == caveH) return; caveW = wide; caveH = high;
        Func<int, int, bool> solid = (x, y) => { x = Math.Max(0, Math.Min(wide - 1, x)); return y < Hang(x, wide) || y >= high - Rise(x, wide, w); };
        Sprite s = new Sprite { W = wide * 16, H = high * 16, Pixels = new int[wide * high * 256] }; Random r = new Random(9); Art.Blocks(s, kit.Stone, solid, wide, high, 0, 0, r); cave = Pictures.Of(s); shards.Clear();
        for (int x = 0; x < wide; x++)
            for (int down = 0; down < 2; down++)
            {
                if (r.Next(100) > (down == 1 ? 34 : 46) || down == 1 && x < wide * .42) continue; // the left is for the headline
                int c = r.Next(18), y = down == 1 ? Hang(x, wide) : high - Rise(x, wide, w) - 1; shards.Add(new Shard { Picture = kit.Shards[c + down * 18], X = x * 16 + 8, Y = y * 16 + 8 + (down == 1 ? -2 : 2), Color = Colors[c % 3], Phase = r.NextDouble() * 6 });
            }
    }

    protected override void Paint(DrawingContext dc, double t, double w, double h)
    {
        Crisp(true); Fill(dc, Easel.Solid(0x1E1644), 0, 0, w, h); if (kit == null) return; Dig(w, h); double dt = Math.Min(.1, t - before), time = still ? 2 : t; before = t;
        Fill(dc, kit.Back, 0, 0, w, h); Fill(dc, deep, 0, 0, w, h); Fill(dc, shade, 0, 0, w * .6, h);
        double drop = h - caveH * 16; foreach (Shard s in shards) easel.Glow(s.X, s.Y + drop, 46, s.Color, .22 + .1 * Math.Sin(time * 1.3 + s.Phase));
        dc.DrawImage(cave, new Rect(0, drop, caveW * 16, caveH * 16)); foreach (Shard s in shards) easel.Put(s.Picture, s.X, s.Y + drop);
        for (int i = 0; i < 34; i++) easel.Dot((i * 197 + 12 * Math.Sin(time * .6 + i)) % w, 48 + (i * 61 + 4000 - time * (5 + i % 3 * 3) % 4000) % (h - 60), 2, Colors[i % 3], .4 + .4 * Math.Sin(time * 1.9 + i));

        double b = time * .34, bx = w * (.74 + .17 * Math.Sin(b)); easel.Put(kit.Bat[(int)(time * 11) % 4], bx, 116 + 16 * Math.Sin(b * 3.1) + 4 * Math.Sin(time * 7), 0, Math.Cos(b) > 0 ? -1 : 1);

        // the elemental: on a ledge at one side, or on the slot that was just set
        if (!still && t > next) { Leave(); if (onBar) { onBar = false; at = rng.Next(2); } else at = at < .5 ? 1 : 0; stood = t; next = t + 6 + rng.NextDouble() * 6; Point p = Feet(w, h); Light(p.X, p.Y - 24); }
        Point feet = Feet(w, h); double stroll = onBar || still ? 0 : 13 * Math.Asin(Math.Sin(time * 1.1)) / 1.57, seen = still ? 1 : Math.Min(1, (t - stood) / .25); bool right = stroll >= was; was = stroll;
        easel.Glow(feet.X + stroll, feet.Y - 24, 52, 0xFF6AD0, .28 * seen); Frame e = kit.Elemental[onBar || still ? 0 : 1 + (int)(time * 9) % 14]; easel.Put(e, feet.X + stroll, feet.Y + 2 - e.H / 2, 0, right ? 1 : -1, 1, seen);

        for (int i = 0; i < 3; i++)
        {
            double a = time * (.33 + i * .06) + i * 2.1; Func<double, Point> where = q => new Point(w * (.55 + .4 * Math.Sin(q)), 122 + 26 * Math.Sin(q * 2.3 + i)); Point p = where(a); easel.Glow(p.X, p.Y, 34, Wings[i], .5);
            for (int k = 2; k < 9; k++) { Point q = where(a - k * .02); easel.Dot(q.X, q.Y + k, k < 5 ? 3 : 2, Wings[i], .75 - k * .08); } easel.Put(kit.Fairies[i][(int)(time * 12 + i) % 4], p.X, p.Y, 0, Math.Cos(a) > 0 ? -1 : 1);
        }
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            Spark s = sparks[i]; s.Vy += 130 * dt; s.X += s.Vx * dt; s.Y += s.Vy * dt; s.Life -= dt * 1.5; if (s.Life <= 0) { sparks.RemoveAt(i); continue; } easel.Dot(s.X, s.Y, 4, s.Color, s.Life); easel.Dot(s.X + 1, s.Y + 1, 2, 0xFFFFFF, s.Life);
        }
    }
}

// The Guide at home by the fire, in a house built from the game's blocks and furniture.
public class HouseStage : Stage
{
    public const int Page = 0x3A2A28;
    class Kit { public Brush Wall, Beam, Earth; public BitmapSource Floor; public Frame Post, Table, Chair, Clock, Moon; public Frame[] Fire, Books, Heads, Candle, Light, Guide, Bunny; }
    static readonly Brush shade = Fade(0x160E14, 0xA8, 0, 0), night = Fade(0x101A48, 0xFF, 0xFF, 90), dusk = Fade(0x5A5AA8, 0, 0xFF, 90), low = Fade(0x160E14, 0x70, 0, 90);
    Kit kit; double spoke = -9;

    public void Load(SpriteLoader loader)
    {
        if (loader == null || kit != null) return;
        Fetch(delegate
        {
            Art a = new Art(loader); Kit k = new Kit(); k.Wall = Tiled(Art.Brighten(a.Wall(4, 32, 16, 0xE8D0C0), 1.25)); k.Earth = a.Earth(a.Solid(30, 24, 24), 0x5A4238, 1);
            Sprite wood = a.Sheet("Tiles_30"), floor = new Sprite { W = 1024, H = 32, Pixels = new int[1024 * 32] }, beam = new Sprite { W = 1024, H = 32, Pixels = new int[1024 * 32] }, post = new Sprite { W = 16, H = 160, Pixels = new int[2560] };
            Art.Blocks(floor, wood, (x, y) => y >= 0, 64, 2, 0, 0, new Random(2)); Art.Blocks(beam, Art.Tint(wood, 0xC0B0B0), (x, y) => y < 2, 64, 2, 0, 0, new Random(3)); k.Floor = Pictures.Of(floor); k.Beam = Tiled(beam);
            Sprite pole = Art.Tint(a.Sheet("Tiles_124"), 0xC8B4AC); for (int i = 0; i < 10; i++) Art.Paste(post, Art.Cut(pole, 90, i % 3 * 18, 16, 16), 0, i * 16); k.Post = Art.Ready(post);
            Func<string, int, int, int, int, Frame> piece = (f, x, y, wide, high) => Art.Ready(a.Furniture(f, x, y, wide, high));
            k.Fire = Enumerable.Range(0, 8).Select(i => piece("Tiles_405", 0, i * 38, 3, 2)).ToArray(); k.Books = new[] { 0, 5, 7 }.Select(i => piece("Tiles_101", i * 54, 0, 3, 4)).ToArray(); k.Heads = new[] { 1, 10, 7 }.Select(i => piece("Tiles_240", i * 54, 0, 3, 3)).ToArray();
            k.Table = piece("Tiles_14", 0, 0, 3, 2); k.Chair = piece("Tiles_15", 18, 0, 1, 2); k.Clock = piece("Tiles_104", 0, 0, 2, 5); k.Candle = new[] { piece("Tiles_33", 0, 0, 1, 1) }; k.Light = new[] { piece("Tiles_34", 0, 0, 3, 3) };
            k.Moon = a.Frames("Moon_0", 8, .6)[0]; k.Guide = a.Frames("NPC_22", 26); k.Bunny = a.Frames("NPC_46", 7); return k;
        }, delegate(Kit k) { kit = k; Dress(k.Earth, Page); });
    }

    // He gestures while telling you something new.
    public void Speak() { spoke = Now; }

    protected override void Paint(DrawingContext dc, double t, double w, double h)
    {
        Crisp(true); Fill(dc, Easel.Solid(0x2A1E20), 0, 0, w, h); if (kit == null) return; double time = still ? 2 : t, floor = h - 32, more = w - 1080, roof = 60;
        Action<Frame, double, double> stand = (f, x, y) => dc.DrawImage(f.Image, new Rect(Math.Round(x), Math.Round(y - f.H), f.W, f.H)); // x is its left edge, y what it stands on
        Fill(dc, kit.Wall, 0, 0, w, floor); Fill(dc, low, 0, 0, w, floor);
        foreach (double x in new[] { 464, 656 + more * .3, 836 + more * .6, w - 16 }) stand(kit.Post, x, floor);

        double wx = Math.Round(680 + more * .4), wy = 92; Fill(dc, Easel.Solid(0x2B1A14), wx - 6, wy - 6, 92, 68); Fill(dc, Easel.Solid(0x8A5A3C), wx - 4, wy - 4, 88, 64); Fill(dc, night, wx, wy, 80, 56); Fill(dc, dusk, wx, wy + 20, 80, 36);
        for (int i = 0; i < 12; i++) easel.Dot(wx + 3 + i * 29 % 74, wy + 3 + i * 17 % 47, 2, 0xFFFFFF, .5 + .45 * Math.Sin(time * 1.5 + i * 2)); dc.DrawImage(kit.Moon.Image, new Rect(wx + 48, wy + 7, 24, 24));
        Fill(dc, Easel.Solid(0x8A5A3C), wx + 38, wy, 4, 56); Fill(dc, Easel.Solid(0x8A5A3C), wx, wy + 26, 80, 4);

        double fx = Math.Round(780 + more * .55), bx = Math.Round(864 + more * .8); double flicker = 1 + .1 * Math.Sin(time * 9) + .06 * Math.Sin(time * 23);
        stand(kit.Heads[0], fx, 148); stand(kit.Fire[(int)(time * 9) % 8], fx, floor);
        for (int i = 0; i < 3; i++) stand(kit.Books[i], bx + i * 52, floor); stand(kit.Heads[1], bx + 26, floor - 70); stand(kit.Heads[2], bx + 80, floor - 70); stand(kit.Clock, bx + 162, floor);
        double tx = Math.Round(572 + more * .15); stand(kit.Chair, tx - 14, floor); stand(kit.Table, tx, floor); stand(kit.Candle[0], tx + 16, floor - 30); stand(kit.Light[0], tx, roof + 48);
        Fill(dc, kit.Beam, 0, 28, w, 32); for (double x = 0; x < w; x += 1024) dc.DrawImage(kit.Floor, new Rect(x, floor, 1024, 32));

        easel.Glow(fx + 24, floor - 14, 150, 0xFF8A2C, .34 * flicker); easel.Glow(tx + 24, roof + 30, 130, 0xFFC460, .3 * (2 - flicker)); easel.Glow(tx + 24, floor - 42, 46, 0xFFC460, .3 * flicker);
        double talk = t - spoke; Frame g = kit.Guide[talk < 1.6 && !still ? 21 + (int)(talk * 5) % 5 : 0]; easel.Put(g, 510, floor + 2 - g.H / 2);

        // a bunny that can't sit still for long
        double lap = time % 22, far = 96 + more * .3, hop = 0, run = lap < 5 ? 0 : lap < 8 ? (lap - 5) / 3 : lap < 15 ? 1 : lap < 18 ? 1 - (lap - 15) / 3 : 0; bool going = run > 0 && run < 1; if (going) hop = 7 * Math.Abs(Math.Sin(time * 8));
        Frame r = kit.Bunny[going ? 1 + (int)(time * 12) % 6 : 0]; easel.Put(r, tx + 76 + run * far, floor + 2 - r.H / 2 - hop, 0, lap >= 5 && lap < 15 ? -1 : 1);
        for (int i = 0; i < 22; i++) easel.Dot((i * 153 + time * 7 + 14 * Math.Sin(time * .5 + i)) % w, 64 + (i * 47 + time * 3) % (floor - 70), 2, 0xFFD890, .3 + .3 * Math.Sin(time + i));
        Fill(dc, shade, 0, 0, 470, floor);
    }
}
