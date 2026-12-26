// The pond at the top of the Fishing tab.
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
    class Jumper { public Sprite Sprite; public double X, Y, Vx, Vy, Age, Wait; public bool Out; }
    class Ripple { public double X, Age; }
    readonly List<Jumper> jumpers = new List<Jumper>(); readonly List<Ripple> ripples = new List<Ripple>(); double nextJump = 3;
    public Sprite[] Shoal = new Sprite[0]; // fish that now and then leap in the background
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
    void Add(uint color, double spread, double up) { Add(color, spread, up, bobX); }
    void Add(uint color, double spread, double up, double at)
    {
        if (still) return;
        particles.Add(new Particle { X = at, Y = surface, Vx = (rng.NextDouble() - .5) * 2 * spread, Vy = -(.4 + .6 * rng.NextDouble()) * up, Life = 1, Color = unchecked((int)color) });
    }

    int Light(int day, int dark, int red) { return Mix(Mix(day, dark, night), red, blood * night); }
    int Wave(double x) { return surface + (int)Math.Round(Math.Sin(x * .09 + t * 1.3) * .9 + Math.Sin(x * .031 - t * .8) * 1.2); }

    protected override void Resized() { surface = h * 58 / 100; }

    protected override void Paint(double dt)
    {
        double ease = still ? 1 : Math.Min(1, dt * 1.5);
        night += ((nightTarget ? 1 : 0) - night) * ease; blood += ((bloodTarget ? 1 : 0) - blood) * ease;

        Scenery(); Leaping(dt); Move(dt); Line();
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

    // Every few seconds a fish, sometimes two, clears the water. They keep away from the headline and the bobber.
    void Leaping(double dt)
    {
        if (still) return;
        if ((nextJump -= dt) <= 0 && Shoal.Length > 0)
        {
            nextJump = 4 + rng.NextDouble() * 7; double x = w * (rng.Next(4) == 0 ? .83 + rng.NextDouble() * .1 : .42 + rng.NextDouble() * .2); int way = rng.Next(2) * 2 - 1;
            for (int i = 0; i < (rng.Next(4) == 0 ? 2 : 1); i++) jumpers.Add(new Jumper { Sprite = Shoal[rng.Next(Shoal.Length)], X = x - way * i * 9, Y = surface + 9, Vx = way * (13 + rng.NextDouble() * 10), Vy = -Math.Sqrt(2 * 95 * (20 + rng.NextDouble() * 9)), Wait = i * .28 });
        }
        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            Ripple r = ripples[i]; r.Age += dt; if (r.Age > 1.1) { ripples.RemoveAt(i); continue; }
            for (int side = -1; side <= 1; side += 2) for (int k = 0; k < 4; k++) { int x = (int)(r.X + side * (3 + r.Age * 15 + k)); Tint(x, Wave(x) + 1, 0xE8F8FF, .8 * (1 - r.Age / 1.1)); }
        }
        for (int i = jumpers.Count - 1; i >= 0; i--)
        {
            Jumper j = jumpers[i]; if ((j.Wait -= dt) > 0) continue; j.Vy += 95 * dt; j.X += j.Vx * dt; j.Y += j.Vy * dt;
            bool up = j.Y < surface - 2; if (up != j.Out) { j.Out = up; ripples.Add(new Ripple { X = j.X }); for (int k = 0; k < 9; k++) Add(0xFFD5F1FF, 15, up ? 34 : 42, j.X); }
            if (j.Vy > 0 && j.Y > surface + 14) { jumpers.RemoveAt(i); continue; } Fly(j);
        }
    }

    // Item pictures of fish point up and to the right. This turns one the way it's going, and shows only what is above the water.
    void Fly(Jumper j)
    {
        int way = j.Vx < 0 ? -1 : 1; double a = Math.Atan2(j.Vy, Math.Abs(j.Vx)) + Math.PI / 4, c = Math.Cos(a), s = Math.Sin(a); Sprite f = j.Sprite; int mist = Light(0x6FB2DC, 0x2E3D78, 0x7A2F48);
        for (int y = -13; y <= 13; y++)
            for (int x = -13; x <= 13; x++)
            {
                int px = (int)(j.X + x * way), py = (int)(j.Y + y); if (py >= Wave(px)) continue;
                int u = (int)Math.Floor((x * c + y * s) + f.W / 4.0) * 2, v = (int)Math.Floor((-x * s + y * c) + f.H / 4.0) * 2; if (u < 0 || v < 0 || u >= f.W || v >= f.H) continue;
                int q = f.Pixels[v * f.W + u]; if ((q >> 24 & 255) > 127) Set(px, py, Mix(q, mist, .22 + .25 * night));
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
