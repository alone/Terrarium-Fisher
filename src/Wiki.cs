// What the Wiki and Bosses tabs know. data.txt holds facts taken from the game by tools\ExtractData.cs,
// places.txt and bosses.txt are written by hand. Tooltips and pictures come from the installed game.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class Item
{
    public int Id, Rare, Value;
    public string Name, Key;   // Key is the game's internal name, used to look up the tooltip
    public Dictionary<string, int> Facts = new Dictionary<string, int>();
    public bool Is(string fact) { return Facts.ContainsKey(fact); }
    public int Get(string fact) { int v; return Facts.TryGetValue(fact, out v) ? v : 0; }
    public override string ToString() { return Name; }

    public bool Weapon { get { return Get("dmg") > 0 && !Tool && Get("ammo") == 0 && (Is("melee") || Is("ranged") || Is("magic") || Is("summon")); } }
    public bool Tool { get { return Get("pick") > 0 || Get("axe") > 0 || Get("ham") > 0 || Get("pole") > 0; } }
    public bool Armor { get { return Is("head") || Is("body") || Is("legs"); } }

    public string Kind
    {
        get
        {
            if (Is("bag")) return "Treasure bag";
            if (Get("pick") > 0) return Get("axe") > 0 ? "Pickaxe and axe" : "Pickaxe";
            if (Get("pole") > 0) return "Fishing pole";
            if (Get("ham") > 0) return Get("axe") > 0 ? "Hammer and axe" : "Hammer";
            if (Get("axe") > 0) return "Axe";
            if (Get("ammo") > 0 && Get("dmg") > 0) return "Ammo";
            if (Is("whip")) return "Whip";
            if (Is("sentry")) return "Sentry weapon";
            if (Weapon) return Is("melee") ? "Melee weapon" : Is("ranged") ? "Ranged weapon" : Is("magic") ? "Magic weapon" : "Summon weapon";
            if (Armor) return (Is("vanity") ? "Vanity " : "Armor, ") + (Is("head") ? "head" : Is("body") ? "body" : "legs");
            if (Get("wing") > 0) return "Wings";
            if (Is("acc")) return Is("vanity") ? "Vanity accessory" : "Accessory";
            if (Is("mount")) return "Mount";
            if (Is("quest")) return "Quest fish";
            if (Get("bait") > 0) return "Bait";
            if (Get("life") > 0 || Get("heal") > 0) return "Healing";
            if (Is("cons") && Get("buff") > 0) return "Potion or food";
            if (Is("dye")) return "Dye";
            if (Get("wall") > 0) return "Wall";
            if (Get("tile") > 0) return Name.EndsWith(" Bar") || Name.EndsWith(" Ore") ? "Material" : "Placeable";
            return "Item";
        }
    }

    public string Group
    {
        get
        {
            string k = Kind;
            if (Weapon || k == "Ammo") return "Weapons";
            if (Armor) return "Armor";
            if (Is("acc")) return "Accessories";
            if (Tool || k == "Mount" || k == "Bait") return "Tools";
            if (k == "Healing" || k == "Potion or food") return "Potions";
            if (k == "Wall" || k == "Placeable") return "Building";
            return "Materials";
        }
    }
}

public class Need
{
    public Item Item; public int Count; public string Any; public int[] Others = new int[0]; // Any: the group's name when others will do, such as "Any Wood"
    public string Label { get { return Any ?? Item.Name; } }
}

public class Recipe
{
    public Item Makes; public int Count, Station; public string Extra; public List<Need> Needs = new List<Need>();
}

public class Npc
{
    public int Id, Type, Frames, Head; public string Name, Where; public bool Town, Boss;
    public string[] Life, Damage; public int Defence; // normal, expert, master
}

public class Source
{
    public string Kind, Who, Detail; public double Chance = -1; public Npc Npc; public Item Item;
}

// One line of a crafting tree.
public class Node
{
    public Need Need; public Recipe Recipe; public List<Node> Parts = new List<Node>();
}

public class Wiki
{
    public readonly Dictionary<int, Item> Items = new Dictionary<int, Item>();
    public readonly List<Item> Sorted;
    public readonly Dictionary<int, Npc> Npcs = new Dictionary<int, Npc>();
    public readonly List<int[]> Sets = new List<int[]>();          // head, body, legs
    public readonly List<string> SetText = new List<string>();     // the matching set bonus' key
    public readonly List<Item> Outfits = new List<Item>();         // the developers' own clothes, a rare extra in Hardmode bosses' bags
    readonly Dictionary<string, Item> byName = new Dictionary<string, Item>();
    readonly Dictionary<int, List<Recipe>> makes = new Dictionary<int, List<Recipe>>(), uses = new Dictionary<int, List<Recipe>>();
    readonly Dictionary<int, List<Source>> sources = new Dictionary<int, List<Source>>(), contents = new Dictionary<int, List<Source>>(), drops = new Dictionary<int, List<Source>>();
    readonly Dictionary<int, Item> shimmer = new Dictionary<int, Item>();
    readonly Dictionary<int, string> stations = new Dictionary<int, string>();
    public readonly Dictionary<int, Item> StationItems = new Dictionary<int, Item>();
    readonly Dictionary<string, string> places = new Dictionary<string, string>();
    readonly List<KeyValuePair<string, string>> families = new List<KeyValuePair<string, string>>();

    public static string[] Lines(string resource)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using (StreamReader r = new StreamReader(s, Encoding.UTF8))
            return r.ReadToEnd().Replace("\r", "").Split('\n').Where(l => l != "" && l[0] != '#').ToArray();
    }

    static int N(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }
    static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
    static int[] Ids(string s) { return s == "" ? new int[0] : s.Split(',').Select(N).ToArray(); }
    static void Add<T>(Dictionary<int, List<T>> d, int key, T v) { List<T> l; if (!d.TryGetValue(key, out l)) d[key] = l = new List<T>(); l.Add(v); }
    static List<T> Of<T>(Dictionary<int, List<T>> d, int key) { List<T> l; return d.TryGetValue(key, out l) ? l : new List<T>(); }

    public Wiki()
    {
        Dictionary<int, KeyValuePair<string, HashSet<int>>> groups = new Dictionary<int, KeyValuePair<string, HashSet<int>>>();
        Dictionary<int, List<string>> fish = new Dictionary<int, List<string>>();
        foreach (string line in Lines("data.txt"))
        {
            string[] p = line.Split('\t');
            switch (p[0])
            {
                case "item":
                    Item i = new Item { Id = N(p[1]), Name = p[2], Key = p[3], Rare = N(p[4]), Value = N(p[5]) };
                    foreach (string f in p[7].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int eq = f.IndexOf('=');
                        if (eq < 0) i.Facts[f] = 1; else i.Facts[f.Substring(0, eq)] = N(f.Substring(eq + 1));
                    }
                    Items[i.Id] = i;
                    // Two items can share a name; the useful one wins over a painting or music box.
                    Item had; if (!byName.TryGetValue(i.Name, out had) || had.Get("dmg") == 0 && i.Get("dmg") > 0) byName[i.Name] = i;
                    break;
                case "group": groups[N(p[1])] = new KeyValuePair<string, HashSet<int>>(p[2], new HashSet<int>(Ids(p[3]))); break;
                case "recipe":
                    Recipe r = new Recipe { Makes = Items[N(p[1])], Count = N(p[2]), Station = N(p[5]), Extra = p[6] };
                    if (r.Extra.Contains("Special seed")) break;
                    int[] any = Ids(p[4]);
                    foreach (string part in p[3].Split(','))
                    {
                        string[] kv = part.Split(':'); Item needed = Items[N(kv[0])];
                        int g = any.FirstOrDefault(x => groups[x].Value.Contains(needed.Id) && groups[x].Value.Count > 1);
                        bool grouped = any.Any(x => groups[x].Value.Contains(needed.Id) && groups[x].Value.Count > 1);
                        r.Needs.Add(new Need { Item = needed, Count = N(kv[1]), Any = grouped ? groups[g].Key : null, Others = grouped ? groups[g].Value.ToArray() : new int[0] });
                        foreach (int id in grouped ? groups[g].Value.ToArray() : new[] { needed.Id }) if (!Of(uses, id).Contains(r)) Add(uses, id, r);
                    }
                    Add(makes, r.Makes.Id, r);
                    break;
                case "station":
                    int tile = N(p[1]); Item st; Items.TryGetValue(N(p[3]), out st); StationItems[tile] = st;
                    stations[tile] = StationName(p[2]) ?? (st == null ? p[2] : st.Name);
                    break;
                case "npc":
                    Npc n = new Npc { Id = N(p[1]), Name = p[2], Type = N(p[3]), Frames = N(p[4]), Boss = p[5] == "1", Town = p[6] == "1", Where = p[9], Head = N(p[10]) };
                    string[][] modes = p[8].Split(' ').Select(m => m.Split('/')).ToArray();
                    n.Life = modes.Select(m => m[0]).ToArray(); n.Damage = modes.Select(m => m[1]).ToArray(); n.Defence = N(modes[0][2]);
                    Npcs[n.Id] = n;
                    break;
                case "drop":
                    Npc from; if (!Npcs.TryGetValue(N(p[1]), out from) || !Items.ContainsKey(N(p[2]))) break;
                    Source d = new Source { Kind = "drop", Who = from.Name, Npc = from, Item = Items[N(p[2])], Chance = D(p[5]), Detail = Amount(N(p[3]), N(p[4]), p[6]) };
                    Add(drops, from.Id, d);
                    // Many enemies come in sizes and colours that share a name. Say each thing once, with the best chance.
                    Source same = Of(sources, d.Item.Id).FirstOrDefault(x => x.Kind == "drop" && x.Who == d.Who && x.Detail == d.Detail);
                    if (same == null) Add(sources, d.Item.Id, d); else same.Chance = Math.Max(same.Chance, d.Chance);
                    break;
                case "any": Add(sources, N(p[1]), new Source { Kind = "drop", Who = "Any enemy", Chance = D(p[2]), Detail = p[3] }); break;
                case "fish":
                    string where = Water(p[2], p[3].Split(','));
                    if (where != null && !Of(fish, N(p[1])).Contains(where)) Add(fish, N(p[1]), where);
                    break;
                case "shimmer":
                    Item a = Items[N(p[1])], b = Items[N(p[2])];
                    shimmer[a.Id] = b; Add(sources, b.Id, new Source { Kind = "shimmer", Who = a.Name, Item = a });
                    break;
                case "set": Sets.Add(new[] { N(p[1]), N(p[2]), N(p[3]) }); SetText.Add(p[4]); break;
                case "shop":
                    int shop = N(p[1]); if (shop == 19 || shop >= Keepers.Length) break; // 19 is the Travelling Merchant, below
                    Npc keeper = Npcs[Keepers[shop]];
                    if (!Of(sources, N(p[2])).Any(x => x.Kind == "shop" && x.Npc == keeper))
                        Add(sources, N(p[2]), new Source { Kind = "shop", Who = keeper.Name, Npc = keeper, Detail = Join(Coins(N(p[3])), Stock(p[5].Split(','), N(p[4]))) });
                    break;
                case "travel": Add(sources, N(p[1]), new Source { Kind = "shop", Who = Npcs[368].Name, Npc = Npcs[368], Detail = Join(Coins(Items[N(p[1])].Value), "sometimes in stock") }); break;
                case "bag":
                    Item bag = Items[N(p[1])], inside = Items[N(p[2])]; string amount = Amount(N(p[3]), N(p[4]), p[6] == "Rare" ? "" : p[6]);
                    if (p[6] == "Rare") // all Hardmode bosses' bags share these, so they are kept once
                    {
                        if (Outfits.Contains(inside)) break;
                        Outfits.Add(inside); Add(sources, inside.Id, new Source { Kind = "bag", Who = "the Treasure Bag of any Hardmode boss", Item = bag, Detail = "Part of the developers' outfits, a rare extra" }); break;
                    }
                    Add(sources, inside.Id, new Source { Kind = "bag", Who = bag.Name, Item = bag, Chance = D(p[5]), Detail = amount });
                    Add(contents, bag.Id, new Source { Kind = "bag", Item = inside, Chance = D(p[5]), Detail = amount });
                    break;
            }
        }
        foreach (int id in fish.Keys) foreach (string f in fish[id]) Add(sources, id, new Source { Kind = "fish", Who = "Fishing", Detail = f });
        foreach (string line in Lines("places.txt"))
        {
            string[] p = line.Split('\t');
            foreach (string name in p[0].Split(';').Select(x => x.Trim()))
                if (name.StartsWith("*") || name.EndsWith("*")) families.Add(new KeyValuePair<string, string>(name, p[1])); else places[name] = p[1];
        }
        Sorted = Items.Values.Where(x => !x.Name.StartsWith("ItemName.")).OrderBy(x => char.IsLetter(x.Name[0]) ? 0 : 1).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id).ToList();
        foreach (List<Source> l in sources.Values) l.Sort((x, y) => x.Kind != y.Kind ? string.CompareOrdinal(x.Kind, y.Kind) : y.Chance.CompareTo(x.Chance));
        Progress();
    }

    // ---- before or during Hardmode

    // What the texts say when something has to wait for Hardmode.
    static readonly Regex Late = new Regex("(?<!before )(Hardmode|mechanical boss|The Destroyer|The Twins|Skeletron Prime|Plantera|Golem|Queen Slime|Lunatic Cultist|Moon Lord|Solar Pillar|Martian|Pirate Invasion|Frost Legion|Solar Eclipse|after a Clown|after defeating the Wall of Flesh|Pumpkin Moon|Frost Moon)|the Hallow|Jungle Temple|\\{Strange Plant\\}|\\{Music Box\\}");
    readonly HashSet<int> early = new HashSet<int>(), known = new HashSet<int>();

    // true: only in Hardmode. null: the game's data doesn't say where it comes from.
    public bool? Hardmode(Item i) { return early.Contains(i.Id) ? false : known.Contains(i.Id) ? true : (bool?)null; }

    // An item is early when at least one way to get it is. Recipes depend on other items, so this repeats until nothing changes.
    void Progress()
    {
        HashSet<string> late = new HashSet<string>(); Dictionary<string, bool> fixedItems = new Dictionary<string, bool>();
        foreach (string line in Lines("hardmode.txt"))
        {
            int cut = line.IndexOf(' '); string key = line.Substring(0, cut); string[] names = line.Substring(cut + 1).Split(';').Select(x => x.Trim()).Where(x => x != "").ToArray();
            if (key == "enemies") late.UnionWith(names); else foreach (string n in names) fixedItems[n] = key == "after";
        }
        Func<Source, bool> now = s =>
        {
            if ((s.Detail ?? "").Contains("Before Hardmode")) return true; // a Mimic's early loot, for one
            if (Late.IsMatch(s.Detail ?? "")) return false;
            switch (s.Kind)
            {
                case "bag": case "shimmer": return early.Contains(s.Item.Id);
                case "fish": return true;
                default: return s.Npc == null || !late.Contains(s.Npc.Name) && !late.Any(n => (s.Detail ?? "").Contains("while the " + n + " lives"));
            }
        };
        Func<Recipe, bool> craft = r =>
        {
            Item st; if (StationItems.TryGetValue(r.Station, out st) && st != null && known.Contains(st.Id) && !early.Contains(st.Id)) return false; // altars, for one, aren't made
            return !Late.IsMatch(r.Extra) && r.Needs.All(n => early.Contains(n.Item.Id) || n.Others.Any(early.Contains));
        };
        foreach (Item i in Items.Values)
        {
            string place = Place(i); bool after;
            if (place != null || Recipes(i).Count > 0 || Sources(i).Count > 0) known.Add(i.Id);
            if (fixedItems.TryGetValue(i.Name, out after)) { known.Add(i.Id); if (!after) early.Add(i.Id); }
            else if (i.Name.EndsWith(" Banner") && late.Contains(i.Name.Substring(0, i.Name.Length - 7)) || Outfits.Contains(i)) { }
            else if (place != null && !Late.IsMatch(place)) early.Add(i.Id);
        }
        for (bool more = true; more; )
        {
            more = false;
            foreach (Item i in Items.Values)
                if (!early.Contains(i.Id) && !fixedItems.ContainsKey(i.Name) && (Sources(i).Any(now) || Recipes(i).Any(craft))) { early.Add(i.Id); more = true; }
        }
    }

    public Item Find(string name) { Item i; return byName.TryGetValue(name, out i) ? i : null; }
    public List<Recipe> Recipes(Item i) { return Of(makes, i.Id); }
    public List<Recipe> UsedIn(Item i) { return Of(uses, i.Id); }
    public List<Source> Sources(Item i) { return Of(sources, i.Id); }
    public List<Source> Contents(Item i) { return Of(contents, i.Id); }
    public List<Source> Drops(int npc) { return Of(drops, npc); }
    public Item ShimmersInto(Item i) { Item r; return shimmer.TryGetValue(i.Id, out r) ? r : null; }

    public string Place(Item i)
    {
        string p;
        if (places.TryGetValue(i.Name, out p)) return p;
        foreach (KeyValuePair<string, string> f in families)
            if (f.Key[0] == '*' ? i.Name.EndsWith(f.Key.Substring(1)) : i.Name.StartsWith(f.Key.TrimEnd('*'))) return f.Value;
        return null;
    }

    // ---- crafting

    public string Station(int tile) { string s; return tile < 0 ? "By hand" : stations.TryGetValue(tile, out s) ? s : "Crafting station"; }

    // "at an Ancient Manipulator", or "by hand"
    public string At(Recipe r) { string s = Station(r.Station); return r.Station < 0 ? "by hand" : "at a" + ("AEIOU".IndexOf(s[0]) >= 0 ? "n " : " ") + s; }

    static string StationName(string tile)
    {
        switch (tile)
        {
            case "Anvils": return "Iron or Lead Anvil";
            case "MythrilAnvil": return "Mythril or Orichalcum Anvil";
            case "AdamantiteForge": return "Adamantite or Titanium Forge";
            case "Furnaces": return "Furnace";
            case "WorkBenches": return "Work Bench";
            case "DemonAltar": return "Demon or Crimson Altar";
            case "Bottles": return "Placed Bottle or Alchemy Table";
            case "TinkerersWorkbench": return "Tinkerer's Workshop";
            case "CookingPots": return "Cooking Pot or Cauldron";
            case "Bookcases": return "Bookcase";
            case "Campfire": return "Campfire";
            case "LunarCraftingStation": return "Ancient Manipulator";
            default: return null;
        }
    }

    static readonly string[] Gathered = { "Mine ", "Chop ", "Dig ", "Grows ", "Catch ", "Falls ", "Break ", "Cut ", "Lies ", "Forms ", "Dropped ", "Shake " };

    // The recipe to show in trees. Null for things you gather, and for recipes that only turn something back
    // (platforms into wood, or coins into smaller coins), which would send the tree in circles.
    public Recipe Main(Item i)
    {
        string place = Place(i);
        if (place != null && Gathered.Any(place.StartsWith)) return null;
        List<Recipe> all = Recipes(i);
        return all.FirstOrDefault(r => !r.Needs.Any(n => n.Item == i || Recipes(n.Item).Any(back => back.Needs.Any(x => x.Item == i)))) ;
    }

    public Node Tree(Item item, int count) { return Grow(new Need { Item = item, Count = count }, new HashSet<int>()); }

    Node Grow(Need need, HashSet<int> above)
    {
        Node n = new Node { Need = need };
        Recipe r = above.Count > 12 ? null : Main(need.Item);
        if (r == null || !above.Add(need.Item.Id)) return n;
        if (!r.Needs.Any(x => above.Contains(x.Item.Id)))
        {
            n.Recipe = r;
            int times = (need.Count + r.Count - 1) / r.Count;
            foreach (Need part in r.Needs) n.Parts.Add(Grow(new Need { Item = part.Item, Count = part.Count * times, Any = part.Any }, above));
        }
        above.Remove(need.Item.Id);
        return n;
    }

    // Everything you have to gather for a tree, counting what's left over from recipes that make several.
    public List<Need> Raw(Item item, int count)
    {
        Dictionary<int, Need> raw = new Dictionary<int, Need>(); Dictionary<int, int> spare = new Dictionary<int, int>();
        Gather(new Need { Item = item, Count = count }, raw, spare, new HashSet<int>());
        return raw.Values.OrderByDescending(n => n.Count).ThenBy(n => n.Label).ToList();
    }

    void Gather(Need need, Dictionary<int, Need> raw, Dictionary<int, int> spare, HashSet<int> above)
    {
        int id = need.Item.Id, left; spare.TryGetValue(id, out left);
        int used = Math.Min(left, need.Count), want = need.Count - used; spare[id] = left - used;
        if (want == 0) return;
        Recipe r = above.Count > 12 ? null : Main(need.Item);
        if (r == null || r.Needs.Any(x => above.Contains(x.Item.Id)) || !above.Add(id))
        {
            Need sum; if (!raw.TryGetValue(id, out sum)) raw[id] = sum = new Need { Item = need.Item, Any = need.Any };
            sum.Count += want; return;
        }
        int times = (want + r.Count - 1) / r.Count;
        spare[id] += times * r.Count - want;
        foreach (Need part in r.Needs) Gather(new Need { Item = part.Item, Count = part.Count * times, Any = part.Any }, raw, spare, above);
        above.Remove(id);
    }

    // ---- wording

    static string Join(string a, string b) { return a == "" ? b : b == "" ? a : a + ", " + b; }
    static string Amount(int lo, int hi, string when) { return Join(hi <= 1 ? "" : lo == hi ? lo + " at a time" : lo + " to " + hi, when); }

    public static string Percent(double chance)
    {
        double p = chance * 100;
        return p >= 99.95 ? "Always" : p.ToString(p >= 10 ? "0" : p >= 1 ? "0.#" : "0.##", CultureInfo.InvariantCulture) + "%";
    }

    public static string Coins(int copper)
    {
        if (copper < 0) return -copper + (copper == -1 ? " Defender Medal" : " Defender Medals");
        List<string> parts = new List<string>();
        int[] size = { 1000000, 10000, 100, 1 }; string[] name = { "platinum", "gold", "silver", "copper" };
        for (int i = 0; i < 4; i++) { if (copper / size[i] > 0) parts.Add(copper / size[i] + " " + name[i]); copper %= size[i]; }
        return string.Join(" ", parts);
    }

    static readonly int[] Keepers = { 0, 17, 19, 20, 38, 54, 107, 108, 124, 142, 160, 178, 207, 208, 209, 227, 228, 229, 353, 368, 453, 550, 588, 633, 663, 227 };
    static readonly string[] Moons = { "full moon", "waning gibbous", "third quarter", "waning crescent", "new moon", "waxing crescent", "first quarter", "waxing gibbous" };
    static readonly Dictionary<string, string> StockWords = new Dictionary<string, string>
    {
        { "hardMode", "in Hardmode" }, { "!hardMode", "before Hardmode" }, { "dayTime", "by day" }, { "!dayTime", "at night" }, { "bloodMoon", "during a Blood Moon" }, { "eclipse", "during a Solar Eclipse" },
        { "xMas", "at Christmas" }, { "halloween", "at Halloween" }, { "raining", "when it rains" }, { "crimson", "in Crimson worlds" }, { "!crimson", "in Corruption worlds" },
        { "downedBoss1", "after Eye of Cthulhu" }, { "downedBoss2", "after the Corruption or Crimson boss" }, { "downedBoss3", "after Skeletron" }, { "downedSlimeKing", "after King Slime" }, { "downedQueenBee", "after Queen Bee" },
        { "downedQueenSlime", "after Queen Slime" }, { "downedMechBossAny", "after any mechanical boss" }, { "downedMechBoss1", "after The Destroyer" }, { "downedMechBoss2", "after The Twins" }, { "downedMechBoss3", "after Skeletron Prime" },
        { "downedPlantBoss", "after Plantera" }, { "downedGolemBoss", "after Golem" }, { "downedAncientCultist", "after Lunatic Cultist" }, { "downedMoonlord", "after Moon Lord" }, { "downedTowerSolar", "after the Solar Pillar" },
        { "downedMartians", "after the Martian Madness" }, { "downedPirates", "after a Pirate Invasion" }, { "downedFrost", "after the Frost Legion" }, { "downedClown", "after a Clown" },
        { "ZoneJungle", "in the Jungle" }, { "ZoneSnow", "in the Snow biome" }, { "ZoneGraveyard", "in a Graveyard" }, { "ZoneHallow", "in the Hallow" }, { "ZoneDesert", "in the Desert" }, { "ZoneCorrupt", "in the Corruption" },
        { "ZoneCrimson", "in the Crimson" }, { "ZoneGlowshroom", "in a Glowing Mushroom biome" }, { "ZoneBeach", "at the Ocean" }, { "ZoneSkyHeight", "high in the sky" }, { "ZoneUnderworldHeight", "in the Underworld" },
    };

    string Stock(string[] needs, int seen)
    {
        List<string> words = new List<string>();
        foreach (string n in needs)
        {
            string w;
            if (StockWords.TryGetValue(n, out w)) words.Add(w);
            else if (n.StartsWith("npc:")) words.Add("while the " + Npcs[N(n.Substring(4))].Name + " lives in your world");
            else if (n.StartsWith("moon:"))
            {
                int mask = N(n.Substring(5)); List<string> on = Enumerable.Range(0, 8).Where(m => (mask >> m & 1) == 1).Select(m => Moons[m]).ToList();
                words.Add(on.Count > 4 ? "depends on the moon" : "during " + string.Join(", ", on));
            }
        }
        if (words.Count == 0 && seen < 470) words.Add("not always in stock");
        return string.Join(", ", words);
    }

    static readonly Dictionary<string, string> WaterWords = new Dictionary<string, string>
    {
        { "InLava", "in lava" }, { "CanFishInLava", "" }, { "Crate", "" }, { "EarlyMode", "before Hardmode" }, { "HardMode", "in Hardmode" }, { "InHoney", "in honey" }, { "QuestFishCondition", "on the day the Angler asks for it" },
        { "Junk", "junk catch when your fishing power is low" }, { "Dungeon", "in the Dungeon" }, { "Beach", "at the Ocean" }, { "Ocean", "at the Ocean" }, { "Corruption", "in the Corruption" }, { "Crimson", "in the Crimson" }, { "Hallow", "in the Hallow" },
        { "Jungle", "in the Jungle" }, { "Snow", "in the Snow biome" }, { "TrueSnow", "in the Snow biome" }, { "TrueDesert", "in the Desert" }, { "Desert", "in the Desert" }, { "RolledHallowDesert", "in the Hallow" }, { "GlowingMushrooms", "in a Glowing Mushroom biome" },
        { "Height0", "high in the sky" }, { "Height1", "on the surface" }, { "Height3", "in the caverns" }, { "Height1And2", "on the surface or just below" }, { "HeightAbove1", "underground" }, { "HeightAbove2", "in the caverns" },
        { "HeightUnder2", "on the surface or in the sky" }, { "HeightAboveAnd1", "" }, { "UnderRockLayer", "in the caverns" }, { "BloodMoon", "during a Blood Moon" }, { "DidNotUseCombatBook", "until you've used one" }, { "Water1000", "in a very large lake" }, { "", "" },
    };

    static string Water(string rarity, string[] conditions)
    {
        List<string> words = new List<string>();
        foreach (string c in conditions)
        {
            string w; if (!WaterWords.TryGetValue(c, out w)) return null; // only in secret seeds
            if (w != "" && !words.Contains(w)) words.Add(w);
        }
        string r = Regex.Replace(rarity, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
        if (r == "" || conditions.Contains("Junk")) r = conditions.Contains("Junk") ? "" : "any rarity";
        string text = Join(r == "any rarity" ? "" : r, words.Count == 0 ? "anywhere" : string.Join(", ", words));
        return char.ToUpper(text[0]) + text.Substring(1);
    }
}

// Tooltips and set bonuses, read from the installed game.
public class GameText
{
    readonly Dictionary<string, string> text = new Dictionary<string, string>();

    public GameText(GameInfo info)
    {
        foreach (string file in new[] { "en-US.json", "en-US.Items.json", "en-US.Game.json" }) Parse(Encoding.UTF8.GetString(info.Resource("Content." + file)), text);
    }

    // The game's files have trailing commas and comments, so this reads just the names, strings and braces.
    public static void Parse(string json, Dictionary<string, string> into)
    {
        Stack<string> path = new Stack<string>();
        foreach (Match m in Regex.Matches(json, "\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:\\s*(?:(\\{)|\"((?:[^\"\\\\]|\\\\.)*)\")|(\\})"))
        {
            if (m.Groups[4].Success) { if (path.Count > 0) path.Pop(); }
            else if (m.Groups[2].Success) path.Push(m.Groups[1].Value);
            else into[string.Join(".", path.Reverse().Concat(new[] { m.Groups[1].Value }))] = Regex.Unescape(m.Groups[3].Value);
        }
    }

    string Get(string key, int depth)
    {
        string s; if (depth > 4 || key == null || !text.TryGetValue(key, out s)) return "";
        s = Regex.Replace(s, "\\{\\$([\\w.]+)(?:@\\d+)?\\}", m => Get(m.Groups[1].Value, depth + 1));
        s = s.Replace("<right>", "Right-click").Replace("<left>", "Left-click");
        s = Regex.Replace(s, "\\[c/\\w+:([^\\]]*)\\]", "$1");
        // Lines that need a live value, such as the player's own key bindings, read oddly without it.
        return string.Join("\n", s.Split('\n').Where(l => !Regex.IsMatch(l, "\\{[^}]*\\}")).Select(l => l.Trim()).Where(l => l != ""));
    }

    public string Tooltip(Item i) { return Get("ItemTooltip." + i.Key, 0); }
    public string SetBonus(string key) { return Get(key, 0); }
}

// Pictures from the installed game, loaded when first shown and then kept.
public class Pictures
{
    public readonly SpriteLoader Loader;
    readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    readonly Dictionary<string, BitmapSource> images = new Dictionary<string, BitmapSource>();
    public Pictures(string exe) { if (exe != null) Loader = new SpriteLoader(exe); }

    Sprite Sprite(string key, Func<Sprite> load)
    {
        lock (sprites)
        {
            Sprite s;
            if (!sprites.TryGetValue(key, out s)) sprites[key] = s = Loader == null ? null : load();
            return s;
        }
    }

    BitmapSource Image(string key, Sprite s)
    {
        lock (images)
        {
            BitmapSource b;
            if (!images.TryGetValue(key, out b)) images[key] = b = Of(s);
            return b;
        }
    }

    public static BitmapSource Of(Sprite s)
    {
        if (s == null) return null;
        BitmapSource b = BitmapSource.Create(s.W, s.H, 96, 96, PixelFormats.Pbgra32, null, s.Pixels, s.W * 4);
        b.Freeze(); return b;
    }

    public Sprite ItemSprite(int id) { return Sprite("i" + id, () => Loader.Load(id)); }
    public Sprite NpcSprite(Npc n)
    {
        // Bosses made of many parts have a ready-made portrait in the game's bestiary.
        return Sprite("n" + n.Id, () => Loader.Load("UI/Bestiary/NPCs/NPC_" + n.Type, 1) ?? Special(n) ?? Loader.Load("NPC_" + n.Type, n.Frames));
    }

    // Three bosses the game puts together while drawing.
    Sprite Special(Npc n)
    {
        if (n.Type == 668) return Cell(Loader.Load("NPC_668", 1), 5, 5);                                    // Deerclops: frames side by side too
        if (n.Type == 50) return Crowned(Loader.Load("NPC_50", n.Frames), Loader.Load("Extra_39", 1));      // King Slime
        if (n.Type == 657) return Crowned(Pink(Cell(Loader.Load("NPC_657", 1), 2, 16)), Loader.Load("Extra_177", 1)); // Queen Slime
        return null;
    }

    static Sprite Cell(Sprite s, int columns, int rows)
    {
        if (s == null) return null;
        Sprite c = new Sprite { W = s.W / columns, H = s.H / rows }; c.Pixels = new int[c.W * c.H];
        for (int y = 0; y < c.H; y++) Array.Copy(s.Pixels, y * s.W, c.Pixels, y * c.W, c.W);
        return c;
    }

    // Queen Slime's picture is a mask in red and green that the game's shader turns into her colours.
    public static Sprite Pink(Sprite s)
    {
        if (s == null) return null;
        for (int i = 0; i < s.Pixels.Length; i++)
        {
            int p = s.Pixels[i], a = p >> 24 & 255; if (a < 40) { s.Pixels[i] = 0; continue; }
            int r = (p >> 16 & 255) * 255 / a, g = (p >> 8 & 255) * 255 / a;
            s.Pixels[i] = unchecked((int)0xFF000000) | (r + g < 130 ? 0x3A1550 : r < 92 ? 0xF7A3E4 : r < 140 ? 0xDE7BDA : r < 192 ? 0xA455CB : 0xFFE9FC);
        }
        return s;
    }

    static Sprite Crowned(Sprite s, Sprite crown)
    {
        if (s == null || crown == null) return s;
        int top = 0; while (top < s.H && Enumerable.Range(0, s.W).All(x => s.Pixels[top * s.W + x] == 0)) top++;
        int up = Math.Max(0, crown.H - 18 - top) / 2 * 2; Sprite all = new Sprite { W = s.W, H = s.H + up, Pixels = new int[s.W * (s.H + up)] };
        Array.Copy(s.Pixels, 0, all.Pixels, up * s.W, s.Pixels.Length);
        int left = (s.W - crown.W) / 2 / 2 * 2, from = (top + up + 18 - crown.H) / 2 * 2;
        for (int y = 0; y < crown.H; y++) for (int x = 0; x < crown.W; x++) if ((crown.Pixels[y * crown.W + x] >> 24 & 255) > 127) all.Pixels[(from + y) * all.W + left + x] = crown.Pixels[y * crown.W + x];
        return all;
    }
    public BitmapSource Item(int id) { return Image("i" + id, ItemSprite(id)); }
    public BitmapSource Npc(Npc n) { return Image("n" + n.Id, NpcSprite(n)); }
    public BitmapSource Head(int n) { return n < 0 ? null : Image("h" + n, Sprite("h" + n, () => Loader.Load("NPC_Head_Boss_" + n, 1))); }
}

public class Boss
{
    public string Name, Scene, Stage, Note, Gear, Where, After; public bool Optional;
    public int[] Npcs = new int[0]; public Item Summon, Icon;
    public List<string> How = new List<string>(), Tips = new List<string>();
    public Dictionary<string, string> Own = new Dictionary<string, string>();
}

public class ArmorSet { public string Name; public List<Item> Pieces; }

// The hand-written boss guide in bosses.txt.
public class Guide
{
    public static readonly string[] Classes = { "Melee", "Ranged", "Magic", "Summoner" };
    public readonly List<Boss> Bosses = new List<Boss>();
    readonly Dictionary<string, Dictionary<string, string>> gear = new Dictionary<string, Dictionary<string, string>>();
    readonly Wiki wiki;

    public Guide(Wiki wiki)
    {
        this.wiki = wiki; Boss b = null; Dictionary<string, string> set = null;
        foreach (string line in Wiki.Lines("bosses.txt"))
        {
            int cut = line.IndexOf(' '); string key = cut < 0 ? line : line.Substring(0, cut), v = cut < 0 ? "" : line.Substring(cut + 1).Trim();
            switch (key)
            {
                case "=": Bosses.Add(b = new Boss { Name = v }); set = b.Own; break;
                case "~": gear[v] = set = new Dictionary<string, string>(); break;
                case "npc": b.Npcs = v.Split(' ').Select(int.Parse).ToArray(); break;
                case "scene": b.Scene = v; break;
                case "stage": b.Stage = v; break;
                case "optional": b.Optional = true; break;
                case "note": b.Note = v; break;
                case "gear": b.Gear = v; break;
                case "where": b.Where = v; break;
                case "summon": b.How.Add(v); break;
                case "item": b.Summon = wiki.Find(v); break;
                case "icon": b.Icon = wiki.Find(v); break;
                case "tip": b.Tips.Add(v); break;
                case "after": b.After = v; break;
                default: set[key] = v; break;
            }
        }
    }

    // what: "melee.weapons", "all.buffs" and so on.
    public string Text(Boss b, string what)
    {
        string s; return b.Own.TryGetValue(what, out s) || gear[b.Gear].TryGetValue(what, out s) ? s : "";
    }
    public List<Item> Gear(Boss b, string what)
    {
        return Text(b, what).Split(';').Select(x => wiki.Find(x.Trim())).Where(x => x != null).ToList();
    }
    public List<ArmorSet> Armor(Boss b, string what)
    {
        return Text(b, what).Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(':'))
            .Select(x => new ArmorSet { Name = x[0].Trim(), Pieces = x[1].Split(',').Select(y => wiki.Find(y.Trim())).Where(y => y != null).ToList() }).ToList();
    }
}
