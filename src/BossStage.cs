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

    // The creatures of a biome: "Zombie walk; Demon Eye fly". Hopping ones may name a colour.
    public static Fighter Locals(Biome b, Wiki wiki, Art art)
    {
        Fighter a = new Fighter(); List<Action<Easel, double>> all = new List<Action<Easel, double>>(); int n = 0, flying = 0;
        foreach (string one in b.Cast)
        {
            string[] w = one.Split(' '); int how = Array.FindLastIndex(w, x => x == "walk" || x == "fly" || x == "hop"); if (how < 0) continue; string name = string.Join(" ", w.Take(how)); int tint = w.Length > how + 1 ? Convert.ToInt32(w[how + 1], 16) : 0xFFFFFF, at = n++;
            Npc npc = wiki.Npcs.Values.Where(x => x.Name == name).OrderBy(x => x.Where == "" ? 1 : 0).ThenBy(x => x.Id < 0 ? 1 : 0).ThenBy(x => x.Id).FirstOrDefault(); if (npc == null) continue;
            Frame[] f = npc.Name == "Faeling" ? Fairy(art, at) : art.Frames("NPC_" + npc.Type, npc.Frames, 1, 1, tint); int from = w[how] == "walk" && f.Length >= 14 ? 2 : 0, count = w[how] == "walk" ? Math.Min(f.Length - from, f.Length >= 14 ? 12 : f.Length) : f.Length; double speed = 26 + at * 9, wide = 150 + at * 40, phase = at * 7.7 + b.Name.Length;
            // back and forth, with a short stop at each end
            Func<double, double[]> stroll = t => { double lap = 2 * wide / speed, p = (t + phase) % (2 * (lap + 1.2)); bool back = p > lap + 1.2; if (back) p -= lap + 1.2; double go = Math.Min(1, p / lap); return new[] { (back ? 1 - go : go) * 2 * wide - wide, back ? 1 : -1, go < 1 ? 1 : 0 }; };
            if (w[how] == "walk") all.Add((e, t) => { double[] s = stroll(t); Frame p = f[from + (s[2] > 0 ? At(t, 9, count) : 0)]; e.Put(p, s[0], e.Ground - p.H / 2 + 3, 0, s[1], 1); });
            else if (w[how] == "hop") all.Add((e, t) => { double lap = 1.7, k = (t + phase) % lap / lap, jump = Bump(k, .35, 1); int hops = (int)((t + phase) / lap); double x = Math.Abs((hops + Ease((k - .35) / .65)) * 46 % (4 * wide) - 2 * wide) - wide; Frame p = f[jump > 0 ? f.Length - 1 : At(t, 5, Math.Min(2, f.Length))]; e.Put(p, x, e.Ground - p.H / 2 + 3 - jump * 52); });
            else { int row = flying++; all.Add((e, t) => { double q = t * (.34 + at * .07) + phase, x = 50 + Sin(q) * (130 + at * 18), y = -48 + row * 34 + 18 * Sin(q * 2.3); Frame p = f[At(t + at, 9, f.Length)]; e.Put(p, x, y, 0, Math.Cos(q) > 0 ? -1 : 1, 1); }); }
        }
        a.Draw = (e, t) => { foreach (Action<Easel, double> one in all) one(e, t); }; return a;
    }

    // One creature on its own, twice its size if it's small, or several passing by.
    public static Fighter Cast(IList<Npc> who, Pictures pictures, bool alone)
    {
        Fighter a = new Fighter(); List<Action<Easel, double>> all = new List<Action<Easel, double>>(); int flying = 0;
        for (int i = 0; i < who.Count; i++)
        {
            Npc n = who[i]; int at = i; List<KeyValuePair<Sprite, int>> walk = pictures.Alive(n); if (walk.Count == 0) continue; double big = n.Scale / 100.0, high = walk[0].Key.H * big, wide = walk[0].Key.W * big, fit = 1;
            if (alone) { fit = high <= 74 && wide <= 110 ? 2 : Math.Min(1, Math.Min(190 / high, 330 / wide)); a.Size = fit; }
            List<Sprite> kept = new List<Sprite>(); List<Frame> f = new List<Frame>(); foreach (KeyValuePair<Sprite, int> k in walk) f.Add(Art.Ready(k.Key, Math.Min(1, fit * big))); int total = walk.Sum(k => k.Value); Func<double, Frame> frame = t => { int tick = (int)(t * 60) % total, j = 0; while (tick >= walk[j].Value) tick -= walk[j++].Value; return f[j]; };
            bool swims = n.Is.Contains("fly") || n.Is.Contains("ghost"); double speed = alone ? 34 : 26 + at * 9, reach = alone ? Math.Max(30, 100 / fit) : 150 + at * 40, phase = at * 7.7, side = n.Turn > 0 ? -1 : 1; if (alone) speed /= fit > 1 ? 1.4 : 1;
            Action<Easel, Frame, double, double, double> stand = (e, p, x, y, face) => e.Put(p, x, e.Ground - p.H * big / 2 + 3 / e.Size - y, 0, face * side * big, big);
            if (swims) { int row = flying++; all.Add((e, t) => { double q = t * (alone ? .5 : .34 + at * .07) + phase, x = alone ? reach * .6 * Sin(q) : 50 + Sin(q) * (130 + at * 18), y = alone ? 7 / fit * Sin(q * 2.6) : -48 + row * 34 + 18 * Sin(q * 2.3); e.Put(frame(t + at), x, y, 0, (Math.Cos(q) > 0 ? -1 : 1) * side * big, big); }); }
            else if (n.Ai == 1) all.Add((e, t) => { double lap = 1.7, k = (t + phase) % lap / lap, jump = Bump(k, .35, 1); int hops = (int)((t + phase) / lap); double span = 2 * reach, gone = (hops + Ease((k - .35) / .65)) * (alone ? 26 : 46) % (2 * span), x = Math.Abs(gone - span) - reach; stand(e, frame(t), x, jump * (alone ? 24 : 34), gone < span ? 1 : -1); });
            else if (n.Drift == 0 && alone || walk.Count == 1 && n.Ai != 3 && n.Ai != 7) all.Add((e, t) => stand(e, frame(t), alone ? 0 : -120 + at * 90, 0, 1));
            else all.Add((e, t) => { double lap = 2 * reach / speed, p = (t + phase) % (2 * (lap + 1.2)); bool back = p > lap + 1.2; if (back) p -= lap + 1.2; double go = Math.Min(1, p / lap), x = (back ? 1 - go : go) * 2 * reach - reach; stand(e, go < 1 ? frame(t) : f[0], x, 0, back ? 1 : -1); });
        }
        a.Draw = (e, t) => { foreach (Action<Easel, double> one in all) one(e, t); }; return a;
    }

    // A fairy's glow, wings, star and body are stored next to each other.
    static Frame[] Fairy(Art art, int n)
    {
        Sprite sheet = art.Sheet("NPC_677"); return Enumerable.Range(0, 5).Select(i => { Sprite s = new Sprite { W = 22, H = 22, Pixels = new int[484] }; foreach (int part in new[] { 2, 3, 1, 0 }) Art.Paste(s, Art.Tint(Art.Cut(sheet, part * 22, i * 22, 22, 22), part > 1 ? n % 2 == 0 ? 0xFF9CE8 : 0x9CD8FF : 0xFFFFFF), 0, 0); return Art.Ready(s, 1.5); }).ToArray();
    }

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
        public Brush Sky; public List<Layer> Layers = new List<Layer>(); public BitmapSource Floor; public Fighter Act; public string Air; public int AirColor; public Frame[] Clouds = new Frame[0]; public Frame Moon; public BitmapSource Hall, Cave; public Pool Pool; public bool Stars; public Brush Earth; public Frame[] Fall = new Frame[0], Far = new Frame[0]; public Look Look; public Place With(Fighter act) { Place p = (Place)MemberwiseClone(); p.Act = act; return p; }
    }
    class Look { public double Light = 1; public int Top, Low, Tint = 0xFFFFFF, Tile, Hall = -1, Wall = -1, Moon = -1, AirColor, Page, Roof = -1; public string Air, Layers = "", Things = "", Orb, Fall = "", Far = ""; public int OrbTint = 0xFFFFFF, FallMany = 14; public double FallSpeed = 60, FallDrift, FallSpin, FallSize = 1; public bool Clouds, Stars, Bounce; } // Orb: a special sun or moon. Fall: pictures as file*frames*tint that come down, or up when the speed is negative. Far: something huge on the horizon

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

    // The biomes no boss lives in. Roof: the blocks hanging from the ceiling. Things: what stands on the ground, as tile:x:y:wide:high@place.
    static BossStage()
    {
        Looks["underground"] = new Look { Top = 0x20120C, Low = 0x5A3A26, Layers = "74:0", Light = 1.2, Tint = 0xB0A098, Tile = 0, Roof = 0, Things = "12:0:0:2:2@210 28:0:0:2:2@330 21:36:0:2:2@470 28:36:0:2:2@560", Air = "motes", AirColor = 0xE8C8A0, Page = 0x4A3020 };
        Looks["caverns"] = new Look { Top = 0x14141A, Low = 0x44444C, Layers = "76:0", Tint = 0xA8A8B4, Tile = 1, Roof = 1, Things = "21:36:0:2:2@200 12:0:0:2:2@420 28:72:0:2:2@520 28:0:0:2:2@600", Air = "motes", AirColor = 0xC8D0E0, Page = 0x34363E };
        Looks["icecave"] = new Look { Top = 0x122040, Low = 0x3C64A0, Layers = "118:0", Tint = 0x90A0C0, Tile = 161, Roof = 161, Things = "21:396:0:2:2@240 28:0:144:2:2@480", Air = "motes", AirColor = 0xD0F0FF, Page = 0x24447A };
        Looks["desert"] = new Look { Top = 0x4A90D8, Low = 0xF6E4B0, Layers = "306:60 304:90", Tile = 53, Air = "spray", AirColor = 0xFFF0C0, Page = 0x5C4620 };
        Looks["udesert"] = new Look { Top = 0x2A1A0C, Low = 0x7A5426, Layers = "291:0", Tint = 0xE0D0C0, Tile = 396, Roof = 397, Things = "28:0:1080:2:2@320", Air = "ash", AirColor = 0xF0D090, Page = 0x5A3E1C };
        Looks["sky"] = new Look { Top = 0x1E56B8, Low = 0xBFE6FA, Layers = "331:196", Tile = 189, Clouds = true, Things = "21:468:0:2:2@330", Air = "motes", AirColor = 0xFFFFFF, Page = 0x234E86 };
        Looks["jungletop"] = new Look { Top = 0x4A90C8, Low = 0xBFE4D8, Layers = "15:30 16:74 17:118", Tint = 0xC8D8C8, Tile = 60, Clouds = true, Air = "spores", AirColor = 0xF7D8A8, Page = 0x1E4A36 };
        Looks["ujungle"] = new Look { Top = 0x0A1C14, Low = 0x24583A, Layers = "156:0", Tint = 0xA8C0A8, Tile = 60, Roof = 59, Things = "21:360:0:2:2@240 28:0:252:2:2@470", Air = "spores", AirColor = 0x9FF06A, Page = 0x1C4630 };
        Looks["mushroom"] = new Look { Top = 0x060A26, Low = 0x1C2C78, Layers = "65:0", Light = 1.3, Tint = 0xB0B8F0, Tile = 70, Roof = 59, Things = "mushrooms", Air = "spores", AirColor = 0x7FA8FF, Page = 0x1E2A66 };
        Looks["granite"] = new Look { Top = 0x0A0C20, Low = 0x2C346C, Wall = 180, Light = 1.9, Tint = 0xC0C4E0, Tile = 368, Roof = 368, Air = "motes", AirColor = 0x8FC8FF, Page = 0x262C58 };
        Looks["marble"] = new Look { Top = 0x20243A, Low = 0x8088A8, Wall = 178, Light = 1, Tint = 0x8890B0, Tile = 367, Roof = 367, Air = "motes", AirColor = 0xFFFFFF, Page = 0x3E4664 };
        Looks["spider"] = new Look { Top = 0x100C10, Low = 0x3A2C2C, Wall = 62, Light = 1.8, Tint = 0xC8B8B0, Tile = 1, Roof = 51, Things = "21:540:0:2:2@330", Air = "ash", AirColor = 0xD8D0C8, Page = 0x3A2C30 };
        Looks["graveyard"] = new Look { Top = 0x2A3440, Low = 0x7E8C94, Tint = 0x8C98A0, Layers = "240:58 12:96 13:140", Tile = 2, Things = "85:0:0:2:2@150 85:36:0:2:2@240 85:72:0:2:2@330 85:108:0:2:2@420 85:144:0:2:2@510 85:180:0:2:2@600", Air = "fog", AirColor = 0xD8E4E8, Page = 0x34444A };
        Looks["meteor"] = new Look { Top = 0x0A0818, Low = 0x54264A, Tint = 0x7A6890, Layers = "240:58 29:120 30:150", Tile = 37, Moon = 0, Stars = true, Air = "embers", AirColor = 0xFF9A5A, Page = 0x4E2430 };
        // What a world looks like during its events.
        Func<string, Look> as_ = k => { Look f = Looks[k]; return new Look { Light = f.Light, Top = f.Top, Low = f.Low, Tint = f.Tint, Tile = f.Tile, Wall = f.Wall, Moon = f.Moon, AirColor = f.AirColor, Page = f.Page, Roof = f.Roof, Air = f.Air, Layers = f.Layers, Things = f.Things, Clouds = f.Clouds, Stars = f.Stars }; }; Look l;
        Looks["bloodmoon"] = l = as_("night"); l.Top = 0x1C0408; l.Low = 0x7A1C26; l.Tint = 0xB06A70; l.OrbTint = 0xFF5A4A; l.AirColor = 0xFF8A7A; l.Page = 0x561C28;
        Looks["goblins"] = l = as_("forest"); l.Top = 0x3A3468; l.Low = 0xE89A5A; l.Tint = 0xC89A88; l.Page = 0x4E3428; l.AirColor = 0xFFC080;
        Looks["slimerain"] = l = as_("forest"); l.Fall = "NPC_1*2*4C8CFF NPC_1*2*5CE05C NPC_1*2*B45CF0 NPC_1*2*4C8CFF"; l.FallMany = 13; l.FallSpeed = 170; l.Bounce = true; l.Page = 0x1E4668;
        Looks["oldone"] = l = as_("forest"); l.Top = 0x1E1648; l.Low = 0xB85A9A; l.Tint = 0xA080B8; l.Clouds = false; l.Stars = true; l.Air = "embers"; l.AirColor = 0xFF8AE0; l.Page = 0x4A2458;
        Looks["torchgod"] = l = as_("underground"); l.Things = string.Join(" ", new[] { 60, 110, 170, 220, 280, 340, 390, 450, 510, 560, 620, 680, 740, 800 }.Select(x => "4:0:0:1:1@" + x)); l.Air = "embers"; l.AirColor = 0xFFC04A; l.Fall = "Projectile_258*1*FFFFFF"; l.FallMany = 6; l.FallSpeed = -90; l.FallSpin = 240; l.Page = 0x54301A;
        Looks["eclipse"] = l = as_("forest"); l.Top = 0x0C0A12; l.Low = 0x8A5220; l.Tint = 0x6A5648; l.Clouds = false; l.Orb = "Sun3"; l.Layers = "331:104 330:140 329:118"; l.Air = "ash"; l.AirColor = 0xFFB060; l.Page = 0x4A3018;
        Looks["pirates"] = l = as_("ocean"); l.Page = 0x1E4668;
        Looks["pumpkinmoon"] = l = as_("night"); l.Top = 0x140A28; l.Low = 0x9A4A14; l.Tint = 0x8A6470; l.Orb = "Moon_Pumpkin"; l.Air = "embers"; l.AirColor = 0xFFA030; l.Page = 0x54321A;
        Looks["frostmoon"] = l = as_("night"); l.Tile = 147; l.Air = "snowfall"; l.AirColor = 0xFFFFFF; l.Top = 0x0A1030; l.Low = 0x3A5AA8; l.Tint = 0x9CB4F0; l.Orb = "Moon_Snow"; l.Stars = true; l.Page = 0x22386C;
        Looks["martians"] = l = as_("night"); l.Top = 0x04141C; l.Low = 0x1C6A6A; l.Tint = 0x6A98A0; l.AirColor = 0x6AFFF0; l.Page = 0x1A464E;
        Looks["pillars"] = l = as_("space"); l.Far = "NPC_517 NPC_422 NPC_507 NPC_493"; l.Layers = "343:120"; l.Page = 0x2A2C64;
        Looks["rain"] = l = as_("forest"); l.Top = 0x36455C; l.Low = 0x8E9EAE; l.Tint = 0x93A0B0; l.Air = "rain"; l.AirColor = 0x9CC4F0; l.Page = 0x2C4258;
        Looks["storm"] = l = as_("rain"); l.Top = 0x161C2C; l.Low = 0x4A5872; l.Tint = 0x66728C; l.Air = "storm"; l.Page = 0x26324E;
        Looks["sandstorm"] = l = as_("desert"); l.Top = 0xA87838; l.Low = 0xE8C078; l.Tint = 0xD8B080; l.Air = "sand"; l.AirColor = 0xF6DC9C;
        Looks["windy"] = l = as_("forest"); l.Air = "wind"; l.Fall = "Item_4343*1*FFFFFF"; l.FallMany = 0; l.Page = 0x24544A;
        Looks["starfall"] = l = as_("night"); l.Fall = "Item_75*8*FFFFFF"; l.FallMany = 9; l.FallSpeed = 190; l.FallDrift = -120; l.FallSpin = 200; l.Page = 0x2A2E6A;
        Looks["meteorshower"] = l = as_("meteor"); l.Tile = 2; l.Fall = "Projectile_424*1*FFFFFF Projectile_425*1*FFFFFF Projectile_426*1*FFFFFF"; l.FallMany = 12; l.FallSpeed = 330; l.FallDrift = -130; l.FallSpin = 160;
        Looks["party"] = l = as_("forest"); l.Air = "confetti"; l.Page = 0x4A2C5E;
        Looks["lanterns"] = l = as_("night"); l.Fall = "Item_4702*1*FFFFFF"; l.FallMany = 22; l.FallSpeed = -16; l.FallDrift = 7; l.FallSize = 1.5; l.Page = 0x3A2E58;
        Looks["christmas"] = l = as_("snow"); l.Air = "snowfall"; l.Page = 0x234A5A;
        Looks["aether"] = new Look { Top = 0x0B0A24, Low = 0x5A2C86, Tint = 0xB8A8E0, Tile = 1, Roof = 1, Things = "pool", Air = "none", AirColor = 0xFFC8F8, Page = 0x3C2A6C };
    }
    public static bool Knows(string scene) { return Looks.ContainsKey(scene); }

    public static IEnumerable<int> Pages { get { return Looks.Values.Select(l => l.Page); } }
    public bool Ready { get { return now != null; } }
    static readonly Brush shade = Shade(); static Brush Shade() { LinearGradientBrush b = new LinearGradientBrush(Color.FromArgb(0xB4, 0x0B, 0x10, 0x2A), Color.FromArgb(0, 0x0B, 0x10, 0x2A), 0); b.Freeze(); return b; }
    Place now, old; int asked; double changed, started;

    // Reading the pictures takes a moment, so the last boss stays until the next is ready.
    public void Show(Boss boss, SpriteLoader loader, Sprite icon)
    {
        Play(boss.Scene, art => Fighter.Load(boss.Name, art, icon), loader);
    }
    // A biome, with a few of its own creatures walking around.
    public void Show(Biome b, Wiki wiki, SpriteLoader loader) { Play(b.Scene, art => Fighter.Locals(b, wiki, art), loader); }

    public void Show(string scene, IList<Npc> who, Pictures pictures, bool alone) { Play(scene, art => Fighter.Cast(who, pictures, alone), pictures.Loader); }

    void Play(string scene, Func<Art, Fighter> act, SpriteLoader loader)
    {
        int mine = ++asked; if (loader == null) return;
        Fetch(() => { lock (desk) { if (mine != asked) return null; Art art = new Art(loader); return Kept(scene, art, loader).With(act(art)); } }, p => { if (mine != asked || p == null) return; old = now; now = p; started = changed = Now; Dress(p.Earth, Looks[scene].Page); });
    }

    // The last few backgrounds stay in memory, so going down a list doesn't build the same forest again and again. Only used while the desk is locked.
    static readonly List<KeyValuePair<string, Place>> kept = new List<KeyValuePair<string, Place>>(); static SpriteLoader keptFrom;
    static Place Kept(string scene, Art art, SpriteLoader loader)
    {
        if (keptFrom != loader) { kept.Clear(); keptFrom = loader; } int at = kept.FindIndex(x => x.Key == scene); Place p = at >= 0 ? kept[at].Value : Build(Looks[scene], art); if (at >= 0) kept.RemoveAt(at);
        if (p.Pool == null) kept.Add(new KeyValuePair<string, Place>(scene, p)); if (kept.Count > 5) kept.RemoveAt(0); return p;
    }

    static Place Build(Look k, Art art)
    {
        Place p = new Place { Look = k, Air = k.Air, AirColor = k.AirColor, Stars = k.Stars };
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
        if (k.Things == "pool") { p.Pool = new Pool(art); p.Cave = p.Pool.Rock; } else if (k.Roof >= 0 || k.Things != "") p.Cave = Pictures.Of(Inside(art, k));
        if (k.Hall >= 0) p.Hall = Pictures.Of(Hall(art, k.Hall, k.Tile));
        if (k.Clouds) p.Clouds = new[] { "Cloud_0", "Cloud_1", "Cloud_4" }.SelectMany(c => art.Frames(c)).ToArray();
        if (k.Orb != null || k.Moon >= 0) p.Moon = art.Frames(k.Orb ?? "Moon_" + k.Moon, k.Orb != null && k.Orb.StartsWith("Sun") ? 1 : 8, 1, 1, k.OrbTint)[0];
        p.Fall = k.Fall.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(f => f.Split('*')).Select(f => art.Frames(f[0], int.Parse(f[1]), 1, 1, Convert.ToInt32(f[2], 16))[0]).ToArray(); p.Far = k.Far.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(f => art.Frames(f, 1, .5)[0]).ToArray();
        int tint = k.Tint == 0xFFFFFF ? 0xFFFFFF : Mix(k.Tint, 0xFFFFFF, .45);
        Sprite floor = new Sprite { W = 1024, H = 32, Pixels = new int[1024 * 32] }; Art.Blocks(floor, art.Sheet("Tiles_" + k.Tile), (x, y) => y >= 0, 64, 2, 0, 0, new Random(6)); p.Floor = Pictures.Of(Art.Tint(floor, tint));
        int earth = k.Tile == 2 || k.Tile == 23 || k.Tile == 199 || k.Tile == 109 ? 0 : k.Tile == 60 ? 59 : k.Tile; // under grass is dirt, or mud
        p.Earth = art.Earth(art.Solid(earth, 24, 24), Mix(k.Page, 0x000000, .1), 1); return p;
    }
    static int Mix(int a, int b, double f) { int r = 0; for (int s = 0; s <= 16; s += 8) { int x = a >> s & 255, y = b >> s & 255; r |= (int)(x + (y - x) * f) << s; } return r; }

    // The ceiling of a cave, and what stands on its floor. Drawn against the right edge, where the creatures are.
    static Sprite Inside(Art art, Look k)
    {
        const int W = 120, H = 17; Sprite s = new Sprite { W = W * 16, H = H * 16, Pixels = new int[W * H * 256] }; Random r = new Random(k.Tile + 9); double a = r.NextDouble() * 6, b = r.NextDouble() * 6;
        if (k.Roof >= 0) Art.Blocks(s, art.Sheet("Tiles_" + k.Roof), (x, y) => y < 3.4 + 1.3 * Math.Sin(x * .31 + a) + 1.1 * Math.Sin(x * .83 + b) + Math.Max(0, 2.2 - Math.Abs((x + 3) % 19 - 9) * .9), W, H, 0, 0, r, k.Roof == 51 ? .8 : .72);
        if (k.Roof == 51) Art.Blocks(s, art.Sheet("Tiles_51"), (x, y) => x > 96 && y > H - 4 && x - 96 > (H - y) * 2.6 && x < W, W, H, 0, 0, r, .8);
        if (k.Things == "mushrooms") { Sprite top = art.Sheet("Shroom_Tops"), stem = art.Sheet("Tiles_72"); foreach (int x in new[] { 700, 560, 452, 300, 150, 60 }) { int high = 4 + x / 7 % 5, left = W * 16 - x; for (int i = 0; i < high; i++) Art.Paste(s, Art.Cut(stem, 0, 18 * (i % 3), 16, 16), left, H * 16 - 16 - i * 16); Art.Paste(s, Art.Cut(top, x / 4 % 3 * 62, 0, 60, 42), left - 22, H * 16 - high * 16 - 40); } }
        else foreach (string part in k.Things.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { int[] v = part.Split(':', '@').Select(int.Parse).ToArray(); Art.Paste(s, art.Furniture("Tiles_" + v[0], v[1], v[2], v[3], v[4]), W * 16 - v[5] - 80, H * 16 - v[4] * 16 + 2); }
        return s;
    }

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
        for (int i = 0; i < p.Far.Length; i++) { Frame f = p.Far[i]; double x = w * (.42 + .155 * i), y = ground - 100 + 6 * Math.Sin(t * .8 + i * 1.7); easel.Size = 1; easel.Cx = easel.Cy = 0; easel.Glow(x, y, 120, new[] { 0xFF9A3C, 0x3CF0B0, 0xF070F0, 0x4CB8FF }[i], .4); easel.Put(f, x, y, 0, .5, .5); }
        if (p.Hall != null) dc.DrawImage(p.Hall, new Rect(Math.Round(w - Math.Min(w * .5, 560)), ground - 224, 544, 224));
        if (p.Cave != null && p.Pool == null) dc.DrawImage(p.Cave, new Rect(Math.Round(w - 1920), ground - 270, 1920, 272));
        if (p.Pool != null) { double middle = Math.Round(w - Math.Max(270, Math.Min(430, w * .27))); for (double x = 0; x < middle; x += 1024) dc.DrawImage(p.Floor, new Rect(x, ground, 1024, 32)); p.Pool.Draw(dc, easel, time, w, middle, ground, delegate { p.Act.Draw(easel, time); }); dc.DrawRectangle(shade, null, new Rect(0, 0, w * .62, h)); return; }
        dc.DrawRectangle(shade, null, new Rect(0, 0, w * .62, h));

        double size = p.Act.Size; easel.Size = size; easel.Cx = Math.Round(w - Math.Max(270, Math.Min(430, w * .27))); easel.Cy = Math.Round((44 + ground) / 2); easel.Ground = (ground - easel.Cy) / size;
        if (p.Act.Under) p.Act.Draw(easel, time);
        double go = Math.Round(p.Act.Travel * t % 1024); for (double x = go - 1024; x < w; x += 1024) dc.DrawImage(p.Floor, new Rect(x, ground, 1024, 32));
        if (!p.Act.Under) p.Act.Draw(easel, time);
        easel.Size = 1; easel.Cx = easel.Cy = 0; for (int i = 0; i < p.Look.FallMany && p.Fall.Length > 0; i++) Falling(p, i, t, w, ground); for (int i = 0; i < 54; i++) Air(p, i, t, w, ground);
        // far-off lightning, soft enough not to startle anyone
        if (p.Air == "storm" && !still) { double flash = t % 9; if (flash < .5) { dc.PushOpacity(.16 * (1 - flash / .5)); dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h)); dc.Pop(); } }
        if (p.Air == "sand") { dc.PushOpacity(.2); dc.DrawRectangle(Easel.Solid(0xE8C078), null, new Rect(0, 0, w, h)); dc.Pop(); }
    }

    // Slimes, stars, meteors and lanterns on their way down, or up.
    void Falling(Place p, int i, double t, double w, double ground)
    {
        Look k = p.Look; Frame f = p.Fall[i % p.Fall.Length]; double size = k.FallSize * (1 - i % 4 * .12), speed = k.FallSpeed * (.8 + i % 5 * .12), way = ground - 20, far = i * 97.3 + t * speed, y = ((far % way) + way) % way + 34, x = i * 211.7 + 60 * Math.Floor(far / way) + k.FallDrift * (y / Math.Abs(k.FallSpeed)) * (k.FallSpeed < 0 ? -1 : 1) + (k.FallSpeed < 0 ? 10 * Math.Sin(t * .6 + i) : 0); x = (x % (w + 80) + w + 80) % (w + 80) - 40;
        double show = Math.Min(1, Math.Min((y - 34) / 26, k.Bounce ? 1 : (ground + 14 - y) / 26)); if (k.FallSpeed < 0) easel.Glow(x, y, 26 * size, 0xFFB45A, .45 * show); easel.Put(f, x, y, k.FallSpin * t + i * 40 * Math.Sign(k.FallSpin), size, size, show);
    }

    void Air(Place p, int i, double t, double w, double h)
    {
        double a = i * 197.3, x, y, f = .8, size = 2 + i % 3 / 2;
        switch (p.Air)
        {
            case "snow": x = a - t * (90 + i % 5 * 26); y = t * (50 + i % 4 * 18) + i * 61; size = 2 + i % 3; break; // driving, as in his blizzard
            case "embers": x = a + 14 * Math.Sin(t * 1.3 + i); y = -t * (20 + i % 4 * 12) + i * 83; f = .5 + .4 * Math.Sin(t * 5 + i); break;
            case "fog": x = a * 2 + t * (6 + i % 4 * 3); y = h * .62 + i % 7 * 14 + 8 * Math.Sin(t * .4 + i); easel.Glow(((x % (w + 300)) + w + 300) % (w + 300) - 150, y, 90, p.AirColor, .1); return;
            case "ash": if (i % 2 == 0) return; x = a + t * (12 + i % 3 * 6); y = i * 79 + 14 * Math.Sin(t * .7 + i) + t * 8; f = .55; break;
            case "rain": case "storm": x = a * 1.7 - t * 150; y = i * 61 + t * 520; { double u = ((x % w) + w) % w, v = 44 + ((y % (h - 44)) + (h - 44)) % (h - 44); easel.Dc.PushOpacity(.5); easel.Dc.DrawRectangle(Easel.Solid(p.AirColor), null, new Rect(Math.Round(u), Math.Round(v), 2, Math.Min(12, h - v))); easel.Dc.Pop(); } return;
            case "sand": x = a - t * (420 + i % 5 * 60); y = i * 47 + 20 * Math.Sin(t * 2 + i); size = 2 + i % 3; f = .8; break;
            case "wind": if (i % 2 != 0) return; x = a - t * (230 + i % 4 * 40); y = i * 53 + 26 * Math.Sin(t * 1.4 + i); size = 3; break;
            case "confetti": x = a + 16 * Math.Sin(t * 1.2 + i); y = i * 67 + t * (26 + i % 4 * 9); size = 3 + i % 2; easel.Dot(((x % w) + w) % w, 44 + ((y % (h - 44)) + (h - 44)) % (h - 44), size, new[] { 0xFF6A8A, 0xFFD84A, 0x6AD8FF, 0x9CF06A, 0xD88AFF }[i % 5], .95); return;
            case "snowfall": x = a + 14 * Math.Sin(t * .8 + i); y = t * (22 + i % 4 * 9) + i * 61; size = 2 + i % 3; f = .9; break;
            case "leaves": if (i % 3 != 0) return; x = a + t * 28; y = i * 71 + t * 16 + 12 * Math.Sin(t * 1.7 + i); size = 3; break;
            case "spray": x = a - t * 18; y = h * .78 + 26 * Math.Sin(t * 1.1 + i * 2); f = .45; break;
            default: x = a + 18 * Math.Sin(t * .5 + i); y = i * 83 - t * (7 + i % 3 * 3); f = .4 + .4 * Math.Sin(t * 1.8 + i); break;
        }
        easel.Dot(((x % w) + w) % w, 44 + ((y % (h - 44)) + (h - 44)) % (h - 44), size, p.AirColor, f);
    }
}
