// How a block, wall or piece of furniture looks in the world, built from the installed game's own tiles:
// ores and stones in a lit cave of their own kind, building blocks in a small building, furniture in a room.
using System;
using System.Collections.Generic;
using System.Linq;

public static class InWorld
{
    public const int Wide = 1216, High = 176; const int Columns = Wide / 16, Rows = High / 16;

    // Where a natural block is found: the ground around it and the wall behind it.
    static readonly Dictionary<int, int[]> homes = new Dictionary<int, int[]>();
    static void Home(int ground, int wall, params int[] blocks) { foreach (int b in blocks) homes[b] = new[] { ground < 0 ? b : ground, wall }; }
    static InWorld()
    {
        Home(1, 2, 0, 1, 6, 7, 8, 9, 166, 167, 168, 169, 63, 64, 65, 66, 67, 68, 107, 108, 111, 221, 222, 223, 123, 40); // soil, ores and gems
        Home(396, 187, 404, 396, 397, 53); Home(400, 220, 112, 398, 400); Home(401, 221, 234, 399, 401); Home(403, 222, 116, 402, 403); // deserts
        Home(161, 71, 147, 161, 224); Home(163, 71, 163); Home(164, 71, 164); Home(200, 71, 200); Home(25, 3, 25, 22); Home(203, 83, 203, 204); Home(117, 28, 117);
        Home(59, 64, 59, 211); Home(57, 13, 57, 58, 56, 76); Home(-1, 86, 225); Home(-1, 178, 367); Home(-1, 180, 368); Home(-1, 0, 37, 189, 196, 460);
    }

    // Things you pick or break where they grow: the ground, the wall behind (or a background outdoors), the plants around, and the thing itself as tile:column:width:height.
    static readonly Dictionary<string, string> wild = new Dictionary<string, string>
    {
        { "Mushroom", "2 forest 3 3:8:16:20" }, { "Daybloom", "2 forest 3 84:0:16:20" }, { "Moonglow", "60 64 61 84:1:16:20" }, { "Blinkroot", "0 2 0 84:2:16:20" }, { "Deathweed", "23 corruption 24 84:3:16:20" }, { "Waterleaf", "53 desert 0 84:4:16:20" }, { "Fireblossom", "57 13 0 84:5:16:20" }, { "Shiverthorn", "147 snow 0 84:6:16:20" },
        { "Vile Mushroom", "23 corruption 24 24:8:16:20" }, { "Vicious Mushroom", "199 crimson 201 201:15:16:20" }, { "Glowing Mushroom", "70 80 0 71:-5:16:20" }, { "Jungle Spores", "60 64 61 61:8:16:20" }, { "Nature's Gift", "60 64 61 61:9:16:20" }, { "Life Crystal", "1 2 0 12:0:32:32" }, { "Life Fruit", "60 64 61 236:-3:32:32" }, { "Coral", "53 ocean 0 81:-4:26:26" }, { "Amber", "396 187 0 178:6:16:16" }
    };
    static readonly Dictionary<string, int[]> outdoors = new Dictionary<string, int[]> { { "forest", new[] { 0x3F7FD0, 0xB9E2F7, 328, -80 } }, { "corruption", new[] { 0x1D1430, 0x6A5094, 56, -70 } }, { "crimson", new[] { 0x2A0A12, 0x9A3A40, 229, 40 } }, { "snow", new[] { 0x3A62B0, 0xB8D4F4, 298, 0 } }, { "desert", new[] { 0x4A90D8, 0xF6E4B0, 306, -10 } }, { "ocean", new[] { 0x2E7ED0, 0x123A78, -1, 0 } } };
    static readonly string[] gems = { "Sapphire", "Ruby", "Emerald", "Topaz", "Amethyst", "Diamond" }; // embedded in stone, tiles 63 to 68

    public static bool Has(Item i) { return i.Get("tile") > 0 || i.Get("wall") > 0 || wild.ContainsKey(i.Name) || i.Name == "Hive"; }

    // Null when there's nothing to place. Slow enough to be called away from the window.
    public static Sprite Draw(Item item, Wiki wiki, Art art)
    {
        int tile = item.Get("tile") - 1, wall = item.Get("wall") - 1; Placed p; wiki.Tiles.TryGetValue(item.Id, out p);
        int gem = Array.IndexOf(gems, item.Name); if (gem >= 0) return Cave(art, 63 + gem, 1, 2); if (item.Name == "Hive") return Cave(art, 225, 225, 86);
        string where; if (wild.TryGetValue(item.Name, out where)) return Wild(art, where.Split(' '), item.Id);
        if (wall > 0) return Building(art, Partner(item, wiki), wall, true);
        if (tile < 0 || p == null) return null;
        if (!p.Block) return p.X == 0 && p.CellW == 16 && tile == 19 ? Platforms(art, p) : Room(art, item, tile, p, Step(wiki, tile));
        if (homes.ContainsKey(tile)) return Cave(art, tile, homes[tile][0], homes[tile][1]);
        if (!p.Solid) return Hanging(art, tile);
        Item match = wiki.Find(Base(item.Name) + " Wall"); return Building(art, tile, match == null ? 4 : match.Get("wall") - 1, false);
    }

    static string Base(string name) { foreach (string end in new[] { " Wall", " Block", " Brick" }) if (name.EndsWith(end) && !name.EndsWith("Brick Wall")) return name.Substring(0, name.Length - end.Length); return name; }

    // The block that goes with a wall.
    static int Partner(Item wall, Wiki wiki)
    {
        string name = Base(wall.Name); if (name.EndsWith(" Wall")) name = name.Substring(0, name.Length - 5);
        foreach (string s in new[] { name, name + " Block", name + " Brick" }) { Item i = wiki.Find(s); Placed p; if (i != null && wiki.Tiles.TryGetValue(i.Id, out p) && p.Block && p.Solid) return i.Get("tile") - 1; }
        return 30;
    }

    static Sprite Blank(int w, int h) { Sprite s = new Sprite { W = w, H = h, Pixels = new int[w * h] }; for (int i = 0; i < s.Pixels.Length; i++) s.Pixels[i] = unchecked((int)0xFF0B0A12); return s; }

    // Brightest at the lights, fading with distance, the way torches light a cave.
    static void Light(Sprite s, double dark, double reach, double warm, params double[] lights)
    {
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++)
        {
            double b = 0; for (int i = 0; i < lights.Length; i += 2) { double dx = x - lights[i], dy = (y - lights[i + 1]) * 1.25; b = Math.Max(b, 1 - Math.Sqrt(dx * dx + dy * dy) / reach); }
            b = b < 0 ? 0 : b; b = b * b * (3 - 2 * b); double f = dark + (1.06 - dark) * b, cool = 1 - warm * b; int at = y * s.W + x, q = s.Pixels[at];
            s.Pixels[at] = unchecked((int)0xFF000000) | (int)Math.Min(255, (q >> 16 & 255) * f) << 16 | (int)Math.Min(255, (q >> 8 & 255) * f * (1 - (1 - cool) * .4)) << 8 | (int)Math.Min(255, (q & 255) * f * cool);
        }
    }

    static void Torch(Sprite s, Art a, int x, int y) { Art.Paste(s, Art.Cut(a.Sheet("Tiles_4"), 0, 0, 20, 20), x - 2, y - 2); }

    // ---- a cave with a patch of the block, some of it in the floor and some overhead

    static Sprite Cave(Art a, int tile, int ground, int wall)
    {
        Sprite s = Blank(Wide, High); Random r = new Random(tile * 7 + 1); double mid = Columns / 2.0, p1 = r.NextDouble() * 6, p2 = r.NextDouble() * 6;
        if (wall > 0) Art.Paste(s, a.Wall(wall, Columns, Rows, 0x9A9A9A), 0, 0);
        Func<int, double> top = x => 2 + .9 * Math.Sin(x * .42 + p1) + .7 * Math.Sin(x * .9 + p2) + Math.Max(0, Math.Abs(x + .5 - mid) - 17) * .5, low = x => Rows - 3.4 + .8 * Math.Sin(x * .33 + p2) + .5 * Math.Sin(x * .8 + p1) - Math.Max(0, Math.Abs(x + .5 - mid) - 17) * .5;
        Func<int, int, bool> solid = (x, y) => y < top(x) || y >= low(x);
        // the patch: a big round one low down, another above, and a few loose blocks
        HashSet<int> loose = new HashSet<int>(); if (tile != ground) for (int i = 0; i < 26; i++) { int x = r.Next(Columns), y = r.Next(Rows); loose.Add(y * Columns + x); loose.Add(y * Columns + x + 1); }
        Func<int, int, bool> patch = (x, y) => { if (tile == ground) return true; double dx = (x + .5 - mid) / 11.5, dy = (y + .5 - Rows) / 5.4, ex = (x + .5 - mid - 9) / 8.5, ey = (y + .5) / 3.4, wave = .18 * Math.Sin(x * 1.3 + p1) + .12 * Math.Sin(y * 2.1 + x * .7); return dx * dx + dy * dy < 1 + wave || ex * ex + ey * ey < 1 + wave || loose.Contains(y * Columns + x); };
        if (tile != ground) Art.Blocks(s, a.Sheet("Tiles_" + ground), (x, y) => solid(x, y) && (x < 0 || x >= Columns || y < 0 || y >= Rows || !patch(x, y)), Columns, Rows, 0, 0, r);
        Art.Blocks(s, a.Sheet("Tiles_" + tile), (x, y) => solid(x, y) && (patch(x, y) || y < 0 || y >= Rows), Columns, Rows, 0, 0, r);
        int tx = Columns / 2 - 8, ty = Rows / 2; while (ty < Rows - 1 && !solid(tx, ty + 1)) ty++; int ux = Columns / 2 + 11, uy = Rows / 2; while (uy < Rows - 1 && !solid(ux, uy + 1)) uy++;
        Torch(s, a, tx * 16, ty * 16); Torch(s, a, ux * 16, uy * 16); Light(s, .16, 330, .22, tx * 16 + 8, ty * 16, ux * 16 + 8, uy * 16, Wide / 2, High / 2); return s;
    }

    // ---- plants, crystals and the like where they grow

    static Sprite Wild(Art a, string[] how, int seed)
    {
        Sprite s = Blank(Wide, High); Random r = new Random(seed); int ground = int.Parse(how[0]), wall; bool cave = int.TryParse(how[1], out wall); int[] what = how[3].Split(':').Select(int.Parse).ToArray(); double p = r.NextDouble() * 6; int mid = Columns / 2;
        if (cave) Art.Paste(s, a.Wall(wall, Columns, Rows, 0xA0A0A0), 0, 0);
        else
        {
            int[] o = outdoors[how[1]]; for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++) { double f = y / (double)High; int c = unchecked((int)0xFF000000); for (int b = 0; b <= 16; b += 8) c |= (int)((o[0] >> b & 255) * (1 - f) + (o[1] >> b & 255) * f) << b; s.Pixels[y * Wide + x] = c; }
            if (o[2] >= 0) { Sprite far = a.Sheet("Background_" + o[2]); for (int x = -(far.W - (Wide - far.W) / 2 % far.W); x < Wide; x += far.W) Art.Paste(s, far, x, o[3], .8); }
        }
        int[] floor = Enumerable.Range(0, Columns).Select(x => (int)Math.Round(Rows - 3 + 1.1 * Math.Sin((x / 6) * 1.9 + p))).ToArray();
        Art.Blocks(s, a.Sheet("Tiles_" + ground), (x, y) => y >= floor[Math.Max(0, Math.Min(Columns - 1, x))] || cave && y < 1.6 + Math.Sin(x * .4 + p) + .6 * Math.Sin(x * .9), Columns, Rows, 0, 0, r);
        int wide = (what[2] + 15) / 16, next = 1; Action<int, int, int, int, int> stand = (tile, column, x, w, h) => { Sprite one = w == 32 ? a.Furniture("Tiles_" + tile, column * 36, 0, 2, 2) : Art.Cut(a.Sheet("Tiles_" + tile), column * (w + 2), 0, w, h); Art.Paste(s, one, x * 16 - (w == 26 ? 5 : 0), floor[x] * 16 - h + (h == 16 ? 0 : 2)); };
        for (int x = 0; x < Columns - 1; x++)
        {
            bool flat = wide == 1 || floor[x] == floor[x + 1]; if (x >= next && flat && r.Next(3) == 0) { stand(what[0], what[1] < 0 ? r.Next(-what[1]) : what[1], x, what[2], what[3]); x += wide - 1; next = x + (wide == 1 ? 3 : 7); }
            else if (how[2] != "0" && r.Next(5) < 3) stand(int.Parse(how[2]), r.Next(6), x, 16, 20);
        }
        if (cave) { int tx = mid - 9, ux = mid + 8; Torch(s, a, tx * 16, 3 * 16); Torch(s, a, ux * 16, 3 * 16); Light(s, .3, 400, .12, tx * 16 + 8, 60, ux * 16 + 8, 60, Wide / 2, High / 2); } return s;
    }

    // ---- a building with thick corners, a roof and windows of wall

    static Sprite Building(Art a, int tile, int wall, bool showWall)
    {
        Sprite s = Blank(Wide, High); Random r = new Random(tile + 3); int mid = Columns / 2; int[] posts = { mid - 27, mid - 16, mid - 5, mid + 4, mid + 15, mid + 26 };
        Art.Paste(s, a.Wall(Math.Max(1, wall), Columns, Rows, showWall ? 0xFFFFFF : 0xA8A8A8), 0, 0);
        int thick = showWall ? 1 : 2; Func<int, int, bool> solid = (x, y) => y < (showWall ? 1 : 2) || y >= Rows - thick || !showWall && posts.Any(q => x >= q && x < q + 2) || showWall && (x < mid - 21 || x >= mid + 21) && (x + 400 - mid) % 14 < 2;
        if (!showWall) { Func<int, int, bool> plain = solid; solid = (x, y) => plain(x, y) || y == 2 && posts.Any(q => x >= q - 1 && x < q + 3) || y == Rows - 3 && x >= mid - 3 && x < mid + 4 || y == Rows - 4 && x >= mid - 1 && x < mid + 2; } // brackets, and a step in the middle
        Art.Blocks(s, a.Sheet("Tiles_" + tile), solid, Columns, Rows, 0, 0, r); int ty = (Rows - 3) * 16 - 26;
        foreach (int x in new[] { mid - 10, mid + 9 }) Art.Paste(s, Art.Cut(a.Sheet("Tiles_4"), 0, 0, 20, 20), x * 16 - 2, ty);
        Light(s, .3, 420, .14, (mid - 10) * 16 + 8, ty, (mid + 9) * 16 + 8, ty, Wide / 2, High / 2); return s;
    }

    static Sprite Hanging(Art a, int tile)
    {
        Sprite s = Blank(Wide, High); Random r = new Random(tile); int mid = Columns / 2; Art.Paste(s, a.Wall(4, Columns, Rows, 0x8A8A8A), 0, 0);
        Art.Blocks(s, a.Sheet("Tiles_30"), (x, y) => y < 1 || y >= Rows - 1, Columns, Rows, 0, 0, r);
        Art.Blocks(s, a.Sheet("Tiles_" + tile), (x, y) => y >= 1 && y < Rows - 2 && (x == mid - 9 || x == mid + 8 && y < Rows - 4 || x >= mid - 3 && x < mid + 3 && y < 5 + (x + mid) % 3), Columns, Rows, 0, 0, r);
        Light(s, .3, 420, .1, Wide / 2, High / 2); return s;
    }

    static Sprite Platforms(Art a, Placed p)
    {
        Sprite s = Blank(Wide, High); int mid = Columns / 2; Random r = new Random(1); Art.Paste(s, a.Wall(4, Columns, Rows, 0x8A8A8A), 0, 0); Sprite sheet = a.Sheet("Tiles_19");
        Art.Blocks(s, a.Sheet("Tiles_30"), (x, y) => y >= Rows - 1 || x < mid - 14 || x >= mid + 14, Columns, Rows, 0, 0, r);
        foreach (int y in new[] { 3, 7 }) for (int x = mid - 14; x < mid + 14; x++) Art.Paste(s, Art.Cut(sheet, 0, p.Y, 16, 16), x * 16, y * 16);
        Light(s, .3, 420, .1, Wide / 2, High / 2); return s;
    }

    // How far apart the styles of a piece of furniture are on its sheet: the largest step that reaches all of them.
    static readonly Dictionary<int, int> steps = new Dictionary<int, int>();
    public static int Step(Wiki wiki, int tile)
    {
        lock (steps)
        {
            if (steps.Count == 0) foreach (KeyValuePair<int, Placed> t in wiki.Tiles) { Item i; if (t.Value.Block || !wiki.Items.TryGetValue(t.Key, out i)) continue; int n = i.Get("tile") - 1, a, b = t.Value.Y; steps.TryGetValue(n, out a); while (b != 0) { int c = a % b; a = b; b = c; } steps[n] = a; }
            int s; return steps.TryGetValue(tile, out s) ? s : 0;
        }
    }

    // ---- a room at twice the size, with the Guide to show how big things are

    public static Sprite Piece(Art a, int tile, Placed p, int step = 0)
    {
        Sprite sheet = a.Sheet("Tiles_" + tile), r = new Sprite { W = p.Wide * 16, H = p.CellH.Take(p.High).Sum() }; r.Pixels = new int[r.W * r.H]; int left = p.X, from = p.Y, to = 0;
        // Newer styles didn't fit on the long side of a sheet, so they carry on in the next row or column.
        int across = p.Wide * (p.CellW + p.Gap), down = r.H + p.High * p.Gap, row = (sheet.W + p.Gap) / across * across, tall = step > 0 ? step : down, column = (sheet.H + p.Gap) / tall * tall;
        if (tile == 617) left = 0; else if (row > 0 && left >= row) { from += left / row * down; left %= row; } else if (column > 0 && from >= column) { int turns = from / column; left += turns * (sheet.W + p.Gap) / (turns + 1) / across * across; from %= column; }
        for (int j = 0; j < p.High && j < p.CellH.Length; j++) { for (int i = 0; i < p.Wide; i++) Art.Paste(r, Art.Cut(sheet, left + i * (p.CellW + p.Gap), from, Math.Min(p.CellW, 16), p.CellH[j]), i * 16, to); from += p.CellH[j] + p.Gap; to += p.CellH[j]; }
        if (tile == 617) Art.Paste(r, Art.Cut(a.Sheet("Extra_198"), 0, p.X / 54 * 50, 50, 50), -1, -4); // the trophy floats over its stand
        return r;
    }

    static readonly string[] simple = { "Daybloom Planter Box", "Moonglow Planter Box", "Deathweed Planter Box", "", "Blinkroot Planter Box", "Waterleaf Planter Box", "Shiverthorn Planter Box", "Fireblossom Planter Box", "", "", "Dart Trap", "Super Dart Trap", "Flame Trap", "Spiky Ball Trap", "Spear Trap", "Venom Dart Trap" };
    static Sprite Room(Art a, Item item, int tile, Placed p, int apart)
    {
        int plain = Array.FindIndex(simple, x => x == item.Name); if (item.Name == "Deathweed Planter Box" && item.Key.Contains("Crim")) plain++;
        if (plain >= 0) p = new Placed { Y = plain % 10 * 18, Wide = plain < 10 ? 3 : 1, High = 1, CellW = 16, Gap = 2, CellH = new[] { 16 } }; // blocks whose style isn't part of the game's furniture list
        Sprite piece = Piece(a, tile, p, apart); if (!piece.Pixels.Any(q => (q >> 24 & 255) > 40)) return null;
        int zoom = p.High > 4 ? 1 : 2, w = Wide / zoom, h = High / zoom; Sprite s = Blank(w, h); int columns = w / 16 + 1, rows = h / 16 + 1, floor = h - 16; Random r = new Random(2);
        Art.Paste(s, a.Wall(4, columns, rows, 0xB4A8A0), 0, 0); Art.Blocks(s, a.Sheet("Tiles_30"), (x, y) => y >= 0, columns, 1, 0, floor, r);
        bool roof = p.Stands == 1; if (roof || zoom == 1) Art.Blocks(s, a.Sheet("Tiles_30"), (x, y) => y < 1, columns, 1, 0, roof ? 0 : -8, r); // something to hang from
        int copies = p.Wide * p.High <= 2 ? 3 : p.Wide <= 2 && p.High <= 3 ? 2 : 1, step = Math.Max(48, p.Wide * 16 + 32), x0 = w / 2 - (copies - 1) * step / 2 - piece.W / 2;
        int y0 = p.Stands == 2 ? Math.Max(4, (floor - piece.H) / 2 - 4) : roof ? 16 + p.Drop : floor - piece.H + (p.CellH[p.CellH.Length - 1] > 16 ? 2 : 0) + p.Drop; if (p.Stands == 0 && p.Drop < 0) y0 = floor - piece.H;
        for (int c = 0; c < copies; c++) Art.Paste(s, piece, x0 + c * step, y0);
        Sprite guide = a.Sprites("NPC_22", 26)[0]; Art.Paste(s, guide, x0 - 74, floor - guide.H + 2); Light(s, .34, 460 / zoom, .08, w / 2, h / 2); return zoom == 1 ? s : Twice(s);
    }

    static Sprite Twice(Sprite s)
    {
        Sprite r = new Sprite { W = s.W * 2, H = s.H * 2, Pixels = new int[s.W * s.H * 4] }; for (int y = 0; y < r.H; y++) for (int x = 0; x < r.W; x++) r.Pixels[y * r.W + x] = s.Pixels[y / 2 * s.W + x / 2]; return r;
    }
}
