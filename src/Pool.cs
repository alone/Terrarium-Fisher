// The Aether: a pool of Shimmer in a rock basin under a sky of its own. Things that fall in come out as something else.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class Pool
{
    const int W = 140, H = 19, Middle = 100, Half = 14, Level = 246; // in blocks, except Level: how far down the picture the surface is
    public readonly BitmapSource Rock; readonly BitmapSource deep, light; readonly Frame[] stars; readonly Frame[][] pairs;

    // What the game's own Shimmer turns into what.
    static readonly int[] before = { 29, 109, 1326 }, after = { 5337, 5339, 5335 };

    public Pool(Art art)
    {
        Rock = Pictures.Of(Basin(art)); deep = Pictures.Of(Liquid(0x7A3FD8, 0xF090E8, 0x4C2AA8, 1, 255)); light = Pictures.Of(Liquid(0xFFFFFF, 0xFFE0FF, 0xC0A0FF, 2, 110));
        Sprite fairy = art.Sheet("NPC_677"); stars = Enumerable.Range(0, 5).Select(i => Art.Ready(Art.Cut(fairy, 66, i * 22, 22, 22))).ToArray();
        pairs = before.Select((id, i) => new[] { Art.Ready(art.Item(id)), Art.Ready(art.Item(after[i])) }).ToArray();
    }

    static double Floor(double x)
    {
        double d = Math.Abs(x + .5 - Middle);
        if (d < Half) return 15 + 4.6 * Math.Pow(1 - d / Half * (d / Half), .55);                                           // the basin
        double bank = x < Middle ? 14 - 1.2 * Math.Max(0, 1 - Math.Abs(d - Half - 3) / 4) : 14 - Math.Min(6, (d - Half) * .45); // its rim, and the wall of the cave on the right
        return x < Middle ? Math.Min(17, bank + Math.Max(0, d - Half - 7) * .5) : bank + .7 * Math.Sin(x * .9);
    }

    static Sprite Basin(Art art)
    {
        Sprite s = new Sprite { W = W * 16, H = H * 16, Pixels = new int[W * H * 256] }; Random r = new Random(8);
        Func<int, int, bool> solid = (x, y) => y >= Math.Round(Floor(x)) || y < 3.2 + 1.2 * Math.Sin(x * .31 + 1) + 1.1 * Math.Sin(x * .83 + 2) + Math.Max(0, 2.4 - Math.Abs((x + 5) % 17 - 8) * .8) - Math.Max(0, 2.5 - Math.Abs(x - Middle) * .22) + Math.Max(0, x - Middle - 16) * .4;
        Art.Blocks(s, art.Sheet("Tiles_1"), solid, W, H, 0, 0, r);
        // lit from below by the pool: pink close to it, deep violet further away
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++)
        {
            int at = y * s.W + x, q = s.Pixels[at]; if (q >> 24 == 0) continue; double dx = Math.Max(0, Math.Abs(x - Middle * 16) - Half * 12), dy = (y - Level) * (y < Level ? .9 : 1.6), b = Math.Max(0, 1 - Math.Sqrt(dx * dx + dy * dy) / 330); b = b * b * (3 - 2 * b);
            double red = .36 + .98 * b, green = .30 + .42 * b, blue = .56 + .86 * b; s.Pixels[at] = q & unchecked((int)0xFF000000) | (int)Math.Min(255, (q >> 16 & 255) * red) << 16 | (int)Math.Min(255, (q >> 8 & 255) * green) << 8 | (int)Math.Min(255, (q & 255) * blue);
        }
        return s;
    }

    // Slow swirls that repeat without a seam, in pixels as big as the game's.
    static Sprite Liquid(int a, int b, int c, int kind, int alpha)
    {
        const int w = 256, h = 80; Sprite s = new Sprite { W = w, H = h, Pixels = new int[w * h] }; double k = 2 * Math.PI / w;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int px = x & ~1, py = y & ~1; double u = px * k, v = py * .11, f = Math.Sin(v * 2.6 + 1.9 * Math.Sin(u * 2 + v * .6) + .8 * Math.Sin(u * 5 - v)) + .6 * Math.Sin(v * 4.3 - 1.5 * Math.Sin(u * 3 + 1) + u) + .4 * Math.Sin(u * 7 + v * 1.3 + 1.4 * Math.Sin(u * 2));
            f = (f + 2) / 4; f = Math.Round(f * 7) / 7; int m = Alpha(kind == 1 ? 255 : f > .72 ? (int)(alpha * Math.Min(1, (f - .72) * 6)) : 0, f < .5 ? Mix(c, a, f * 2) : Mix(a, b, f * 2 - 1), kind == 1 ? 1 - .5 * py / h : 1); s.Pixels[y * w + x] = m;
        }
        return s;
    }
    static int Mix(int a, int b, double f) { int r = 0; for (int s = 0; s <= 16; s += 8) { int x = a >> s & 255, y = b >> s & 255; r |= (int)(x + (y - x) * f) << s; } return r; }
    static int Alpha(int a, int c, double light) { double f = a / 255.0 * light; return a << 24 | (int)((c >> 16 & 255) * f) << 16 | (int)((c >> 8 & 255) * f) << 8 | (int)((c & 255) * f); }

    static double Ease(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }

    // middle: where the pool's centre goes. live: draws the creatures, once for real and once upside down in the pool.
    public void Draw(DrawingContext dc, Easel e, double t, double w, double middle, double ground, Action live)
    {
        double top = ground - 272, face = top + Level, left = middle - (Half + 1) * 16, wide = (Half * 2 + 2) * 16, bottom = ground + 32; e.Size = 1; e.Cx = e.Cy = 0;
        // the sky: soft clouds of colour and stars, a few of them bright
        e.Glow(middle + 60, top + 70, 330, 0xC048C8, .34); e.Glow(middle - 260 + 16 * Math.Sin(t * .1), top + 110, 300, 0x4858E0, .30); e.Glow(middle + 230, top + 150, 240, 0x38B8E0, .16); e.Glow(w * .2, top + 170, 320, 0x8038C0, .25);
        for (int i = 0; i < 90; i++) { double x = i * 197.3 % w, y = 44 + i * 61.7 % 190; e.Dot(x, y, i % 5 == 0 ? 3 : 2, i % 3 == 0 ? 0xFFC8F4 : i % 3 == 1 ? 0xBFE4FF : 0xFFFFFF, .3 + .4 * Math.Sin(t * (.8 + i % 4 * .3) + i * 1.9)); }
        for (int i = 0; i < 9; i++) { double f = Math.Max(0, Math.Sin(t * .9 + i * 2.4)); if (f > .1) e.Put(stars[i % 5], (i * 331.7 + 90) % w, 70 + i * 47 % 120, 0, .7 + .5 * f, .7 + .5 * f, f * .9); }

        // light rising from the water
        e.Glow(middle, face, 300, 0xF070E0, .34 + .05 * Math.Sin(t * .9));
        for (int i = 0; i < 6; i++) { double x = middle + (i - 2.5) * 62 + 12 * Math.Sin(t * .35 + i), a = .10 + .08 * Math.Sin(t * .7 + i * 1.7); dc.PushOpacity(Math.Max(0, a)); dc.PushTransform(new MatrixTransform(1, 0, .12 * Math.Sin(t * .25 + i), 1, x, face)); dc.DrawRectangle(ray, null, new Rect(-16, -170, 32, 170)); dc.Pop(); dc.Pop(); }

        // the water, with whatever flies above it mirrored in it
        dc.PushClip(new RectangleGeometry(new Rect(left, face, wide, bottom - face))); double slow = t * 9 % 256, quick = 256 - t * 16 % 256;
        for (double x = left - slow; x < left + wide; x += 256) dc.DrawImage(deep, new Rect(Math.Round(x), face, 256, 80));
        dc.PushOpacity(.30); dc.PushTransform(new MatrixTransform(1, 0, 0, -.8, 2 * Math.Sin(t * 1.3), face + .8 * face)); Place(e, middle, ground); live(); e.Size = 1; e.Cx = e.Cy = 0; dc.Pop(); dc.Pop();
        for (double x = left - quick; x < left + wide; x += 256) dc.DrawImage(light, new Rect(Math.Round(x), face + 4, 256, 80));
        dc.Pop();
        double state; int which; double hit = Falling(t, out which, out state);
        Brush foam = Easel.Solid(0xFFF0FF), under = Easel.Solid(0xFFB4F0);
        for (int i = 0; i < wide / 8; i++)
        {
            double x = left + i * 8, wave = 1.6 * Math.Sin(i * .55 + t * 2.1) + 1.1 * Math.Sin(i * .23 - t * 1.4), d = Math.Abs(x - middle) - hit * 190; if (hit > 0 && hit < 1) wave += 5 * (1 - hit) * Math.Exp(-d * d / 500);
            double y = Math.Round((face - wave) / 2) * 2; dc.DrawRectangle(foam, null, new Rect(x, y, 8, 2)); dc.PushOpacity(.6); dc.DrawRectangle(under, null, new Rect(x, y + 2, 8, Math.Max(2, face + 4 - y))); dc.Pop();
        }

        dc.DrawImage(Rock, new Rect(middle - Middle * 16, top, W * 16, H * 16));

        // sparks drifting up out of the pool, fading as they go
        for (int i = 0; i < 46; i++) { double life = (t * (.10 + i % 5 * .018) + i * .381) % 1, x = middle + (i * 71.3 % 380 - 190) * (1 - .25 * life) + 10 * Math.Sin(t * .8 + i), y = face - 4 - life * (90 + i % 4 * 34); e.Dot(x, y, i % 4 == 0 ? 3 : 2, i % 3 == 0 ? 0xFFFFFF : i % 3 == 1 ? 0xFF9CE8 : 0x9CD8FF, Math.Sin(life * Math.PI) * (.6 + .35 * Math.Sin(t * 4 + i))); }
        Trade(e, t, middle, face); Place(e, middle, ground); live();
    }
    static void Place(Easel e, double middle, double ground) { e.Size = 1; e.Cx = middle; e.Cy = Math.Round((44 + ground) / 2); e.Ground = ground - e.Cy; }

    static readonly Brush ray = Ray(); static Brush Ray() { LinearGradientBrush b = new LinearGradientBrush(Color.FromArgb(0, 0xFF, 0xB8, 0xF4), Color.FromArgb(0xFF, 0xFF, 0xB8, 0xF4), 90); b.Freeze(); return b; }

    // Every nine seconds something falls in. Returns how far the ripple has spread, 0 to 1; state is the time since it was dropped.
    double Falling(double t, out int which, out double state) { state = (t + 7.5) % 9; which = (int)((t + 7.5) / 9) % pairs.Length; return Math.Max(0, Math.Min(1, (state - .75) / 1.3)); }

    void Trade(Easel e, double t, double middle, double face)
    {
        double s; int which; Falling(t, out which, out s); Frame old = pairs[which][0], now = pairs[which][1];
        if (s < .95) { double y = face - 150 + 150 * (s / .75) * (s / .75); e.Put(old, middle, Math.Min(face + 22, y), s * 50, 1, 1, Math.Min(1, s * 8) * (s > .75 ? 1 - (s - .75) / .2 : 1)); }
        if (s > .75 && s < 1.5) { double f = (s - .75) / .75; for (int i = 0; i < 12; i++) { double a = (i - 5.5) / 5.5; e.Dot(middle + a * 46 * f, face - 4 - (46 - 26 * Math.Abs(a)) * 4 * f * (1 - f), 3, i % 2 == 0 ? 0xFFFFFF : 0xFFA8F0, 1 - f); } }
        if (s > 1.9 && s < 7)
        {
            double rise = Ease((s - 1.9) / 1.6), gone = Math.Min(1, (7 - s) / .7), y = face + 14 - 62 * rise + 3 * Math.Sin(t * 2), show = Math.Min(1, (s - 1.9) / .6) * gone;
            e.Glow(middle, y, 46, 0xFFB0F4, .75 * show); for (int i = 0; i < 3; i++) { double a = t * 1.6 + i * 2.09; e.Put(stars[(int)(t * 8 + i) % 5], middle + 30 * Math.Cos(a), y + 13 * Math.Sin(a), 0, .6, .6, .85 * show); }
            e.Put(now, middle, y, 0, 1, 1, show);
        }
    }
}
