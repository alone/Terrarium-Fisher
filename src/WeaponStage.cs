// The moving picture on a weapon's page: a player using it on a Target Dummy.
// How everything moves was recorded once from the game's own code (tools/RecordWeapons.cs, kept in weapons.bin).
// The pictures themselves come from the installed game.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Media;

// One recorded use of a weapon. Places are in the game's pixels, seen from the middle of the player.
public class Reel
{
    public class Track { public int Type, Start, Colour; public int[] X, Y, Frame, Reach; public byte[] Turn, See, Size; public Point[][] Whip; }
    public int Item, Style, GripX, GripY, Longest, Samples; public bool HandsOnly, Staff; public double Size; public byte[] Anim; public sbyte[] Aim; public Track[] Shots, Dust;

    static readonly object gate = new object(); static byte[] film; static Dictionary<int, int> places;
    static void Open()
    {
        lock (gate)
        {
            if (places != null) return; Dictionary<int, int> found = new Dictionary<int, int>();
            using (Stream s = typeof(Reel).Assembly.GetManifestResourceStream("weapons.bin")) using (GZipStream z = new GZipStream(s, CompressionMode.Decompress)) using (MemoryStream m = new MemoryStream()) { z.CopyTo(m); film = m.ToArray(); }
            for (int at = 0; at + 6 < film.Length; at += 4 + BitConverter.ToInt32(film, at)) found[BitConverter.ToUInt16(film, at + 4)] = at + 4;
            places = found;
        }
    }
    public static ICollection<int> All { get { Open(); return places.Keys; } }

    // Null for anything that wasn't recorded.
    public static Reel Of(int item)
    {
        Open(); int at; if (!places.TryGetValue(item, out at)) return null;
        using (BinaryReader r = new BinaryReader(new MemoryStream(film, at, film.Length - at)))
        {
            Reel w = new Reel { Item = r.ReadUInt16(), Style = r.ReadByte() }; int flags = r.ReadByte(); w.HandsOnly = (flags & 1) != 0; w.Staff = (flags & 2) != 0;
            w.GripX = r.ReadSByte(); w.GripY = r.ReadSByte(); w.Size = r.ReadByte() / 60.0; w.Longest = Math.Max((byte)1, r.ReadByte()); w.Samples = r.ReadByte(); w.Anim = r.ReadBytes(w.Samples); w.Aim = r.ReadBytes(w.Samples).Select(b => (sbyte)b).ToArray();
            w.Shots = new Track[r.ReadByte()];
            for (int k = 0; k < w.Shots.Length; k++)
            {
                Track t = w.Shots[k] = new Track { Type = r.ReadUInt16(), Start = r.ReadByte() }; int n = r.ReadByte(); t.X = Steps(r, n); t.Y = Steps(r, n); t.Turn = r.ReadBytes(n); t.Frame = new int[n]; for (int i = 0; i < n; i++) t.Frame[i] = r.ReadUInt16(); t.See = r.ReadBytes(n); t.Size = r.ReadBytes(n);
                int more = r.ReadByte(); if (more == 1) { t.Reach = new int[n]; for (int i = 0; i < n; i++) t.Reach[i] = r.ReadInt16(); }
                if (more == 2) { t.Whip = new Point[n][]; for (int i = 0; i < n; i++) { t.Whip[i] = new Point[r.ReadByte()]; for (int p = 0; p < t.Whip[i].Length; p++) t.Whip[i][p] = new Point(r.ReadInt16(), r.ReadInt16()); } }
            }
            w.Dust = new Track[r.ReadUInt16()];
            for (int k = 0; k < w.Dust.Length; k++) { Track t = w.Dust[k] = new Track { Type = r.ReadUInt16(), Start = r.ReadByte() }; int n = r.ReadByte(); t.Colour = r.ReadByte() << 16 | r.ReadByte() << 8 | r.ReadByte(); t.X = Steps(r, n); t.Y = Steps(r, n); t.Size = r.ReadBytes(n); }
            return w;
        }
    }
    static int[] Steps(BinaryReader r, int n) { int[] v = new int[n]; v[0] = r.ReadInt16(); for (int i = 1; i < n; i++) { int d = r.ReadSByte(); v[i] = d == -128 ? r.ReadInt16() : v[i - 1] + d; } return v; }
}

public class WeaponStage : Stage
{
    public const double Tall = 196; const double Rate = 20, Soil = 40; // recorded samples a second, and how much ground shows
    class Kit { public Reel Reel; public Dictionary<int, Shot> Facts; public Frame Item, Dummy; public Frame[] Legs, Head, Skin, Eyes, White, Torso, Shoulder, Arm, BackArm; public Dictionary<int, Frame[]> Shots = new Dictionary<int, Frame[]>(), Specks = new Dictionary<int, Frame[]>(); public Dictionary<int, Frame> Swords = new Dictionary<int, Frame>(), Chains = new Dictionary<int, Frame>(); public Brush Ground; }
    static readonly Brush sky = Shade(0x131C3A, 0x2C4064), haze = Fade(0x6F8FC0, 0, 0x50, 90);
    static readonly Dictionary<int, int> chains = new Dictionary<int, int> { { 25, 2 }, { 35, 6 }, { 63, 7 }, { 154, 13 }, { 247, 19 }, { 947, 41 }, { 948, 43 } };
    // Dark, middle and bright colours of the big glowing slashes.
    static readonly Dictionary<int, int[]> slashes = new Dictionary<int, int[]> { { 972, new[] { 0x281C3C, 0x5028B4, 0xB48CFF } }, { 973, new[] { 0x1E3C14, 0x50A028, 0xC8FF8C } }, { 982, new[] { 0xB4641E, 0xFFB43C, 0xFFF0A0 } }, { 983, new[] { 0xB43C78, 0xFF8CC8, 0xFFF0A0 } }, { 984, new[] { 0x145A32, 0x28C878, 0xC8FFB4 } }, { 985, new[] { 0x145A32, 0x28C878, 0xC8FFB4 } }, { 997, new[] { 0x8C280A, 0xF0781E, 0xFFDC8C } } };
    Kit kit; int wanted; double began;

    static Brush Shade(int top, int low) { LinearGradientBrush b = new LinearGradientBrush(Color.FromRgb((byte)(top >> 16), (byte)(top >> 8), (byte)top), Color.FromRgb((byte)(low >> 16), (byte)(low >> 8), (byte)low), 90); b.Freeze(); return b; }

    public WeaponStage() { Height = Tall; }

    // Four tavernkeeper's sentries only work during his event, so there is nothing to show for them.
    public static bool Has(Item i) { Reel r = Reel.Of(i.Id); return r != null && (r.Shots.Length > 0 || r.Dust.Length > 0 || !r.HandsOnly && !i.Is("summon")); }

    // Shows another weapon. The last one's pictures are let go.
    public void Show(Item item, SpriteLoader loader, Wiki wiki)
    {
        if (wanted == item.Id && kit != null) return; wanted = item.Id; kit = null; if (loader == null) { wanted = 0; return; }
        Fetch(delegate { lock (desk) return item.Id != wanted ? null : Read(item, new Art(loader), wiki); }, delegate(Kit k) { if (k == null || k.Reel.Item != wanted) return; kit = k; began = Now; });
    }

    static Kit Read(Item item, Art a, Wiki wiki)
    {
        Reel reel = Reel.Of(item.Id); if (reel == null) return null; Kit k = new Kit { Reel = reel, Facts = wiki.Shots };
        k.Item = Art.Ready(a.Item(item.Id)); k.Dummy = Art.Ready(a.Furniture("Tiles_378", 0, 0, 2, 3));
        // Armour that suits the weapon's class.
        int suit = item.Is("melee") ? 9 : item.Is("magic") ? 7 : item.Is("summon") ? 8 : 6; int skin = 0xFFC8A0;
        k.Legs = new[] { Art.Ready(Art.Cut(a.Sheet("Armor_Legs_" + suit), 0, 0, 40, 56)) }; k.Head = new[] { Art.Ready(Art.Cut(a.Sheet("Armor_Head_" + suit), 0, 0, 40, 56)) };
        k.Skin = new[] { Art.Ready(Art.Tint(Art.Cut(a.Sheet("Player_0_0"), 0, 0, 40, 56), skin)) }; k.White = new[] { Art.Ready(Art.Cut(a.Sheet("Player_0_1"), 0, 0, 40, 56)) }; k.Eyes = new[] { Art.Ready(Art.Tint(Art.Cut(a.Sheet("Player_0_2"), 0, 0, 40, 56), 0x5A6E96)) };
        Sprite body = a.Sheet("Armor/Armor_" + suit); Func<int, int, Frame> part = (x, y) => Art.Ready(Art.Cut(body, x * 40, y * 56, 40, 56));
        k.Torso = new[] { part(0, 0) }; k.Shoulder = new[] { part(0, 1) }; k.Arm = new[] { part(2, 0), part(3, 0), part(4, 0), part(5, 0), part(6, 0) }; k.BackArm = new[] { part(2, 2) };
        foreach (int type in reel.Shots.Select(s => s.Type).Distinct())
        {
            Shot shot; int frames = wiki.Shots.TryGetValue(type, out shot) ? shot.Frames : 1; if (reel.Shots.First(s => s.Type == type).Whip != null) frames = 5; if (slashes.ContainsKey(type)) frames = 4;
            k.Shots[type] = a.Frames("Projectile_" + type, frames);
            if (slashes.ContainsKey(type)) k.Shots[type] = slashes[type].Select(c => Art.Ready(a.Glow(a.Sprites("Projectile_" + type, 4)[0], c))).Concat(new[] { Art.Ready(a.Glow(a.Sprites("Projectile_" + type, 4)[3], 0xFFFFFF)) }).ToArray();
            if (type == 933) foreach (int sword in reel.Shots.Where(s => s.Type == type).SelectMany(s => s.Frame).Distinct()) k.Swords[sword] = Art.Ready(a.Item(sword));
            if (shot != null && (shot.Moves == 15 || chains.ContainsKey(type))) { int c; k.Chains[type] = Art.Ready(a.Sheet("Chain" + (chains.TryGetValue(type, out c) ? c : 3))); }
        }
        Sprite dust = a.Sheet("Dust");
        foreach (Reel.Track d in reel.Dust) { int key = d.Type << 8 ^ d.Colour * 31; if (k.Specks.ContainsKey(key)) continue; int kind = d.Type / 3; Sprite s = Art.Cut(dust, kind % 100 * 10, kind / 100 * 30 + d.Type % 3 * 10, 8, 8); k.Specks[key] = new[] { Art.Ready(d.Colour == 0 ? s : Art.Tint(s, d.Colour)) }; }
        Sprite soil = new Sprite { W = 1024, H = 48, Pixels = new int[1024 * 48] }; Art.Blocks(soil, a.Sheet("Tiles_2"), (x, y) => y == 0, 64, 1, 0, 0, new Random(5)); Art.Blocks(soil, a.Sheet("Tiles_0"), (x, y) => y >= 0, 64, 3, 0, 0, new Random(6)); Sprite grass = a.Sheet("Tiles_2"); Random n = new Random(5);
        for (int x = 0; x < 64; x++) Art.Paste(soil, Art.Cut(grass, 18 * (1 + n.Next(3)), 0, 16, 16), x * 16, 0); k.Ground = Tiled(soil); return k;
    }

    static double Mix(int[] v, int i, double f) { return i + 1 < v.Length ? v[i] + (v[i + 1] - v[i]) * f : v[i]; }

    protected override void Paint(DrawingContext dc, double t, double w, double h)
    {
        Crisp(true); Fill(dc, sky, 0, 0, w, h); Fill(dc, haze, 0, h * .4, w, h * .6); double floor = h - Soil;
        for (int i = 0; i < 40; i++) easel.Dot(i * 197 % w, 6 + i * 71 % (floor - 50), 2, 0xFFFFFF, .25 + .2 * Math.Sin(t * 1.2 + i));
        Kit k = kit; if (k == null) return; Reel r = k.Reel; double time = still ? r.Longest / 180.0 + .3 : t - began, length = (r.Samples - 1) / Rate, lap = time % (length + .25), show = Math.Min(1, Math.Min(lap / .12, (length + .25 - lap) / .25));
        double at = Math.Min(r.Samples - 1.001, lap * Rate); int now = (int)at; double f = at - now;
        easel.Cx = Math.Round(Math.Max(70, w * .5 - 190)); easel.Cy = floor - 21; Fill(dc, k.Ground, 0, floor, w, Soil); Stand(k.Dummy, 300, 21);

        dc.PushOpacity(show); List<Reel.Track> held = new List<Reel.Track>();
        foreach (Reel.Track s in r.Shots) { int i = now - s.Start; if (i < 0 || i >= s.X.Length) continue; if (Held(s, i)) held.Add(s); else Fly(k, s, i, f, t); }
        if (r.Shots.Any(s => s.Type == 633)) Rainbow(k, Math.Min(1, at / (r.Samples * .8)), t, w);
        dc.Pop();

        // the player: what's behind, the weapon, then the arm that holds it
        double swing = r.Anim[now] / (double)r.Longest, aim = r.Aim[now] / 40.0; bool busy = r.Anim[now] > 0; if (busy && r.Style != 5) swing = Math.Max(0, swing - f * 3 / r.Longest); swing = Math.Min(1, swing);
        int arm = !busy ? 0 : r.Style == 5 ? (aim < -.75 ? 2 : aim > .6 ? 4 : 3) : r.Style == 4 ? 2 : r.Style == 3 || r.Style == 13 ? 3 : swing >= .666 ? 1 : swing >= .333 ? 2 : 3;
        Action<Frame> wear = p => easel.Put(p, 0, 21 + 4 - 28); wear(k.BackArm[0]); wear(k.Legs[0]); wear(k.Torso[0]); wear(k.Skin[0]); wear(k.White[0]); wear(k.Eyes[0]); wear(k.Head[0]);
        dc.PushOpacity(show); foreach (Reel.Track s in held) Fly(k, s, now - s.Start, f, t); dc.Pop();
        if (busy && !r.HandsOnly) Hold(k, r, swing, aim);
        wear(k.Arm[arm]); if (arm == 0 || arm >= 3) wear(k.Shoulder[0]);

        dc.PushOpacity(show);
        foreach (Reel.Track d in r.Dust) { int i = now - d.Start; if (i < 0 || i >= d.X.Length) continue; double size = d.Size[i] / 40.0; easel.Put(k.Specks[d.Type << 8 ^ d.Colour * 31][0], Mix(d.X, i, f) + 4, Mix(d.Y, i, f) + 4, 0, size, size, Math.Min(1, .35 + size * .6)); }
        dc.Pop();
    }
    void Stand(Frame p, double x, double feet) { easel.Put(p, x, feet - p.H / 2); }

    // Spears and the like sit in the hand, so the arm goes over them.
    static bool Held(Reel.Track s, int i) { return Math.Abs(s.X[i]) < 46 && Math.Abs(s.Y[i]) < 46 && s.Whip == null && !slashes.ContainsKey(s.Type); }

    void Hold(Kit k, Reel r, double swing, double aim)
    {
        Frame p = k.Item; double w = p.W, h = p.H, g = r.Size;
        if (r.Style == 5) { if (r.Staff) easel.Put(p, -2, 2, aim * 180 / Math.PI + 45, g, g, 1, 0, 1); else easel.Put(p, -2, r.GripY, aim * 180 / Math.PI, g, g, 1, -r.GripX / w, .5); return; }
        if (r.Style == 4 || r.Style == 3 || r.Style == 13) { easel.Put(p, r.Style == 4 ? 12 : 16, r.Style == 4 ? -18 : 0, 0, g, g); return; }
        // The swing: the hand moves through three places while the weapon turns.
        double reach = w >= 92 ? 38 : w >= 64 ? 28 : w >= 52 ? 24 : w > 32 ? 14 : 10, x = swing < .333 ? w / 2 - reach : swing < .666 ? w / 2 - reach : -(w / 2 - Math.Max(6, reach - (w > 32 ? 0 : 4))), y = swing < .333 ? 3 : h > 64 ? -7 : h > 52 ? -9 : h > 32 ? -13 : -11;
        easel.Put(p, x, y, ((swing - .5) * -3.5 - .3) * 180 / Math.PI, g, g, 1, 0, 1);
    }

    void Fly(Kit k, Reel.Track s, int i, double f, double t)
    {
        double x = Mix(s.X, i, f), y = Mix(s.Y, i, f), alpha = (s.See[i] & 127) / 127.0, size = s.Size[i] / 60.0; bool back = (s.See[i] & 128) != 0;
        double turn = s.Turn[i], next = i + 1 < s.Turn.Length ? s.Turn[i + 1] : turn, d = next - turn; if (d > 128) d -= 256; if (d < -128) d += 256; turn = (turn + d * f) * 360 / 256; Frame[] frames = k.Shots[s.Type]; Shot shot; k.Facts.TryGetValue(s.Type, out shot); int moves = shot == null ? 0 : shot.Moves;
        if (s.Whip != null) { Lash(frames, s.Whip[i]); return; }
        if (slashes.ContainsKey(s.Type)) { Slash(frames, x, y, turn, size, s.Reach == null ? 50 : s.Reach[i]); return; }
        if (s.Type == 632) return; // drawn by Rainbow
        if (moves == 84) { if (s.Reach != null && s.Reach[i] > 0) Beam(k, frames[0], s, x, y, turn + 90, s.Reach[i], alpha, t); return; }
        if (s.Type == 933) { Frame sword; if (k.Swords.TryGetValue(s.Frame[i], out sword)) easel.Put(sword, x, y, turn + 45, 1, 1, alpha); return; }
        if (k.Chains.ContainsKey(s.Type)) easel.Chain(k.Chains[s.Type], 6, 0, x, y);
        if (moves == 99 && Math.Abs(x) + Math.Abs(y) > 20) Thread(x, y);
        if (alpha <= .01) return;
        Frame p = frames[Math.Min(frames.Length - 1, s.Frame[i])]; double sx = back ? -size : size;
        if (moves == 19) { easel.Put(p, x, y, turn, sx, size, alpha, 0, 0); return; }                                    // a spear is carried by its tip
        double oy = .5; if (shot != null && frames.Length == 1 && moves == 1 && p.H > p.W * 1.15) oy = Math.Min(.5, shot.H / 2.0 / p.H); // an arrow turns around its point
        easel.Put(p, x, y, turn, sx, size, alpha, .5, oy);
    }

    void Thread(double x, double y)
    {
        Pen pen = new Pen(Easel.Solid(0xE8E8E8), 1.5); easel.Dc.PushOpacity(.7); easel.Dc.DrawLine(pen, new Point(easel.Cx + 8, easel.Cy), new Point(easel.Cx + x, easel.Cy + y)); easel.Dc.Pop();
    }

    void Lash(Frame[] parts, Point[] points)
    {
        for (int i = 0; i < points.Length - 1; i++)
        {
            Point a = points[i], b = points[i + 1]; double turn = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI - 90; Frame p = parts[i == 0 ? 0 : i == points.Length - 2 ? 4 : i > 10 ? 3 : i > 5 ? 2 : 1];
            easel.Put(p, a.X, a.Y, turn, 1, 1, 1, .5, i == 0 ? .3 : .15);
        }
    }

    // The big crescents of swords like Night's Edge and Excalibur.
    void Slash(Frame[] layers, double x, double y, double turn, double size, int done)
    {
        double p = Math.Min(1, Math.Abs(done) / 100.0), a = Math.Min(1, p / .5) * Math.Min(1, (1 - p) / .4), dir = done < 0 ? -1 : 1; if (a <= 0) return; size *= 1.1;
        easel.Put(layers[0], x, y, turn - dir * 45 * (1 - p), size, size * dir, a * .8); easel.Put(layers[1], x, y, turn, size, size * dir, a * .7); easel.Put(layers[2], x, y, turn, size * .82, size * dir * .82, a * .55); easel.Put(layers[3], x, y, turn, size, size * dir, a * .8);
    }

    // The Last Prism: six coloured beams that circle closer until they join into one white one.
    void Rainbow(Kit k, double charge, double t, double w)
    {
        int[] colours = { 0xFF4A4A, 0xFFA030, 0xFFF040, 0x50F060, 0x40C8FF, 0xA060FF }; double x = 40, y = 2, far = w - easel.Cx - x + 40, open = 1 - charge * charge, thick = 2 + 7 * charge; if (still) open = .6;
        for (int i = 0; i < 6; i++)
        {
            double at = i / 6.0 * 2 * Math.PI + t * (3 + 5 * charge), lean = Math.Sin(at) * .3 * open; Point a = new Point(easel.Cx + x, easel.Cy + y), b = new Point(a.X + far, a.Y + Math.Tan(lean) * far);
            easel.Dc.PushOpacity(.28 + .2 * charge); easel.Dc.DrawLine(new Pen(Easel.Solid(colours[i]), thick * 2.2), a, b); easel.Dc.Pop(); easel.Dc.PushOpacity(.85); easel.Dc.DrawLine(new Pen(Easel.Solid(colours[i]), thick), a, b); easel.Dc.Pop(); easel.Dc.PushOpacity(.4 + .5 * charge); easel.Dc.DrawLine(new Pen(Easel.Solid(0xFFFFFF), thick * .4), a, b); easel.Dc.Pop();
        }
    }

    void Beam(Kit k, Frame p, Reel.Track s, double x, double y, double turn, double reach, double alpha, double t)
    {
        double a = turn * Math.PI / 180, wide = p.W * .55; int colour = 0x60E0FF; reach = Math.Min(reach, 900);
        easel.Dc.PushTransform(new MatrixTransform(Math.Cos(a), Math.Sin(a), -Math.Sin(a), Math.Cos(a), easel.Cx + x, easel.Cy + y)); easel.Dc.PushOpacity(.75 * alpha); easel.Dc.DrawRoundedRectangle(Easel.Solid(colour), null, new Rect(0, -wide / 2, reach, wide), wide / 2, wide / 2); easel.Dc.Pop();
        easel.Dc.PushOpacity(.85); easel.Dc.DrawRoundedRectangle(Brushes.White, null, new Rect(2, -wide / 5, Math.Max(1, reach - 6), wide / 2.5), wide / 5, wide / 5); easel.Dc.Pop(); easel.Dc.Pop();
    }
}
