// The animated pixel-art scenes at the top of each tab.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// A picture drawn at a third of its size and enlarged, about 30 times a second while it can be seen.
public abstract class PixelScene : Image
{
    protected const int Scale = 3;
    protected static readonly bool still = !SystemParameters.ClientAreaAnimation; // "animation effects" off in Windows
    protected readonly Random rng = new Random(7);
    protected int[] px; protected int w, h; protected double t;
    readonly Stopwatch clock = Stopwatch.StartNew();
    WriteableBitmap bitmap; double lastFrame;

    protected PixelScene()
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

    protected virtual void Resized() { }
    protected abstract void Paint(double dt);

    void Frame(double dt)
    {
        if (ActualWidth < 30 || ActualHeight < 30) return;
        int nw = (int)Math.Ceiling(ActualWidth / Scale), nh = (int)Math.Ceiling(ActualHeight / Scale);
        if (nw != w || nh != h || bitmap == null)
        {
            w = nw; h = nh; px = new int[w * h];
            bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null); Source = bitmap;
            Resized();
        }
        if (!still) t += dt;
        Paint(dt);
        bitmap.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);
    }

    protected static int Mix(int a, int b, double f)
    {
        f = f < 0 ? 0 : f > 1 ? 1 : f; int r = 255 << 24;
        for (int s = 0; s <= 16; s += 8) { int x = a >> s & 255, y = b >> s & 255; r |= (int)(x + (y - x) * f) << s; }
        return r;
    }
    protected void Set(int x, int y, int c) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c; }
    protected void Tint(int x, int y, int c, double f) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = Mix(px[y * w + x], c, f); }
    protected void Box(int x0, int y0, int bw, int bh, int c) { for (int y = y0; y < y0 + bh; y++) for (int x = x0; x < x0 + bw; x++) Set(x, y, c | 255 << 24); }

    // Light in three flat steps, as in pixel art.
    protected void Glow(double cx, double cy, double r, int c, double strength)
    {
        for (int y = (int)(cy - r); y <= cy + r; y++)
            for (int x = (int)(cx - r); x <= cx + r; x++)
            {
                double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                if (d < 1) Tint(x, y, c, strength * Math.Ceiling((1 - d) * 3) / 3);
            }
    }

    protected void Stamp(string[] shape, int x0, int y0, int color, double alpha)
    {
        for (int y = 0; y < shape.Length; y++)
            for (int x = 0; x < shape[y].Length; x++)
                if (shape[y][x] == 'x') Tint(x0 + x, y0 + y, color, alpha);
    }

    // Terraria draws each art pixel as 2x2, so every second pixel gives the original art. size shrinks it further.
    protected void Draw(Sprite s, double cx, double cy, double alpha, double size = 1)
    {
        double step = 2 / size; int sw = (int)(s.W / step), sh = (int)(s.H / step), x0 = (int)cx - sw / 2, y0 = (int)cy - sh / 2;
        for (int y = 0; y < sh; y++)
            for (int x = 0; x < sw; x++)
            {
                int c = s.Pixels[(int)(y * step) * s.W + (int)(x * step)];
                if ((c >> 24 & 255) > 127) Tint(x0 + x, y0 + y, c, alpha);
            }
    }
}

// A small pixel-art pond, drawn at a third of its size and enlarged. It mirrors the real bobber.
public class Pond : PixelScene
{
    class Particle { public double X, Y, Vx, Vy, Life; public int Color; }
    class Swimmer { public Sprite Sprite; public double X, Y, Vx, Vy, Life, Gravity; }

    readonly List<Particle> particles = new List<Particle>();
    readonly List<Swimmer> swimmers = new List<Swimmer>();
    int surface;
    double night, blood, bobX, bobY;
    Phase phase = Phase.Offline; Sprite hooked; bool enemy, placed, nightTarget, bloodTarget;

    static readonly string[] Fish = { "..xxxx..x", ".xxxxxxxx", "xxxxxxxx.", ".xxxxxxxx", "..xxxx..x" };
    static readonly string[] Float = { "..k..", ".rrr.", "rrrrr", "rrrrr", "wwwww", ".www." };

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

    int Light(int day, int dark, int red) { return Mix(Mix(day, dark, night), red, blood * night); }
    int Wave(double x) { return surface + (int)Math.Round(Math.Sin(x * .09 + t * 1.3) * .9 + Math.Sin(x * .031 - t * .8) * 1.2); }

    protected override void Resized() { surface = h * 58 / 100; }

    protected override void Paint(double dt)
    {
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
}

// The Underground Hallow: pearlstone, glowing crystals and the odd fairy.
public class HallowScene : PixelScene
{
    class Crystal { public double X, Y, Height, Lean, Phase; public int Color; public bool Down; }
    class Spark { public double X, Y, Vx, Vy, Life; public int Color; }
    static readonly int[] Colors = { 0xFF8AD8, 0x7FD0FF, 0xC79BFF };
    readonly List<Crystal> crystals = new List<Crystal>(); readonly List<Spark> sparks = new List<Spark>();
    int[] back;

    int Floor(double x) { return h - 9 - (int)(3 * Math.Sin(x * .035) + 2 * Math.Sin(x * .11 + 2) + 2 * Math.Sin(x * .29)); }
    int Roof(double x) { double room = x < w * .5 ? 0 : 1; return 14 + (int)(2 * Math.Sin(x * .028 + 1) + 2 * Math.Sin(x * .083) + (1 + 4 * room) * Math.Abs(Math.Sin(x * .21 + 1))); }

    protected override void Resized()
    {
        Random r = new Random(11); crystals.Clear(); back = new int[w * h];
        for (int x = 0; x < w; x++)
        {
            int roof = Roof(x), floor = Floor(x);
            double far = h * .62 - 12 * Math.Sin(x * .017 + 2) - 5 * Math.Sin(x * .06), hang = h * .36 + 9 * Math.Sin(x * .023) + 6 * Math.Abs(Math.Sin(x * .075));
            bool pillar = Math.Sin(x * .034 + .6) > .86;
            for (int y = 0; y < h; y++)
            {
                int c = Mix(0x2A1B5E, 0x6A3C9C, Math.Floor((double)y / h * 8) / 8);
                if (y > far || y < hang || pillar) c = Mix(0x35226E, 0x4B2F86, Math.Floor((double)y / h * 6) / 6);
                if (y <= roof || y >= floor)
                {
                    int depth = y <= roof ? roof - y : y - floor;
                    c = depth == 0 ? 0xF0D8FF : depth < 3 ? 0xC3A6EC : Mix(0x8E78C4, 0x2D2359, Math.Min(1, Math.Floor(depth / 3.0) * .28));
                    if (depth > 2 && (x * 7 + y * 13) % 23 == 0) c = Mix(c, 0xE4CCFF, .25);
                }
                back[y * w + x] = c | 255 << 24;
            }
        }
        for (double x = 10; x < w; x += 16 + r.Next(26))
        {
            bool down = r.Next(5) < 2 && x > w * .5; // the left is for the headline
            int color = Colors[r.Next(3)];
            for (int i = 0; i < 2 + r.Next(2); i++)
            {
                double at = x + i * 4 - 3;
                crystals.Add(new Crystal { X = at, Y = down ? Roof(at) - 1 : Floor(at) + 1, Down = down, Height = 7 + r.Next(down ? 7 : 11), Lean = (i - .8) * .3, Color = color, Phase = r.NextDouble() * 6 });
            }
        }
        int[] keep = px; px = back; foreach (Crystal c in crystals) Shard(c); px = keep;
    }

    void Shard(Crystal c)
    {
        for (int i = 0; i < c.Height; i++)
        {
            double half = Math.Min(2.2, (c.Height - i) * .45), cx = c.X + c.Lean * i; int y = (int)(c.Down ? c.Y + i : c.Y - i);
            for (int x = (int)Math.Round(cx - half); x <= Math.Round(cx + half); x++)
                Set(x, y, Mix(c.Color, x < cx - .4 ? 0xFFFFFF : 0x4A2A8A, x < cx - .4 ? .55 : x > cx + .6 ? .35 : 0));
        }
    }

    // A burst of light at a point across the width, 0 to 1.
    public void Burst(double across)
    {
        if (still || h == 0) return;
        for (int i = 0; i < 26; i++) sparks.Add(new Spark { X = across * w, Y = h * .6, Vx = (rng.NextDouble() - .5) * 70, Vy = -20 - rng.NextDouble() * 55, Life = 1, Color = Colors[i % 3] });
    }

    protected override void Paint(double dt)
    {
        Array.Copy(back, px, px.Length);
        foreach (Crystal c in crystals) Glow(c.X + c.Lean * c.Height / 2, c.Y + (c.Down ? 1 : -1) * c.Height / 2, 11, c.Color, .13 + .08 * Math.Sin(t * 1.4 + c.Phase));
        for (int i = 0; i < 26; i++) // dust catching the light
        {
            double y = h - (t * (2 + i % 3) + i * 37) % h, x = (i * 71 + 9 + 4 * Math.Sin(t * .6 + i)) % w;
            Tint((int)x, (int)y, Colors[i % 3], .35 + .35 * Math.Sin(t * 2 + i));
        }
        for (int i = 0; i < 3; i++) // fairies
        {
            double a = t * (.35 + i * .07) + i * 2.1, x = w * (.5 + .46 * Math.Sin(a)), y = h * .42 + h * .16 * Math.Sin(a * 2.3 + i);
            Glow(x, y, 8, Colors[i], .45);
            for (int k = 1; k < 7; k++) Tint((int)(w * (.5 + .46 * Math.Sin(a - k * .02))), (int)(h * .42 + h * .16 * Math.Sin((a - k * .02) * 2.3 + i)), Colors[i], .6 - k * .08);
            bool flap = Math.Sin(t * 26 + i) > 0;
            Set((int)x - 1, (int)y - (flap ? 2 : 1), -1); Set((int)x + 1, (int)y - (flap ? 2 : 1), -1); Set((int)x, (int)y, -1); Set((int)x, (int)y - 1, -1);
        }
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            Spark s = sparks[i]; s.Vy += 60 * dt; s.X += s.Vx * dt; s.Y += s.Vy * dt; s.Life -= dt * 1.3;
            if (s.Life <= 0) { sparks.RemoveAt(i); continue; }
            Tint((int)s.X, (int)s.Y, 0xFFFFFF, s.Life); Tint((int)s.X + 1, (int)s.Y, s.Color, s.Life);
        }
    }
}

// The Guide at home, by the fire.
public class HouseScene : PixelScene
{
    public Sprite Guide; double hop;
    int[] back; int floor;
    public void Hop() { hop = 1; }

    protected override void Resized()
    {
        floor = h - 6; back = new int[w * h]; int[] keep = px; px = back; Random r = new Random(5);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int plank = (x + 400) / 9, c = Mix(0x4A3558, 0x3D2C4E, plank * 7 % 5 / 4.0);
                if ((x + 400) % 9 == 0) c = 0x2E2140;
                else if ((x * 3 + y * 7 + plank * 11) % 41 == 0) c = Mix(c, 0x2E2140, .5);
                if (y >= floor) c = y == floor ? 0xA3765A : (x + y / 3 * 13) % 22 == 0 ? 0x4E3444 : 0x74503F;
                px[y * w + x] = c | 255 << 24;
            }
        for (int x = 0; x < w; x += 118) { Box(x + 30, 0, 5, floor, 0x65463F); Box(x + 30, 0, 1, floor, 0x8A6350); }
        // bookshelves, the length of the wall on the right
        int[] spines = { 0xC8504F, 0x4F8FC8, 0x5FA85A, 0xD9A441, 0x8C62C0, 0xC9C2B0 };
        for (int sx = w - 76; sx < w - 12; sx += 32)
        {
            Box(sx, floor - 30, 28, 30, 0x57392F); Box(sx + 1, floor - 29, 26, 28, 0x2C1D2B);
            for (int row = 0; row < 3; row++)
            {
                for (int x = sx + 2; x < sx + 25; ) { int bw = 1 + r.Next(3), bh = 5 + r.Next(3); if (r.Next(7) > 0) { int c = spines[r.Next(6)]; Box(x, floor - 21 + row * 9 - bh, bw, bh, c); Box(x, floor - 21 + row * 9 - bh, 1, bh, Mix(c, 0xFFFFFF, .25)); } x += bw; }
                Box(sx + 1, floor - 21 + row * 9, 26, 1, 0x7A5342);
            }
        }
        px = keep;
    }

    int WindowX { get { return (int)(w * .60); } }
    int FireX { get { return (int)(w * .72); } }

    protected override void Paint(double dt)
    {
        Array.Copy(back, px, px.Length);
        // window: night sky with a slow drift of stars
        int wx = WindowX, wy = floor - 27;
        Box(wx - 2, wy - 2, 24, 19, 0x7A5342);
        for (int y = 0; y < 15; y++) for (int x = 0; x < 20; x++) Set(wx + x, wy + y, Mix(0x141C46, 0x4B5CA8, Math.Floor(y / 3.0) / 5));
        for (int i = 0; i < 9; i++) Tint(wx + (i * 7 + 3) % 20, wy + (i * 5 + 1) % 11, 0xFFFFFF, .5 + .45 * Math.Sin(t * 1.6 + i * 2));
        Box(wx + 13, wy + 2, 3, 3, 0xF4EFC6); Box(wx + 9, wy, 1, 15, 0x7A5342); Box(wx, wy + 7, 20, 1, 0x7A5342);
        // fireplace
        int fx = FireX; double flicker = .8 + .12 * Math.Sin(t * 9) + .08 * Math.Sin(t * 23);
        Box(fx, floor - 18, 24, 18, 0x6E6A80); Box(fx - 1, floor - 20, 26, 2, 0x8D89A0); Box(fx + 4, floor - 13, 16, 13, 0x1B1426);
        for (int i = 0; i < 4; i++) Box(fx + 2 + i * 6, floor - 16 + i % 2, 4, 1, 0x5B576D);
        for (int x = 0; x < 12; x++)
        {
            double tall = (5 - Math.Abs(x - 5.5) * .7) * (1 + .5 * Math.Sin(t * 11 + x * 1.9)) + 1.5;
            for (int y = 0; y < tall; y++) Set(fx + 6 + x, floor - 2 - y, Mix(0xFFE27A, 0xF0562C, y / Math.Max(1, tall)));
        }
        Box(fx + 6, floor - 2, 12, 2, 0x4A2C22);
        Glow(fx + 12, floor - 5, 46 * flicker, 0xFF9A3C, .20);
        // lantern
        int lx = (int)(w * .455); double sway = Math.Sin(t * .9) * 1.2;
        for (int y = 0; y < floor - 28; y++) Set(lx + (int)(sway * y / 20), y, unchecked((int)0xFF2E2140));
        Box(lx - 2 + (int)sway, floor - 28, 5, 6, 0xFFD06A); Box(lx - 2 + (int)sway, floor - 29, 5, 1, 0x57392F); Box(lx - 2 + (int)sway, floor - 22, 5, 1, 0x57392F);
        Glow(lx + sway, floor - 25, 24, 0xFFC45C, .26 * flicker);
        // the Guide
        hop = Math.Max(0, hop - dt * 2.6);
        if (Guide != null) Draw(Guide, w * .525, floor - Guide.H / 4.0 + 1 - Math.Abs(Math.Sin(hop * Math.PI)) * 6 - (Math.Sin(t * 2) > .6 ? 0 : 0), 1);
        for (int i = 0; i < 14; i++) Tint((int)((i * 53 + t * 3 + 6 * Math.Sin(t * .5 + i)) % w), (int)(12 + (i * 29 + t * 1.5) % Math.Max(1, floor - 14)), 0xFFE0A0, .22 + .2 * Math.Sin(t + i));
    }
}

// Where each boss is fought, with its portrait hovering on the right.
public class BossScene : PixelScene
{
    class Look { public int Top, Low, Far, Near, Edge; public string Shape, Air; public int AirColor; }
    static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
    {
        { "forest", L(0x2F6FC4, 0x9AD4F2, 0x3C8F86, 0x2F7F4A, 0x66B84E, "hills", "leaves", 0xB7E07A) }, { "night", L(0x0D1233, 0x3A4A92, 0x1E2B5E, 0x15224A, 0x2F4A70, "hills", "stars", 0xFFFFFF) },
        { "corruption", L(0x1D1430, 0x5B4480, 0x3A2A58, 0x2A1E44, 0x7E5FB0, "spikes", "ash", 0xA78BD8) }, { "crimson", L(0x2A0D16, 0x8A3038, 0x561C26, 0x3D131C, 0xC04A48, "spikes", "ash", 0xF08078) },
        { "hive", L(0x5A3208, 0xD98E1E, 0x9A5C0E, 0x6E3F0A, 0xF2B93A, "comb", "bees", 0xFFE16A) }, { "dungeon", L(0x12183A, 0x36427E, 0x27315F, 0x1B2348, 0x5B6BB0, "bricks", "motes", 0x8FB4FF) },
        { "snow", L(0x4F7FB4, 0xCFE6F5, 0x8FB4D2, 0x7298BC, 0xF4FBFF, "hills", "snow", 0xFFFFFF) }, { "underworld", L(0x240808, 0xA8330F, 0x5C1A0C, 0x3A0F0A, 0xFF7A1E, "towers", "embers", 0xFFB040) },
        { "hallow", L(0x5B78D8, 0xF5B8E8, 0x9C86D8, 0x6E8FD0, 0x8FE6E0, "hills", "motes", 0xFFE8FF) }, { "mechnight", L(0x120C22, 0x5A2A46, 0x2C1A38, 0x1C1028, 0x7A3A52, "towers", "stars", 0xFF9A9A) },
        { "jungle", L(0x0C2A1E, 0x2F7A4A, 0x1B4F33, 0x123824, 0x6EC24A, "vines", "spores", 0xF58AC8) }, { "temple", L(0x2A1A08, 0x8A5A1C, 0x5E3C12, 0x40290C, 0xC98A30, "bricks", "embers", 0xFFD060) },
        { "ocean", L(0x2A5FA8, 0xA6DDEE, 0x3E86B8, 0x2A6A9C, 0xD8F4FA, "waves", "spray", 0xE8FAFF) }, { "hallownight", L(0x160F3C, 0x8A4FA8, 0x3F2C78, 0x2B1F5A, 0xE0A0F0, "hills", "motes", 0xFFD0FA) },
        { "space", L(0x05060F, 0x23305E, 0x141B3A, 0x0C1128, 0x4E7FA8, "rocks", "stars", 0xBFF6E8) },
    };
    static Look L(int top, int low, int far, int near, int edge, string shape, string air, int color) { return new Look { Top = top, Low = low, Far = far, Near = near, Edge = edge, Shape = shape, Air = air, AirColor = color }; }

    public Sprite Portrait { get { return boss; } }
    Look look = Looks["forest"]; Sprite boss; int[] back, before; double fade, enter, smallSize; bool cut; Sprite small;

    public void Show(string scene, Sprite portrait)
    {
        Look next = Looks[scene];
        if (px != null) { before = (int[])px.Clone(); fade = 1; }
        look = next; boss = portrait; cut = Cut(portrait); small = null; enter = still ? 0 : 1; if (w > 0) Resized();
    }

    // One pixel per scene pixel, averaged, so thin lines survive in portraits that have to be made smaller.
    static Sprite Shrink(Sprite s, double size)
    {
        double step = 2 / size; Sprite r = new Sprite { W = (int)(s.W / step), H = (int)(s.H / step) }; r.Pixels = new int[r.W * r.H];
        for (int y = 0; y < r.H; y++)
            for (int x = 0; x < r.W; x++)
            {
                int n = 0, solid = 0, red = 0, green = 0, blue = 0;
                for (int v = (int)(y * step); v < (int)((y + 1) * step); v++)
                    for (int u = (int)(x * step); u < (int)((x + 1) * step); u++)
                    {
                        int c = s.Pixels[v * s.W + u]; n++; if ((c >> 24 & 255) < 128) continue;
                        solid++; red += c >> 16 & 255; green += c >> 8 & 255; blue += c & 255;
                    }
                if (solid * 5 >= n * 2 && solid > 0) r.Pixels[y * r.W + x] = unchecked((int)0xFF000000) | red / solid << 16 | green / solid << 8 | blue / solid;
            }
        return r;
    }

    // Some portraits stop in a straight line at the bottom. Those rise from the ground instead of floating.
    static bool Cut(Sprite s)
    {
        if (s == null) return false;
        int solid = 0; for (int x = 0; x < s.W; x++) if ((s.Pixels[(s.H - 1) * s.W + x] >> 24 & 255) > 127) solid++;
        return solid > s.W / 4;
    }

    int Ground(double x, bool near)
    {
        double b = near ? h * .84 : h * .66;
        switch (look.Shape)
        {
            case "spikes": return (int)(b - (near ? 8 : 13) * Math.Pow(Math.Abs(Math.Sin(x * (near ? .06 : .041) + (near ? 1 : 0))), 3) - 3 * Math.Sin(x * .02));
            case "towers": { int block = (int)(x / (near ? 17 : 12)); int tall = (block * 7919 + (near ? 3 : 0)) % 17; return (int)(b - (near ? 4 : tall) + (tall % 3 == 0 ? 5 : 0)); }
            case "rocks": return (int)(b + 6 - 5 * Math.Abs(Math.Sin(x * .05 + (near ? 2 : 0))) - 2 * Math.Sin(x * .17));
            case "bricks": return (int)b + (near ? 2 : 0);
            case "comb": return (int)(b - 5 * Math.Abs(Math.Sin(x * .045 + (near ? 1 : 0))));
            default: return (int)(b - (near ? 4 : 7) * Math.Sin(x * (near ? .024 : .017) + (near ? 3 : 1)) - (near ? 2 : 4) * Math.Sin(x * .061));
        }
    }

    protected override void Resized()
    {
        back = new int[w * h]; if (before != null && before.Length != back.Length) before = null;
        for (int x = 0; x < w; x++)
        {
            int far = Ground(x, false), near = Ground(x, true);
            for (int y = 0; y < h; y++)
            {
                int c = Mix(look.Top, look.Low, Math.Floor((double)y / (h * .75) * 9) / 9);
                if (look.Shape == "bricks" && y < far) { bool mortar = y % 6 == 0 || (x + y / 6 % 2 * 7) % 14 == 0; c = Mix(c, look.Far, mortar ? .75 : .35); }
                if (look.Shape == "comb" && y < far) { int cy = y / 7, cx = (x + cy % 2 * 5) / 10; bool wall = y % 7 == 0 || (x + cy % 2 * 5) % 10 == 0; c = Mix(c, look.Far, wall ? .7 : (cx * 5 + cy * 3) % 7 == 0 ? .45 : .1); }
                if (look.Shape == "vines" && y < h * .30 + 14 * Math.Abs(Math.Sin(x * .43)) * Math.Abs(Math.Sin(x * .067))) c = look.Near;
                if (y >= far) c = y == far ? Mix(look.Far, look.Edge, .4) : Mix(look.Far, look.Near, Math.Min(1, (y - far) / 14.0));
                if (y >= near) c = y == near ? look.Edge : y == near + 1 ? Mix(look.Edge, look.Near, .5) : Mix(look.Near, 0x26315F, Math.Min(1, Math.Floor((y - near) / 3.0) * .3));
                double shade = 1 - x / (w * .62); // keeps the words on the left readable
                if (shade > 0) c = Mix(c, 0x101733, Math.Min(.62, shade * .8));
                back[y * w + x] = c | 255 << 24;
            }
        }
    }

    protected override void Paint(double dt)
    {
        Array.Copy(back, px, px.Length);
        for (int i = 0; i < 46; i++) Air(i);
        enter = Math.Max(0, enter - dt * 2.2);
        if (boss != null)
        {
            double most = h * .74, size = Math.Min(1, Math.Min(most / (boss.H / 2.0), w * .34 / (boss.W / 2.0)));
            double x = w * .80 + enter * enter * 60, y = cut ? h - boss.H / 4.0 * size + 1 : h * .59 + 2.5 * Math.Sin(t * 1.5);
            Glow(x, y, h * .55, look.AirColor, .12 + .04 * Math.Sin(t * 1.5));
            if (small == null || smallSize != size) { small = Shrink(boss, size); smallSize = size; }
            Draw(small, x, y, 1 - enter, 2);
        }
        if (fade > 0 && before != null)
        {
            fade = still ? 0 : Math.Max(0, fade - dt * 3.2);
            for (int i = 0; i < px.Length; i++) px[i] = Mix(px[i], before[i], fade);
        }
    }

    void Air(int i)
    {
        double a = i * 61.7, x, y, f = .75;
        switch (look.Air)
        {
            case "stars": x = a * 3; y = (i * 37) % (h * .6); f = .35 + .45 * Math.Sin(t * 1.4 + i); break;
            case "snow": x = a * 3 + 5 * Math.Sin(t + i) - t * 7; y = t * (9 + i % 5 * 3) + i * 23; break;
            case "embers": x = a * 3 + 4 * Math.Sin(t * 1.3 + i); y = -t * (7 + i % 4 * 4) + i * 31; f = .45 + .4 * Math.Sin(t * 5 + i); break;
            case "ash": x = a * 3 + t * (4 + i % 3 * 2); y = i * 29 + 5 * Math.Sin(t * .7 + i) + t * 2; f = .5; if (i % 2 == 0) return; break;
            case "leaves": x = a * 3 + t * 9; y = i * 23 + t * 5 + 4 * Math.Sin(t * 1.7 + i); if (i % 3 != 0) return; break;
            case "bees": if (i > 9) return; x = w * (.5 + .5 * Math.Sin(t * .5 + i * 1.7)); y = h * (.42 + .3 * Math.Sin(t * 1.1 + i * 2.3)); break;
            case "spray": x = a * 3 - t * 5; y = h * .8 + 4 * Math.Sin(t * 1.5 + i); f = .5; break;
            default: x = a * 3 + 6 * Math.Sin(t * .5 + i); y = i * 29 - t * (2 + i % 3); f = .4 + .4 * Math.Sin(t * 1.8 + i); break;
        }
        int px0 = (int)(((x % w) + w) % w), py = (int)(((y % h) + h) % h);
        Tint(px0, py, look.AirColor, f);
        if (look.Air == "bees") { Tint(px0 + 1, py, 0x2A1A08, .9); Tint(px0 + 2, py, look.AirColor, .9); Tint(px0 + 1, py - 1, 0xFFFFFF, .6); }
        else if (look.Air == "leaves" || look.Air == "snow" && i % 4 == 0) Tint(px0 + 1, py, look.AirColor, f);
    }
}
