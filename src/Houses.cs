// The example houses of the NPCs tab: drawn from plans made of letters, with everything they take counted from the same plan.
using System;
using System.Collections.Generic;
using System.Linq;

// "#" is a block, "=" a platform, "." a background wall, "|" more of the door above it, " " outside. Any other letter is the top left corner of a piece of furniture.
public class Plan
{
    public string Name, About, Sky, Block = "Wood", Wall = "Wood Wall", Step = "Wood Platform"; public int Ground = 2, Rooms = 1; public string[] Rows; public Dictionary<char, string> Things = new Dictionary<char, string>(); public int[] Folk = new int[0]; // Folk: who stands inside, as npc, column, row
    public int Wide { get { return Rows[0].Length; } } public int High { get { return Rows.Length; } }
    public char At(int x, int y) { return x < 0 || y < 0 || y >= High || x >= Wide ? ' ' : Rows[y][x]; }
    public bool Frame(int x, int y) { char c = At(x, y); return c == '#' || c == '=' || c == '|' || Door(c); }
    public bool Door(char c) { string s; return Things.TryGetValue(c, out s) && s.EndsWith("Door"); }

    // What to have ready, the most first.
    public List<Need> Takes(Wiki wiki)
    {
        List<Need> all = new List<Need>(); Action<string, int> add = (name, n) => { if (n > 0) all.Add(new Need { Item = wiki.Find(name), Count = n }); }; string cells = string.Concat(Rows);
        add(Block, cells.Count(c => c == '#')); add(Wall, cells.Count(c => c == '.' || Things.ContainsKey(c) && !Door(c))); add(Step, cells.Count(c => c == '=')); foreach (KeyValuePair<char, string> t in Things) add(t.Value, cells.Count(c => c == t.Key)); return all;
    }

    // The same, down to what you chop and dig.
    public Dictionary<Item, int> Raw(Wiki wiki)
    {
        Dictionary<Item, int> sum = new Dictionary<Item, int>(); Action<Item, int> need = null;
        need = (i, n) => { Recipe r = i.Name.EndsWith("Wood") || i.Name.EndsWith(" Block") ? null : wiki.Main(i) ?? wiki.Recipes(i).FirstOrDefault(); if (r == null) { int had; sum.TryGetValue(i, out had); sum[i] = had + n; return; } int times = (n + r.Count - 1) / r.Count; foreach (Need x in r.Needs) need(x.Item, x.Count * times); };
        foreach (Need n in Takes(wiki)) need(n.Item, n.Count); return sum;
    }

    static readonly string[] Tables = { "Table", "Work Bench", "Bookcase", "Dresser", "Bathtub", "Piano" }, Seats = { "Chair", "Bed", "Sofa", "Toilet", "Bench" }, Lights = { "Torch", "Lantern", "Lamp", "Candle", "Chandelier", "Fireplace" };
    // What the game would complain about, room by room. Empty when everyone could move in.
    public List<string> Wrong()
    {
        List<string> bad = new List<string>(); HashSet<int> seen = new HashSet<int>(); int rooms = 0;
        for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++)
        {
            if (At(x, y) == ' ' || Frame(x, y) || seen.Contains(y * Wide + x)) continue; rooms++; string room = "room " + rooms + ": "; Queue<int> next = new Queue<int>(); HashSet<int> inside = new HashSet<int>(), edge = new HashSet<int>(); List<string> has = new List<string>(); next.Enqueue(y * Wide + x); bool open = false;
            while (next.Count > 0)
            {
                int at = next.Dequeue(), u = at % Wide, v = at / Wide; if (!inside.Add(at)) continue; string thing; if (Things.TryGetValue(At(u, v), out thing)) has.Add(thing);
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int a = u + dx, b = v + dy; if (At(a, b) == ' ') { open |= dx == 0 || dy == 0; continue; } if (Frame(a, b)) edge.Add(b * Wide + a); else if (dx == 0 || dy == 0) next.Enqueue(b * Wide + a); }
            }
            seen.UnionWith(inside); int size = inside.Count + edge.Count; if (open) bad.Add(room + "has a hole"); if (size < 60 || size >= 750) bad.Add(room + "is " + size + " tiles");
            if (!has.Any(h => Tables.Any(h.Contains))) bad.Add(room + "no table"); if (!has.Any(h => Seats.Any(h.EndsWith))) bad.Add(room + "no chair"); if (!has.Any(h => Lights.Any(h.Contains))) bad.Add(room + "no light");
            if (!edge.Any(e => At(e % Wide, e / Wide) != '#')) bad.Add(room + "no way in"); if (!inside.Any(i => { int u = i % Wide, v = i / Wide; return At(u, v + 1) == '#' && At(u - 1, v + 1) == '#' && At(u + 1, v + 1) == '#' && Enumerable.Range(0, 3).All(k => inside.Contains((v - k) * Wide + u)); })) bad.Add(room + "nowhere to stand");
        }
        if (rooms != Rooms) bad.Add(rooms + " rooms instead of " + Rooms); return bad;
    }
}

public static class Houses
{
    static Dictionary<char, string> Kit(string s) { return s.Split(';').ToDictionary(x => x.Trim()[0], x => x.Trim().Substring(2)); }

    public static readonly Plan[] All =
    {
        new Plan { Name = "Your first house", About = "Twelve blocks wide and eight high, with room to spare. The roof is only for looks.", Sky = "forest", Ground = 2, Folk = new[] { 22, 8, 9 }, Things = Kit("D Wooden Door;t Torch;T Wooden Table;c Wooden Chair"), Rows = new[] {
            "      ##      ",
            "    ######    ",
            "  ##########  ",
            " ############ ",
            " #..........# ",
            " #..........# ",
            " #....t.....# ",
            " D..........D ",
            " |cT........| ",
            " |..........| ",
            " ############ " } },
        new Plan { Name = "A tower for the whole town", Rooms = 4, About = "The same small room over and over. Platforms in the floors are the way in and the way up, so only the ground floor needs doors.", Sky = "forest", Ground = 2, Folk = new[] { 17, 7, 17, 18, 16, 17, 38, 7, 9, 20, 16, 9 }, Things = Kit("D Wooden Door;t Torch;w Work Bench;c Wooden Chair"), Rows = new[] {
            "     ##############     ",
            "   ##################   ",
            " ###################### ",
            " #.........##.........# ",
            " #.........##.........# ",
            " #...t.....##.....t...# ",
            " #.........##.........# ",
            " #.........##.........# ",
            " #c........##........c# ",
            " #.w.......##.....w...# ",
            " ########==##==######## ",
            " #.........##.........# ",
            " #.........##.........# ",
            " #...t.....##.....t...# ",
            " #.........##.........# ",
            " D.........##.........D ",
            " |..c......##......c..| ",
            " |....w....##....w....| ",
            " ###################### " } },
        new Plan { Name = "A room underground", Block = "Gray Brick", Wall = "Gray Brick Wall", About = "Dig out the space, then put your own walls over the rock behind it. The walls that caves come with don't count. You drop in through the platforms on top.", Sky = "cave", Ground = 1, Folk = new[] { 107, 8, 7 }, Things = Kit("t Torch;w Work Bench;c Wooden Chair"), Rows = new[] {
            " #####===##### ",
            " #...........# ",
            " #...........# ",
            " #..t.....t..# ",
            " #...........# ",
            " #...........# ",
            " #c..........# ",
            " #..w........# ",
            " ############# " } },
        new Plan { Name = "A cabin in the snow", Block = "Boreal Wood", Wall = "Boreal Wood Wall", Step = "Boreal Wood Platform", About = "Any biome works the same way. The Mechanic and the Cyborg feel at home here.", Sky = "snow", Ground = 147, Folk = new[] { 124, 9, 10 }, Things = Kit("D Boreal Wood Door;l Boreal Wood Lantern;T Boreal Wood Table;c Boreal Wood Chair;b Bookcase"), Rows = new[] {
            "       ##       ",
            "     ######     ",
            "   ##########   ",
            " ############## ",
            "  #....l.....#  ",
            "  #..........#  ",
            "  #..........#  ",
            "  #.......b..#  ",
            "  D..........D  ",
            "  |cT........|  ",
            "  |..........|  ",
            "  ############  " } },
        new Plan { Name = "A hut by the sea", Block = "Palm Wood", Wall = "Palm Wood Wall", Step = "Palm Wood Platform", About = "On posts, so that the water stays below. The Angler, the Pirate and the Stylist love the Ocean.", Sky = "ocean", Ground = 53, Folk = new[] { 369, 9, 8 }, Things = Kit("D Palm Wood Door;t Coral Torch;T Palm Wood Table;c Palm Wood Chair"), Rows = new[] {
            "     ########     ",
            "   ############   ",
            " ################ ",
            "   #..........#   ",
            "   #..........#   ",
            "   #...t......#   ",
            "   D..........D   ",
            "   |cT........|   ",
            "   |..........|   ",
            "===############===",
            "      #      #    ",
            "      #      #    ",
            "      #      #    " } },
    };

    public const int Wide = 34; // blocks across, as much as the smallest window has room for

    // One picture pixel for each pixel of the game. Slow enough to be called away from the window.
    public static Sprite Draw(Plan p, Wiki wiki, Pictures pictures)
    {
        Art art = new Art(pictures.Loader); bool cave = p.Sky == "cave"; int high = p.High + (cave ? 5 : 4), left = (Wide - p.Wide) / 2, top = 2, floor = top + p.High; Sprite s = new Sprite { W = Wide * 16, H = high * 16, Pixels = new int[Wide * high * 256] }; Random r = new Random(5);
        int[] sky = p.Sky == "snow" ? new[] { 0x3A62B0, 0xB8D4F4, 298 } : p.Sky == "ocean" ? new[] { 0x2F74C8, 0xC4EAF6, 340 } : new[] { 0x3F7FD0, 0xB9E2F7, 328 };
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) { double f = y / (double)s.H; int c = unchecked((int)0xFF000000); for (int b = 0; b <= 16; b += 8) c |= (int)((sky[0] >> b & 255) * (1 - f) + (sky[1] >> b & 255) * f) << b; s.Pixels[y * s.W + x] = c; }
        if (cave) { Art.Paste(s, art.Wall(2, Wide, high, 0x8C8C8C), 0, 0); Art.Blocks(s, art.Sheet("Tiles_1"), (x, y) => p.At(x - left, y - top) == ' ' && !(x >= left + 5 && x < left + 10 && y < top), Wide, high, 0, 0, r, .8); }
        else { Sprite far = art.Sheet("Background_" + sky[2]); if (far.W > 10) for (int x = -120; x < s.W; x += far.W) Art.Paste(s, far, x, Math.Max(-far.H + s.H, p.Sky == "forest" ? s.H - 420 : s.H - 300), .85); Art.Blocks(s, art.Sheet("Tiles_" + p.Ground), (x, y) => y >= floor, Wide, high, 0, 0, r); }

        Item wall = wiki.Find(p.Wall), block = wiki.Find(p.Block), step = wiki.Find(p.Step); Sprite back = art.Wall(wall.Get("wall") - 1, p.Wide, p.High, 0xD8D8D8);
        for (int y = 0; y < p.High; y++) for (int x = 0; x < p.Wide; x++) if (p.At(x, y) != ' ' && p.At(x, y) != '#') Art.Paste(s, Art.Cut(back, x * 16, y * 16, 16, 16), (left + x) * 16, (top + y) * 16);
        Art.Blocks(s, art.Sheet("Tiles_" + (block.Get("tile") - 1)), (x, y) => p.At(x, y) == '#', p.Wide, p.High, left * 16, top * 16, r); Placed flat = wiki.Tiles[step.Id];
        for (int y = 0; y < p.High; y++) for (int x = 0; x < p.Wide; x++)
        {
            if (p.At(x, y) == '=') { Art.Paste(s, Art.Cut(art.Sheet("Tiles_19"), 0, flat.Y, 16, 16), (left + x) * 16, (top + y) * 16); continue; } string name; if (!p.Things.TryGetValue(p.At(x, y), out name)) continue;
            Item i = wiki.Find(name); Placed put = wiki.Tiles[i.Id]; int tile = i.Get("tile") - 1;
            if (tile == 4) Art.Paste(s, Art.Cut(art.Sheet("Tiles_4"), 0, put.Y, 20, 20), (left + x) * 16 - 2, (top + y) * 16 - 2);
            else { Sprite one = InWorld.Piece(art, tile, put, InWorld.Step(wiki, tile)); Art.Paste(s, one, (left + x) * 16, (top + y) * 16 + put.Drop + (put.Stands == 1 ? 0 : put.High * 16 - one.H + (one.H > put.High * 16 ? 2 : 0))); }
        }
        for (int i = 0; i + 2 < p.Folk.Length; i += 3) { Npc n = wiki.Npcs[p.Folk[i]]; Sprite sheet = art.Sheet("NPC_" + n.Type), one = Art.Cut(sheet, 0, 0, sheet.W, sheet.H / n.Frames); Art.Paste(s, one, (left + p.Folk[i + 1]) * 16 - one.W / 2 + 8, (top + p.Folk[i + 2] + (p.Folk[i + 2] == 0 ? 0 : 1)) * 16 - one.H + 2); }
        return s;
    }
}
