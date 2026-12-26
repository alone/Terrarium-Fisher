// The top of the Bosses tab: the place each boss is fought, with the boss alive in it.
// Everything is drawn from the installed game's own pictures and moved here, a little like in the real fight.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Draws frames turned, mirrored and faded around a middle point.
public class Easel
{
    public DrawingContext Dc; public double Size = 1, Cx, Cy, Ground; // Ground: how far below the middle the ground is
    static readonly Dictionary<int, Brush> glows = new Dictionary<int, Brush>(), solids = new Dictionary<int, Brush>();

    public void Put(Frame f, double x, double y, double turn = 0, double sx = 1, double sy = 1, double alpha = 1, double ox = .5, double oy = .5)
    {
        if (alpha <= .01) return;
        double a = turn * Math.PI / 180, c = Math.Cos(a) * Size, s = Math.Sin(a) * Size;
        Dc.PushTransform(new MatrixTransform(c * sx, s * sx, -s * sy, c * sy, Cx + x * Size, Cy + y * Size)); if (alpha < 1) Dc.PushOpacity(alpha);
        Dc.DrawImage(f.Image, new Rect(-f.W * ox, -f.H * oy, f.W, f.H));
        if (alpha < 1) Dc.Pop(); Dc.Pop();
    }

    public void Glow(double x, double y, double r, int color, double alpha)
    {
        Brush b; if (!glows.TryGetValue(color, out b))
        {
            Color c = Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color), none = c; none.A = 0;
            glows[color] = b = new RadialGradientBrush(c, none); b.Freeze();
        }
        Dc.PushOpacity(Math.Max(0, Math.Min(1, alpha))); Dc.DrawEllipse(b, null, new Point(Cx + x * Size, Cy + y * Size), r * Size, r * Size); Dc.Pop();
    }

    public static Brush Solid(int color) { Brush b; if (!solids.TryGetValue(color, out b)) { solids[color] = b = new SolidColorBrush(Color.FromRgb((byte)(color >> 16), (byte)(color >> 8), (byte)color)); b.Freeze(); } return b; }
    public void Dot(double x, double y, double size, int color, double alpha)
    {
        if (alpha <= .02) return;
        Dc.PushOpacity(Math.Min(1, alpha)); Dc.DrawRectangle(Solid(color), null, new Rect(Math.Round(Cx + x * Size), Math.Round(Cy + y * Size), size, size)); Dc.Pop();
    }

    // A chain of small pictures between two points.
    public void Chain(Frame link, double x0, double y0, double x1, double y1, double sag = 0)
    {
        double dx = x1 - x0, dy = y1 - y0, length = Math.Sqrt(dx * dx + dy * dy); int n = Math.Max(1, (int)Math.Ceiling(length / (link.H - 2)));
        for (int i = 0; i < n; i++)
        {
            double a = (i + .5) / n, x = x0 + dx * a, y = y0 + dy * a + sag * 4 * a * (1 - a);
            Put(link, x, y, Math.Atan2(dy + sag * 4 * (1 - 2 * a), dx) * 180 / Math.PI + 90);
        }
    }

    // Two bones and an elbow that finds its own place. Returns the forearm's direction.
    public double Arm(Frame bone, double x0, double y0, double x1, double y1, double length, int bend)
    {
        double dx = x1 - x0, dy = y1 - y0, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), half = d / 2, up = Math.Sqrt(Math.Max(0, length * length - half * half));
        double ex = x0 + dx / 2 - dy / d * up * bend, ey = y0 + dy / 2 + dx / d * up * bend;
        double a = Math.Atan2(ey - y0, ex - x0) * 180 / Math.PI - 90, b = Math.Atan2(y1 - ey, x1 - ex) * 180 / Math.PI - 90;
        Put(bone, x0, y0, a, 1, 1, 1, .5, .06); Put(bone, ex, ey, b, 1, 1, 1, .5, .06); return b;
    }
}

// One boss: its frames, and how it moves at a given moment.
public class Fighter
{
    public double Size = 1, Travel; public bool Smooth, Under; // Under: goes behind the ground, as burrowing worms do
    public Dictionary<string, Frame[]> F = new Dictionary<string, Frame[]>(); public Action<Easel, double> Draw = delegate { };

    static double Sin(double t) { return Math.Sin(t); }
    static double Ease(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
    static double Bump(double x, double from, double to) { return x <= from || x >= to ? 0 : Math.Sin((x - from) / (to - from) * Math.PI); }
    static int At(double t, double speed, int n) { return (int)(t * speed) % n; }

    public static Fighter Load(string boss, Art art, Sprite icon)
    {
        Fighter a = new Fighter(); Action<string, string, int, int, int> cut = (name, file, rows, columns, tint) => a.F[name] = art.Frames(file, rows, a.Size, columns, tint);
        Action<string, string, int> get = (name, file, rows) => cut(name, file, rows, 1, 0xFFFFFF); Dictionary<string, Frame[]> f = a.F;
        switch (boss)
        {
            case "King Slime":
                a.Size = 1.1; get("body", "NPC_50", 6); get("crown", "Extra_39", 1); get("ninja", "Ninja", 1); cut("small", "NPC_1", 2, 1, 0x7FB0FF);
                a.Draw = (e, t) => { Hopper(e, t, f["body"], f["crown"][0], f["ninja"][0], .72, f["small"]); }; break;

            case "Queen Slime":
                a.Size = 1.05; f["body"] = art.Sprites("NPC_657", 16, 2).Select(s => Art.Ready(Pictures.Pink(s))).ToArray(); get("crown", "Extra_177", 1); get("gem", "Extra_186", 1); get("wing", "Extra_185", 4); cut("small", "NPC_1", 2, 1, 0xF7A3E4);
                a.Draw = (e, t) =>
                {
                    double c = t % 17;
                    if (c < 9) { Hopper(e, c, f["body"].Take(6).ToArray(), f["crown"][0], f["gem"][0], .85, f["small"]); return; }
                    // then she grows wings
                    double p = c - 9, up = Ease(p / 1.2) * (1 - Ease((p - 6.8) / 1.2)), x = 46 * Sin(p * .8) * up, y = e.Ground - 61 - up * (e.Ground - 40) + 9 * Sin(p * 3.2) * up; Frame wing = f["wing"][At(t, 9, 4)];
                    e.Glow(x, y, 150, 0xF7A3E4, .3 * up);
                    e.Put(wing, x - 48, y - 6, 0, .85, .85, up, 1, .43); e.Put(wing, x + 48, y - 6, 0, -.85, .85, up, 1, .43);
                    e.Put(f["gem"][0], x, y + 6, t * 40); Frame body = f["body"][At(t, 8, 4)]; e.Put(body, x, y, 6 * Sin(p * .8), 1, 1, .85); e.Put(f["crown"][0], x, y - 61 + body.Top + 2, 6 * Sin(p * .8), 1, 1, 1, .5, .8);
                }; break;

            case "Eye of Cthulhu":
                a.Size = 1.05; get("body", "NPC_4", 6); get("servant", "NPC_5", 2);
                a.Draw = (e, t) =>
                {
                    double c = t % 16; bool open = c > 8; double x = 30 * Sin(t * .7), y = 12 * Sin(t * 1.3) - 4, turn = 62 + 12 * Sin(t * .7);
                    if (c > 7 && c < 9) turn += Ease((c - 7) / 2) * 720;            // spins as it changes
                    double dash = (c % 4 > 2.4 && (c < 7 || c > 9)) ? Bump(c % 4, 2.4, 3.7) : 0; if (dash > 0) { x -= dash * 150; y += dash * 34; }
                    for (int i = 3; i > 0 && dash > 0; i--) e.Put(f["body"][(open ? 3 : 0) + At(t, 7, 3)], x + i * 20 * dash, y - i * 5 * dash, turn, 1, 1, .12 * (4 - i), .5, .62);
                    e.Put(f["body"][(open ? 3 : 0) + At(t, 7, 3)], x, y, turn, 1, 1, 1, .5, .62);
                    if (!open) for (int i = 0; i < 3; i++) { double b = t * 1.1 + i * 2.1; e.Put(f["servant"][At(t + i, 7, 2)], x - 40 + 120 * Math.Cos(b), y + 70 * Sin(b), b * 180 / Math.PI + 60 + 40 * Sin(t)); }
                }; break;

            case "Eater of Worlds":
                a.Size = 1; a.Under = true; get("head", "NPC_13", 1); get("body", "NPC_14", 1); get("tail", "NPC_15", 1);
                a.Draw = (e, t) => Worm(e, t * .62, 215, 118, 24, 40, f["head"], f["body"], f["tail"], t); break;

            case "The Destroyer":
                a.Size = .95; a.Under = true; get("head", "NPC_134", 1); get("body", "NPC_135", 2); get("tail", "NPC_136", 1); get("probe", "NPC_139", 1); cut("glow", "Extra_89", 1, 1, 0xFF5A4A);
                a.Draw = (e, t) =>
                {
                    Worm(e, t * .5, 235, 122, 24, 42, f["head"], f["body"], f["tail"], t);
                    for (int i = 0; i < 3; i++) { double b = t * .8 + i * 2.1, x = -90 + 90 * Math.Cos(b) + i * 60, y = -78 + 24 * Sin(b * 1.7); e.Put(f["probe"][0], x, y, 14 * Sin(b)); if ((t + i * .9) % 2.7 < .5) { double s = (t + i * .9) % 2.7 / .5; e.Put(f["glow"][0], x - 20 - s * 150, y + s * 60, 70, .5, .9, 1 - s * .6); } }
                }; break;

            case "Brain of Cthulhu":
                a.Size = 1; get("body", "NPC_266", 8); get("creeper", "NPC_267", 1);
                a.Draw = (e, t) =>
                {
                    double c = t % 14; bool open = c > 7; double jump = open ? (c - 7) % 2.33 : 9, show = open ? Math.Min(1, Math.Min(jump * 4, (2.33 - jump) * 4)) : Math.Min(1, c * 3); int spot = open ? (int)((c - 7) / 2.33) : 1;
                    double x = open ? new[] { -90, 70, -10 }[Math.Min(2, spot)] : 22 * Sin(t * .8), y = (open ? new[] { -10, 6, -16 }[Math.Min(2, spot)] : 0) + 8 * Sin(t * 1.6);
                    if (!open) for (int i = 0; i < 9; i++) { double b = t * .9 + i * .698, r = 128 + 20 * Sin(t * 1.4 + i * 2); if (Sin(b) < 0) e.Put(f["creeper"][0], x + r * Math.Cos(b), y + r * .55 * Sin(b), 20 * Sin(t * 3 + i)); }
                    e.Put(f["body"][(open ? 4 : 0) + At(t, 7, 4)], x, y, 0, 1, 1, show);
                    if (!open) for (int i = 0; i < 9; i++) { double b = t * .9 + i * .698, r = 128 + 20 * Sin(t * 1.4 + i * 2); if (Sin(b) >= 0) e.Put(f["creeper"][0], x + r * Math.Cos(b), y + r * .55 * Sin(b), 20 * Sin(t * 3 + i)); }
                }; break;

            case "Queen Bee":
                a.Size = 1.1; get("body", "NPC_222", 12); get("bee", "NPC_210", 4);
                a.Draw = (e, t) =>
                {
                    double c = t % 9; bool dash = c > 5.4 && c < 8.4; double d = (c - 5.4) / 3, x = 26 * Sin(t * .9), y = 10 * Sin(t * 2.1);
                    if (dash) { x = d < .5 ? 60 - 230 * Ease(d * 2) : -170 + 200 * Ease(d * 2 - 1); y = 16; }
                    e.Put(f["body"][dash ? At(t, 18, 4) : 4 + At(t, 18, 8)], x, y, dash ? 0 : 4 * Sin(t * .9), dash && d >= .5 ? -1 : 1);
                    for (int i = 0; i < 7; i++) { double b = t * (.7 + i * .07) + i * 1.9, v = Math.Cos(b); e.Put(f["bee"][At(t + i, 20, 4)], -20 + 170 * Sin(b), 74 * Sin(b * 1.9 + i) - 6, 0, v > 0 ? -1.4 : 1.4, 1.4); }
                }; break;

            case "Skeletron":
                a.Size = .95; f["head"] = art.Frames("NPC_35", 2, a.Size); f["hand"] = art.Frames("NPC_36", 2, a.Size); get("bone", "Arm_Bone", 1);
                a.Draw = (e, t) =>
                {
                    double c = t % 12; bool spin = c > 9.4; double x = 18 * Sin(t * .8), y = -34 + 7 * Sin(t * 1.5); if (spin) x -= Bump(c, 9.4, 12) * 90;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        double slap = Bump((t + (s > 0 ? 2.2 : 0)) % 4.4, 0, 1.3), hx = x + s * (142 - slap * 110) + 8 * Sin(t * 1.1 + s), hy = y + 74 + slap * 34 + 10 * Sin(t * 1.7 + s);
                        double dir = e.Arm(f["bone"][0], x + s * 26, y + 22, hx, hy, 80, -s); e.Put(f["hand"][0], hx, hy, dir * .5 + s * -14, s < 0 ? 1 : -1, 1, 1, .5, .16);
                    }
                    e.Put(f["head"][0], x, y, spin ? (c - 9.4) * 560 : 7 * Sin(t * .8));
                }; break;

            case "Deerclops":
                a.Size = 1; cut("body", "NPC_668", 5, 5, 0xFFFFFF); a.Travel = 34;
                a.Draw = (e, t) =>
                {
                    // sheet: down each column. The first dozen are steps, the last ones a roar at the viewer.
                    double c = t % 11; bool roar = c > 8; int step = 2 + At(t, 9, 10); Frame body = f["body"][roar ? (c < 8.3 || c > 10.7 ? 20 : c < 8.6 ? 21 : 23 + At(t, 8, 2)) : step];
                    e.Put(body, 0, e.Ground + 3, 0, -1, 1, 1, .5, 1);
                }; break;

            case "Wall of Flesh":
                a.Size = .82; a.Travel = 60; get("wall", "WallOfFlesh", 3); get("mouth", "NPC_113", 2); get("eye", "NPC_114", 2); get("hungry", "NPC_115", 3); get("chain", "Chain12", 1); cut("laser", "Extra_89", 1, 1, 0xD070FF);
                a.Draw = (e, t) =>
                {
                    double x = 96 + 10 * Sin(t * .9), top = -e.Cy / e.Size; Frame wall = f["wall"][At(t, 5, 3)];
                    for (double y = top; y < e.Ground + 40; y += wall.H) for (int k = 0; k < 3; k++) e.Put(wall, x + 40 + k * 104, y, 0, 1, 1, 1, .25, 0);
                    double high = e.Ground - top, y1 = top + high * .27, y2 = top + high * .55, y3 = top + high * .83;
                    for (int i = 0; i < 6; i++)
                    {
                        double b = t * 1.2 + i * 1.7, hx = x - 120 - (i % 3) * 34 + 22 * Sin(b), hy = top + high * (.13 + i * .15) + 12 * Sin(b * 1.4); e.Chain(f["chain"][0], x + 10, top + high * (.15 + i * .145), hx + 14, hy, 8);
                        e.Put(f["hungry"][At(t + i * .3, 7, 3)], hx, hy, 12 * Sin(b));
                    }
                    double bite = t % 2.6; e.Put(f["eye"][At(t, 3, 2)], x, y1, 9 * Sin(t * .8)); e.Put(f["mouth"][bite < .5 ? 1 : 0], x - 6, y2, 4 * Sin(t)); e.Put(f["eye"][At(t + .3, 3, 2)], x, y3, -9 * Sin(t * .8 + 1));
                    for (int i = 0; i < 2; i++) { double s = (t * .9 + i * .5) % 1; double y = i == 0 ? y1 : y3; e.Put(f["laser"][0], x - 70 - s * 330, y + s * (i == 0 ? 60 : -40), 90 - (i == 0 ? 10 : -7), .6, 1, s < .75 ? .9 : (1 - s) * 3.6); }
                }; break;

            case "The Twins":
                a.Size = .82; get("red", "NPC_125", 6); get("green", "NPC_126", 6); get("chain", "Chain12", 1); cut("laser", "Extra_89", 1, 1, 0xFF5A4A);
                a.Draw = (e, t) =>
                {
                    double c = t % 18; bool metal = c > 9; double x1 = 66 + 34 * Sin(t * .9), y1 = -58 + 16 * Sin(t * 1.6), x2 = -58 + 40 * Math.Cos(t * .8), y2 = 44 + 14 * Sin(t * 1.4 + 1), change = c > 8 && c < 10 ? Ease((c - 8) / 2) * 720 : 0, dash = metal ? Bump(c % 3, .8, 2.2) : 0; x2 -= dash * 110;
                    if (!metal) e.Chain(f["chain"][0], x1, y1, x2, y2, 26); int k = (metal ? 3 : 0) + At(t, 7, 3); double a1 = 66 + 8 * Sin(t * .7), a2 = 84 + 8 * Sin(t);
                    if (metal) for (int i = 0; i < 9; i++) { double s = (t * 1.6 + i / 9.0) % 1; e.Glow(x2 - 74 - s * 105, y2 + 6 * Sin(i * 2 + t * 5) * s, 11 + s * 19, 0x8CFF4A, .75 * (1 - s)); }
                    double shot = t * (metal ? 1.9 : .9) % 1; e.Put(f["laser"][0], x1 - 62 - shot * 300, y1 + 26 + shot * 125, 66, .8, 1.1, 1 - shot * shot);
                    e.Put(f["green"][k], x2, y2, a2 + change, 1, 1, 1, .5, .55); e.Put(f["red"][k], x1, y1, a1 + change, 1, 1, 1, .5, .55);
                }; break;

            case "Skeletron Prime":
                a.Size = .92; get("head", "NPC_127", 6); get("cannon", "NPC_128", 1); get("saw", "NPC_129", 2); get("vice", "NPC_130", 2); get("laser", "NPC_131", 1); get("bone", "Arm_Bone_2", 1); cut("beam", "Extra_89", 1, 1, 0xFF5A4A);
                a.Draw = (e, t) =>
                {
                    double c = t % 11; bool spin = c > 8.4; double x = 14 * Sin(t * .8) - Bump(c, 8.4, 11) * 80, y = -30 + 6 * Sin(t * 1.4), jab = Bump(t % 3, 0, .9), snap = Bump((t + 1.5) % 3, 0, .9);
                    Action<string, int, double, double, int, double> arm = (hand, k, hx, hy, bend, aim) => { double dir = e.Arm(f["bone"][0], x + Math.Sign(hx) * 24, y + 12, x + hx, y + hy, 88, bend); e.Put(f[hand][k], x + hx, y + hy, aim + dir * .12, 1, 1, 1, .5, .2); };
                    arm("laser", 0, 140 + 6 * Sin(t * 1.2), -34 + 8 * Sin(t), -1, 62); arm("cannon", 0, -140 + 6 * Sin(t * 1.1), -30 + 8 * Sin(t * 1.3), 1, 72);
                    arm("vice", At(t, 5, 2), 104 - snap * 92, 88 + snap * 18, 1, 14); arm("saw", At(t, 16, 2), -98 - jab * 44, 80 + jab * 18, -1, 28 + jab * 26);
                    double shot = t * .8 % 1; e.Put(f["beam"][0], x + 74 - shot * 330, y + 4 + shot * 150, 65, .8, 1.1, 1 - shot);
                    e.Put(f["head"][spin ? 2 : c % 3 > 2.2 ? 1 : 0], x, y, spin ? (c - 8.4) * 640 : 5 * Sin(t * .8));
                }; break;

            case "Plantera":
                a.Size = 1.08; get("body", "NPC_262", 8); get("hook", "NPC_263", 4); get("bite", "NPC_264", 4); get("vine", "Chain26", 1); get("stem", "Chain27", 1); get("seed", "Projectile_275", 2);
                a.Draw = (e, t) =>
                {
                    double c = t % 18; bool open = c > 9; double x = 30 * Sin(t * .7), y = 14 * Sin(t * 1.1), turn = -84 + 10 * Sin(t * .7), top = -(e.Cy - 44) / e.Size;
                    double[] hx = { -150, 175, 120 }, hy = { top + 22, top + 40, e.Ground - 8 };
                    for (int i = 0; i < 3; i++) { double px = hx[i] + 18 * Math.Floor(Sin(t * .4 + i) * 1.5), py = hy[i]; e.Chain(f["vine"][0], x, y, px, py, 10 * Sin(t * 1.5 + i)); e.Put(f["hook"][At(t + i, 5, 4)], px, py, Math.Atan2(y - py, x - px) * 180 / Math.PI - 90); }
                    if (open) for (int i = 0; i < 7; i++) { double b = Math.PI * (.62 + i * .13) + .12 * Sin(t * 2 + i), r = 104 + 12 * Sin(t * 2.6 + i * 1.3), bx = x + r * Math.Cos(b), by = y + r * .82 * Sin(b); e.Chain(f["stem"][0], x, y, bx, by, 6); e.Put(f["bite"][At(t + i * .2, 9, 4)], bx, by, b * 180 / Math.PI - 180); }
                    e.Put(f["body"][(open ? 4 : 0) + At(t, 7, 4)], x, y, turn, 1, 1, 1, .5, .45);
                    if (!open) for (int i = 0; i < 2; i++) { double s = (t * .8 + i * .5) % 1; e.Put(f["seed"][At(t, 8, 2)], x - 70 - s * 260, y + 8 + (i - .5) * 70 * s, -90, 1, 1, 1 - s * s); }
                }; break;

            case "Golem":
                a.Size = .92; get("body", "NPC_245", 7); get("head", "NPC_246", 6); get("left", "NPC_247", 1); get("right", "NPC_248", 1); get("chain", "Chain21", 1); get("fire", "Projectile_258", 1);
                a.Draw = (e, t) =>
                {
                    double c = t % 8, hop = c > 6.2 ? Bump(c, 6.4, 7.6) : 0, y = e.Ground + 3 - hop * 46, squat = c > 6 && c < 6.4 || c > 7.6 && c < 7.9 ? 5 : 0; int k = hop > 0 ? 3 : squat > 0 ? 2 : 0;
                    double pl = Bump(t % 3.2, 0, 1.1), pr = Bump((t + 1.6) % 3.2, 0, 1.1); double sy = y - 92 + squat;
                    e.Put(f["body"][k], 0, y, 0, 1, 1, 1, .5, 1);
                    if (pl > 0) e.Chain(f["chain"][0], -66, sy, -78 - pl * 165, sy + pl * 18); if (pr > 0) e.Chain(f["chain"][0], 66, sy, 78 + pr * 70, sy - pr * 12);
                    e.Put(f["left"][0], -78 - pl * 165, sy + pl * 18); e.Put(f["right"][0], 78 + pr * 70, sy - pr * 12);
                    bool spit = t % 2.4 < .5; e.Put(f["head"][spit ? 1 : 0], 0, y - 150 + squat * 1.4 + 1.5 * Sin(t * 2), 0, 1, 1, 1, .5, .5);
                    double s = t % 2.4 / 1.5; if (s < 1) { double fx = -14 - s * 250, fy = y - 128 + s * s * 110; e.Glow(fx, fy, 34, 0xFF9A3C, .6); e.Put(f["fire"][0], fx, fy, t * 500); }
                }; break;

            case "Duke Fishron":
                a.Size = 1.05; get("body", "NPC_370", 8); get("bubble", "NPC_371", 2); get("shark", "NPC_372", 4);
                a.Draw = (e, t) =>
                {
                    double c = t % 8; bool dash = c > 5; double d = (c - 5) / 3, x = 24 * Sin(t * .8), y = -8 + 14 * Sin(t * 1.4), turn = -5 * Math.Cos(t * 1.4); int face = -1;
                    if (dash) { x = d < .5 ? 40 - 250 * Ease(d * 2) : -210 + 230 * Ease(d * 2 - 1); y = 24 * Sin(d * Math.PI * 2); face = d < .5 ? -1 : 1; turn = 0; }
                    Frame body = f["body"][dash ? 6 + At(t, 9, 2) : At(t, 9, 6)];
                    for (int i = 4; i > 0 && dash; i--) e.Put(body, x + -face * i * 20, y, turn, face, 1, .1 * (5 - i));
                    for (int i = 0; i < 5; i++) { double s = (t * .22 + i * .2) % 1; e.Put(f["bubble"][0], -190 + i * 85 + 14 * Sin(t * 1.3 + i), e.Ground - s * (e.Ground + 120), 0, .55 + i % 3 * .15, .55 + i % 3 * .15, s < .1 ? s * 10 : (1 - s) * 1.6); }
                    e.Put(body, x, y, turn, face); double leap = t % 5 / 2.2; if (leap < 1) { double lx = 200 - leap * 420, ly = e.Ground + 30 - 180 * Math.Sin(leap * Math.PI); e.Put(f["shark"][At(t, 9, 4)], lx, ly, -40 + 80 * (1 - leap) - 0, 1, 1, .95); }
                }; break;

            case "Empress of Light":
                a.Size = 1.2; get("body", "NPC_636", 2); get("arm1", "Extra_158", 7); get("arm2", "Extra_160", 7); get("hem", "Extra_187", 8); get("spark", "Extra_57", 1);
                for (int i = 0; i < 6; i++) { cut("wing" + i, "Extra_157", 11, 1, Rainbow(i / 6.0)); }
                a.Draw = (e, t) =>
                {
                    double x = 26 * Sin(t * .6), y = -6 + 9 * Sin(t * 1.5); int k = At(t, 11, 11); double hue = t * .9 % 6; int h = (int)hue;
                    e.Glow(x, y, 170, 0xFFD0FA, .34); for (int i = 0; i < 8; i++) { double b = t * .8 + i * Math.PI / 4, r = 134 + 12 * Sin(t * 2); e.Glow(x + r * Math.Cos(b), y + r * .8 * Sin(b), 17, Rainbow((i / 8.0 + t * .1) % 1), .75); e.Put(f["spark"][0], x + r * Math.Cos(b), y + r * .8 * Sin(b), b * 60, .45, .45); }
                    e.Put(f["wing" + h][k], x, y - 8, 0, 1.55, 1.55); e.Put(f["wing" + (h + 1) % 6][k], x, y - 8, 0, 1.55, 1.55, hue - h);
                    e.Put(f["hem"][At(t, 9, 8)], x, y); e.Put(f["body"][0], x, y); int pose = t % 7 < 4.5 ? 0 : t % 7 < 5 ? 2 : 6; e.Put(f["arm1"][pose], x, y); e.Put(f["arm2"][pose], x, y);
                }; break;

            case "Lunatic Cultist":
                a.Size = 1.5; get("body", "NPC_439", 16); get("ring", "Projectile_490", 1); get("mark", "Extra_32", 1); get("clone", "NPC_440", 16);
                for (int i = 454; i < 460; i++) get("dragon" + i, "NPC_" + i, i == 454 ? 3 : 1);
                a.Draw = (e, t) =>
                {
                    double c = t % 14; bool ritual = c > 7; double y = -10 + 6 * Sin(t * 1.6), show = Ease((c - 7) / .7) * (1 - Ease((c - 13.3) / .7));
                    if (ritual)
                    {
                        e.Glow(0, y, 120, 0x7FB4FF, .35 * show); e.Put(f["ring"][0], 0, y, t * 30, .48, .48, show); e.Put(f["mark"][0], 0, y, -t * 46, 1.2, 1.2, .8 * show);
                        for (int i = 0; i < 5; i++) { double b = t * .5 + i * Math.PI * 2 / 5; e.Put(f["clone"][10 + At(t + i, 7, 3)], 98 * Math.Cos(b), y + 72 * Sin(b), 0, 1, 1, show * .9); }
                    }
                    else { double u = t * .75; for (int i = 11; i >= 0; i--) { double b = u - i * .135, px = 165 * Math.Cos(b), py = -4 + 62 * Sin(2 * b), dx = -165 * Sin(b), dy = 124 * Math.Cos(2 * b); string part = i == 0 ? "dragon454" : i == 11 ? "dragon459" : i == 1 || i == 6 ? "dragon455" : "dragon456"; e.Put(f[part][0], px, py, Math.Atan2(dy, dx) * 180 / Math.PI + 90, .62, .62, Math.Min(1, Math.Min(c * 1.5, (7 - c) * 1.5)) * .95); } }
                    e.Put(f["body"][ritual ? 10 + At(t, 7, 3) : 4 + At(t, 7, 3)], 0, y, 0, 1.15, 1.15);
                }; break;

            case "Moon Lord":
                a.Size = .43; a.Smooth = true; get("chest", "Extra_13", 1); get("upper", "Extra_14", 1); get("fore", "Extra_15", 1); get("ring", "Extra_16", 1); get("core", "NPC_398", 5); f["head"] = art.Sprites("NPC_396", 3, 3).Select(s => Art.Ready(s, a.Size)).ToArray(); get("hand", "NPC_397", 4); get("eye", "Extra_17", 1); get("pupil", "Extra_19", 1); get("true", "NPC_400", 4);
                a.Draw = (e, t) =>
                {
                    double sway = 10 * Sin(t * .7), y = 128 + 7 * Sin(t * 1.1), hx = sway * 1.4, hy = y - 322 + 7 * Sin(t * 1.1 + .6);
                    e.Glow(sway, y - 160, 520, 0x5CF0C8, .22 + .05 * Sin(t * 1.6));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        double px = sway + s * 398 + 26 * Sin(t * .8 + s), py = y - 236 + 34 * Sin(t * .9 + s * 1.2), sx = sway + s * 226, sy = y - 170, d = Math.Atan2(py - sy, px - sx), ex = sx + s * 118, ey = sy + 176 + 12 * Sin(t * .9 + s);
                        e.Put(f["upper"][0], sx, sy, Math.Atan2(ey - sy, ex - sx) * 180 / Math.PI - 90, s < 0 ? 1 : -1, .58, 1, .5, .12);
                        e.Put(f["fore"][0], px, py + 58, Math.Atan2(ey - py - 58, ex - px) * 180 / Math.PI - 90, s < 0 ? 1 : -1, .52, 1, .5, .04);
                        int fist = t % 6 > 4.6 ? 1 : 0; e.Put(f["eye"][0], px, py + 34, 0, 1, 1, 1); double look = Sin(t * 1.3 + s); e.Put(f["pupil"][0], px + 5 * look, py + 34 + 7 * Math.Cos(t), 0, .9, .9); e.Put(f["hand"][fist], px, py, 0, s < 0 ? 1 : -1, 1, 1, .5, .5);
                    }
                    for (int s = -1; s <= 1; s += 2) e.Put(f["chest"][0], sway, y, 0, s < 0 ? 1 : -1, 1, 1, 1, .435);
                    e.Put(f["core"][1 + At(t, 7, 4)], sway, y); e.Put(f["ring"][0], sway, y);
                    e.Put(f["head"][At(t, 5, 8)], hx, hy);
                    for (int i = 0; i < 2; i++) { double b = t * .6 + i * Math.PI, ox = sway + 560 * Math.Cos(b), oy = y - 290 + 90 * Sin(b * 1.6); e.Put(f["true"][At(t + i, 7, 4)], ox, oy, 12 * Sin(b), 1.15, 1.15); e.Put(f["pupil"][0], ox + 8 * Sin(t), oy - 16, 0, 1.1, 1.1); }
                }; break;

            default: // after the last boss: the sword everything leads up to, among the blades it is made of
                a.Size = 1; Frame prize = icon == null ? null : Art.Ready(icon); int[] blades = { 757, 3063, 3065, 2880, 1826, 3018, 989, 3507 }; Frame[] ring = blades.SelectMany(b => art.Frames("Item_" + b)).ToArray(); get("spark", "Extra_57", 1);
                a.Draw = (e, t) =>
                {
                    e.Glow(0, 0, 170, 0x8FE8FF, .4 + .08 * Sin(t * 2)); for (int i = 0; i < ring.Length; i++) { double b = t * .7 + i * Math.PI * 2 / ring.Length; double r = 112 + 8 * Sin(t * 1.7); e.Put(ring[i], r * Math.Cos(b), r * .82 * Sin(b), b * 180 / Math.PI + 45, 1.1, 1.1, .92); }
                    if (prize != null) e.Put(prize, 0, 6 * Sin(t * 1.5), 6 * Sin(t), 2, 2); for (int i = 0; i < 5; i++) { double s = (t * .6 + i * .2) % 1; e.Put(f["spark"][0], 60 * Math.Cos(i * 2.4), 50 * Sin(i * 3.7), 0, .7 * Bump(s, 0, 1), .7 * Bump(s, 0, 1)); }
                }; break;
        }
        return a;
    }

    static int Rainbow(double h)
    {
        double r = Math.Abs(h * 6 - 3) - 1, g = 2 - Math.Abs(h * 6 - 2), b = 2 - Math.Abs(h * 6 - 4); Func<double, int> c = v => (int)(255 * (.5 + .5 * Math.Max(0, Math.Min(1, v)))); return c(r) << 16 | c(g) << 8 | c(b);
    }

    // The royal slimes: squash, leap, land, with something caught inside.
    static void Hopper(Easel e, double t, Frame[] body, Frame crown, Frame inside, double alpha, Frame[] small)
    {
        for (int i = 0; i < 3; i++) { double c0 = (t * 1.1 + i * .37) % 1.6, up = Bump(c0, .8, 1.5); e.Put(small[up > 0 ? 1 : At(t, 5, 2)], -190 + i * 62 + (i == 2 ? 235 : 0) + 12 * Sin(t * .5 + i), e.Ground - up * 42 + 1, 0, 1.1, 1.1, .9, .5, 1); }
        const double Every = 2.4; double c = t % Every; int n = (int)(t / Every) % 4; double from = n == 0 || n == 1 ? -n * 55 : n == 2 ? -110 : -55, to = n == 0 ? -55 : n == 1 ? -110 : n == 2 ? -55 : 0, fly = (c - 1.2) / .85, x = 40 + (fly <= 0 ? from : fly >= 1 ? to : from + (to - from) * fly), y = e.Ground - 86 * Bump(fly, 0, 1);
        double squash = c > .85 && c <= 1.2 ? Ease((c - .85) / .35) * .2 : c > 2.05 ? Bump(c, 2.05, 2.4) * .16 : 0; int k = fly > 0 && fly < 1 ? (fly < .5 ? 4 : 5) : At(c, 5, 4); Frame f = body[Math.Min(k, body.Length - 1)]; double sx = 1 + squash, sy = 1 - squash;
        e.Put(inside, x + 4 * Sin(t * 2), y - f.H * .42 * sy, 10 * Sin(t * 1.4)); e.Put(f, x, y + 2, 0, sx, sy, alpha, .5, 1); e.Put(crown, x, y + 2 - (f.H - f.Top) * sy + 9, 0, 1, 1, 1, .5, .8);
    }

    // A worm on a figure of eight, half of it under the ground.
    static void Worm(Easel e, double u, double wide, double high, int parts, double gap, Frame[] head, Frame[] body, Frame[] tail, double t)
    {
        Func<double, Point> path = v => new Point(-10 + wide * Math.Cos(v), 22 + high * Math.Sin(2 * v) * .9); List<Point> at = new List<Point>(); List<double> turn = new List<double>(); double w = u; Point p = path(w);
        while (at.Count < parts)
        {
            Point ahead = path(w + .01); at.Add(p); turn.Add(Math.Atan2(ahead.Y - path(w).Y, ahead.X - path(w).X) * 180 / Math.PI + 90);
            for (double far = 0; far < gap; ) { Point next = path(w -= .01); far += (next - p).Length; p = next; }
        }
        for (int i = parts - 1; i >= 0; i--) e.Put(i == 0 ? head[0] : i == parts - 1 ? tail[0] : body[body.Length > 1 && (i * 7 + (int)(t * 1.5)) % 5 == 0 ? 1 : 0], at[i].X, at[i].Y, turn[i]);
    }
}

public class BossStage : Stage
{
    class Layer { public Frame Picture; public double Y, Drift; }
    class Place
    {
        public Brush Sky; public List<Layer> Layers = new List<Layer>(); public BitmapSource Floor; public Fighter Act; public string Air; public int AirColor; public Frame[] Clouds = new Frame[0]; public Frame Moon; public BitmapSource Hall; public bool Stars; public Brush Earth;
    }
    class Look { public double Light = 1; public int Top, Low, Tint = 0xFFFFFF, Tile, Hall = -1, Wall = -1, Moon = -1, AirColor, Page; public string Air, Layers = ""; public bool Clouds, Stars; }

    // Layers are the game's own backgrounds, far to near: number, height on the stage, and sometimes a tint of its own.
    static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
    {
        { "forest", new Look { Top = 0x3F7FD0, Low = 0xB9E2F7, Layers = "331:40 330:92 329:62 328:-28", Tile = 2, Clouds = true, Air = "leaves", AirColor = 0xD8F08A, Page = 0x1F4A3E } },
        { "night", new Look { Top = 0x070A22, Low = 0x2E3E86, Tint = 0x6C78B8, Layers = "240:58 29:120 30:150 31:178", Tile = 2, Moon = 0, Stars = true, Air = "motes", AirColor = 0xB8D0FF, Page = 0x222E62 } },
        { "corruption", new Look { Top = 0x1D1430, Low = 0x6A5094, Tint = 0xB8A8D8, Layers = "240:40 56:-4 57:22 227:176", Tile = 23, Air = "ash", AirColor = 0xC9A8F0, Page = 0x38285E } },
        { "crimson", new Look { Top = 0x2A0A12, Low = 0x9A3A40, Tint = 0xD8A8A8, Layers = "255:70 229:128 230:158", Tile = 199, Air = "ash", AirColor = 0xFF9A90, Page = 0x5A2230 } },
        { "hive", new Look { Top = 0x5A3208, Low = 0xD98E1E, Wall = 86, Light = 1.3, Tint = 0xB09070, Tile = 225, Air = "spores", AirColor = 0xFFE16A, Page = 0x5C3D16 } },
        { "dungeon", new Look { Top = 0x070A22, Low = 0x35417E, Tint = 0x7884BC, Layers = "7:86 29:140 30:172", Tile = 41, Hall = 7, Moon = 0, Stars = true, Air = "motes", AirColor = 0x8FB4FF, Page = 0x26305C } },
        { "snow", new Look { Top = 0x1B2A5A, Low = 0x7FA6D8, Tint = 0x9CB4E8, Layers = "35:6 299:92 298:58", Tile = 147, Air = "snow", AirColor = 0xFFFFFF, Page = 0x2C4678 } },
        { "underworld", new Look { Top = 0x160404, Low = 0xA8330F, Layers = "Underworld_9:-190 Underworld_13:-46", Tile = 57, Air = "embers", AirColor = 0xFFB040, Page = 0x54221A } },
        { "hallow", new Look { Top = 0x5B78D8, Low = 0xF5C8EC, Layers = "327:84 326:96 325:-56", Tile = 109, Clouds = true, Air = "motes", AirColor = 0xFFF0FF, Page = 0x4A3A80 } },
        { "mechnight", new Look { Top = 0x0A0818, Low = 0x6A2E4A, Tint = 0x9A7890, Layers = "41:64 44:30 45:58", Tile = 1, Moon = 0, Stars = true, Air = "embers", AirColor = 0xFF8A7A, Page = 0x46284A } },
        { "jungle", new Look { Top = 0x0C2A1E, Low = 0x2F7A4A, Wall = 64, Light = 2, Tint = 0x7F9C88, Tile = 60, Air = "spores", AirColor = 0xF7A8D8, Page = 0x1E4A36 } },
        { "temple", new Look { Top = 0x2A1A08, Low = 0x8A5A1C, Wall = 87, Light = 2.1, Tint = 0xFFE0C0, Tile = 226, Air = "embers", AirColor = 0xFFD060, Page = 0x54341C } },
        { "ocean", new Look { Top = 0x2F74C8, Low = 0xC4EAF6, Layers = "340:128", Tile = 53, Clouds = true, Air = "spray", AirColor = 0xF0FCFF, Page = 0x1E4C74 } },
        { "hallownight", new Look { Top = 0x0E0A30, Low = 0x9A5AB4, Tint = 0xA898E0, Layers = "102:40 103:26 104:14", Tile = 109, Moon = 3, Stars = true, Air = "motes", AirColor = 0xFFD0FA, Page = 0x44307C } },
        { "space", new Look { Top = 0x02060E, Low = 0x1D5A62, Tint = 0x5C8C98, Layers = "343:92 7:150 9:196", Tile = 2, Stars = true, Air = "motes", AirColor = 0x9FFFE4, Page = 0x1A4450 } },
    };

    public static IEnumerable<int> Pages { get { return Looks.Values.Select(l => l.Page); } }
    public bool Ready { get { return now != null; } }
    static readonly Brush shade = Shade(); static Brush Shade() { LinearGradientBrush b = new LinearGradientBrush(Color.FromArgb(0xB4, 0x0B, 0x10, 0x2A), Color.FromArgb(0, 0x0B, 0x10, 0x2A), 0); b.Freeze(); return b; }
    Place now, old; int asked; double changed, started;

    // Reading the pictures takes a moment, so the last boss stays until the next is ready.
    public void Show(Boss boss, SpriteLoader loader, Sprite icon)
    {
        int mine = ++asked; if (loader == null) return;
        Fetch(() => Build(boss, new Art(loader), icon), p => { if (mine != asked) return; old = now; now = p; started = changed = Now; Dress(p.Earth, Looks[boss.Scene].Page); });
    }

    static Place Build(Boss boss, Art art, Sprite icon)
    {
        Look k = Looks[boss.Scene]; Place p = new Place { Air = k.Air, AirColor = k.AirColor, Stars = k.Stars, Act = Fighter.Load(boss.Name, art, icon) };
        Func<int, Color> color = c => Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); p.Sky = new LinearGradientBrush(color(k.Top), color(k.Low), 90); p.Sky.Freeze();
        int depth = 0;
        foreach (string part in k.Layers.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] v = part.Split(':'); string file = v[0].StartsWith("Under") ? "Backgrounds/" + v[0].Replace('_', ' ') : "Background_" + v[0];
            Sprite s = art.Sheet(file); if (s.W < 100) continue;
            int w = s.W > 1024 ? 1024 : s.W, h = s.W > 1024 ? s.H / 2 : s.H, y = int.Parse(v[1]); // the wide ones hold four frames of an animation
            p.Layers.Add(new Layer { Picture = Art.Ready(Art.Tint(Art.Cut(s, 0, Math.Max(0, -y), w, Math.Min(340, h - Math.Max(0, -y))), k.Tint)), Y = Math.Max(0, y), Drift = ++depth });
        }
        if (k.Wall >= 0)
        {
            Sprite wall = Art.Brighten(art.Wall(k.Wall, 32, 20, k.Tint), k.Light); p.Layers.Add(new Layer { Picture = Art.Ready(wall), Y = 0, Drift = 1 });
        }
        if (k.Hall >= 0) p.Hall = Pictures.Of(Hall(art, k.Hall, k.Tile));
        if (k.Clouds) p.Clouds = new[] { "Cloud_0", "Cloud_1", "Cloud_4" }.SelectMany(c => art.Frames(c)).ToArray();
        if (k.Moon >= 0) p.Moon = art.Frames("Moon_" + k.Moon, 8)[0];
        int tint = k.Tint == 0xFFFFFF ? 0xFFFFFF : Mix(k.Tint, 0xFFFFFF, .45);
        Sprite floor = new Sprite { W = 1024, H = 32, Pixels = new int[1024 * 32] }; Art.Blocks(floor, art.Sheet("Tiles_" + k.Tile), (x, y) => y >= 0, 64, 2, 0, 0, new Random(6)); p.Floor = Pictures.Of(Art.Tint(floor, tint));
        int earth = k.Tile == 2 || k.Tile == 23 || k.Tile == 199 || k.Tile == 109 ? 0 : k.Tile == 60 ? 59 : k.Tile; // under grass is dirt, or mud
        p.Earth = art.Earth(art.Solid(earth, 24, 24), Mix(k.Page, 0x000000, .1), 1); return p;
    }
    static int Mix(int a, int b, double f) { int r = 0; for (int s = 0; s <= 16; s += 8) { int x = a >> s & 255, y = b >> s & 255; r |= (int)(x + (y - x) * f) << s; } return r; }

    // The Dungeon's entrance: brick, seen from outside.
    static Sprite Hall(Art art, int wall, int tile)
    {
        const int W = 34, H = 14; Sprite s = new Sprite { W = W * 16, H = H * 16, Pixels = new int[W * H * 256] }, inside = art.Wall(wall, W - 2, H - 1, 0xB8C0E0); Art.Paste(s, inside, 16, 16);
        Art.Blocks(s, art.Sheet("Tiles_" + tile), (x, y) => x >= 0 && y >= 0 && x < W && y <= H && (y < 2 || x < 2 && y < 6 || x > W - 3) && !(y == 0 && x % 4 > 1), W, H, 0, 0, new Random(2), .8);
        return s;
    }

    protected override void Paint(DrawingContext dc, double t, double w, double h)
    {
        double fade = still ? 1 : Math.Min(1, (t - changed) / .35); if (fade >= 1) old = null;
        if (now == null) { Fill(dc, Easel.Solid(0x141B3A), 0, 0, w, h); return; }
        if (old != null) Scene(dc, old, t);
        if (fade < 1) dc.PushOpacity(fade); Scene(dc, now, t); if (fade < 1) dc.Pop();
    }

    void Scene(DrawingContext dc, Place p, double t)
    {
        double w = ActualWidth, h = ActualHeight, ground = h - 32, time = still ? 3 : t - started + 1; Crisp(!p.Act.Smooth);
        dc.DrawRectangle(p.Sky, null, new Rect(0, 0, w, h));
        if (p.Stars) for (int i = 0; i < 70; i++) { dc.PushOpacity(.35 + .45 * Math.Sin(t * 1.4 + i * 1.9)); dc.DrawRectangle(Brushes.White, null, new Rect(i * 197 % w, 46 + i * 53 % (h * .5), i % 4 == 0 ? 3 : 2, i % 4 == 0 ? 3 : 2)); dc.Pop(); }
        if (p.Moon != null) dc.DrawImage(p.Moon.Image, new Rect(Math.Round(w * .53), 62, p.Moon.W, p.Moon.H));
        for (int i = 0; i < p.Clouds.Length; i++) { double x = (i * 460 + 120 - t * (5 + i * 2)) % (w + 400); if (x < 0) x += w + 400; dc.PushOpacity(.85); dc.DrawImage(p.Clouds[i].Image, new Rect(Math.Round(x - 380), 52 + i * 24, p.Clouds[i].W, p.Clouds[i].H)); dc.Pop(); }
        foreach (Layer l in p.Layers)
        {
            double shift = Math.Round((p.Act.Travel * l.Drift * .22 * t) % l.Picture.W);
            for (double x = shift - l.Picture.W; x < w; x += l.Picture.W) for (double y = l.Y; y < (l.Picture.H < 330 && l.Picture.W < 600 ? h : l.Y + 1); y += l.Picture.H) dc.DrawImage(l.Picture.Image, new Rect(x, y, l.Picture.W, l.Picture.H));
        }
        if (p.Hall != null) dc.DrawImage(p.Hall, new Rect(Math.Round(w - Math.Min(w * .5, 560)), ground - 224, 544, 224));
        dc.DrawRectangle(shade, null, new Rect(0, 0, w * .62, h));

        double size = p.Act.Size; easel.Size = size; easel.Cx = Math.Round(w - Math.Max(270, Math.Min(430, w * .27))); easel.Cy = Math.Round((44 + ground) / 2); easel.Ground = (ground - easel.Cy) / size;
        if (p.Act.Under) p.Act.Draw(easel, time);
        double go = Math.Round(p.Act.Travel * t % 1024); for (double x = go - 1024; x < w; x += 1024) dc.DrawImage(p.Floor, new Rect(x, ground, 1024, 32));
        if (!p.Act.Under) p.Act.Draw(easel, time);
        easel.Size = 1; easel.Cx = easel.Cy = 0; for (int i = 0; i < 54; i++) Air(p, i, t, w, ground);
    }

    void Air(Place p, int i, double t, double w, double h)
    {
        double a = i * 197.3, x, y, f = .8, size = 2 + i % 3 / 2;
        switch (p.Air)
        {
            case "snow": x = a - t * (90 + i % 5 * 26); y = t * (50 + i % 4 * 18) + i * 61; size = 2 + i % 3; break; // driving, as in his blizzard
            case "embers": x = a + 14 * Math.Sin(t * 1.3 + i); y = -t * (20 + i % 4 * 12) + i * 83; f = .5 + .4 * Math.Sin(t * 5 + i); break;
            case "ash": if (i % 2 == 0) return; x = a + t * (12 + i % 3 * 6); y = i * 79 + 14 * Math.Sin(t * .7 + i) + t * 8; f = .55; break;
            case "leaves": if (i % 3 != 0) return; x = a + t * 28; y = i * 71 + t * 16 + 12 * Math.Sin(t * 1.7 + i); size = 3; break;
            case "spray": x = a - t * 18; y = h * .78 + 26 * Math.Sin(t * 1.1 + i * 2); f = .45; break;
            default: x = a + 18 * Math.Sin(t * .5 + i); y = i * 83 - t * (7 + i % 3 * 3); f = .4 + .4 * Math.Sin(t * 1.8 + i); break;
        }
        easel.Dot(((x % w) + w) % w, 44 + ((y % (h - 44)) + (h - 44)) % (h - 44), size, p.AirColor, f);
    }
}
