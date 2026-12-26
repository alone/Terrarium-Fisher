// The biome guide in biomes.txt, and the links that names in any text turn into.
using System;
using System.Collections.Generic;
using System.Linq;

public class Biome
{
    public bool Hardmode; public string Name, Scene, Spot, Water, About, Ready; public int Map; public Item Pylon;
    public List<string> Also = new List<string>(), Npcs = new List<string>(), Cast = new List<string>(), Find = new List<string>(), Do = new List<string>(), Care = new List<string>(), Hard = new List<string>();
    public List<Item> Take = new List<Item>(), Blocks = new List<Item>(); public List<Boss> Bosses = new List<Boss>();
    public override string ToString() { return Name; }
}

public class Atlas
{
    public readonly List<Biome> Biomes = new List<Biome>(); readonly Wiki wiki;
    public Biome Find(string name) { return Biomes.FirstOrDefault(b => b.Name == name); }

    public Atlas(Wiki wiki, Guide guide)
    {
        this.wiki = wiki; Biome b = null; Func<string, List<string>> cut = v => v.Split(';').Select(x => x.Trim()).Where(x => x != "").ToList();
        foreach (string line in Wiki.Lines("biomes.txt"))
        {
            int at = line.IndexOf(' '); string key = line.Substring(0, at), v = line.Substring(at + 1).Trim();
            switch (key)
            {
                case "=": Biomes.Add(b = new Biome { Name = v }); break;
                case "late": b.Hardmode = true; break; // only there in Hardmode
                case "also": b.Also = cut(v); break;
                case "npcs": b.Npcs = cut(v); break;
                case "cast": b.Cast = cut(v); break;
                case "scene": b.Scene = v; break;
                case "spot": b.Spot = v; break;
                case "map": b.Map = int.Parse(v); break;
                case "water": b.Water = v; break;
                case "pylon": b.Pylon = wiki.Find(v); break;
                case "about": b.About = v; break;
                case "ready": b.Ready = v; break;
                case "find": b.Find.Add(v); break;
                case "do": b.Do.Add(v); break;
                case "care": b.Care.Add(v); break;
                case "hard": b.Hard.Add(v); break;
                case "take": b.Take = cut(v).Select(wiki.Find).Where(i => i != null).ToList(); break;
                case "blocks": b.Blocks = cut(v).Select(wiki.Find).Where(i => i != null).ToList(); break;
                case "boss": b.Bosses = cut(v).Select(n => guide.Bosses.FirstOrDefault(x => x.Name == n)).Where(x => x != null).ToList(); break;
            }
        }
    }

    // Who lives there: one of each name, the ones met before Hardmode first.
    public List<Npc> Enemies(Biome b)
    {
        return wiki.Npcs.Values.Where(n => !n.Boss && !n.Town && n.Damage[0] != "0" && n.Where.Split(',').Any(w => b.Npcs.Contains(w.Trim()))).GroupBy(n => n.Name).Select(g => g.OrderBy(n => n.Id < 0 ? 1 : 0).ThenByDescending(n => wiki.Drops(n.Id).Count).First())
            .OrderBy(n => wiki.LateEnemy(n) ? 1 : 0).ThenBy(n => int.Parse(n.Life[0])).ThenBy(n => n.Name).ToList();
    }
    public List<Source> Fish(Biome b) { return b.Water == null ? new List<Source>() : wiki.Sorted.SelectMany(i => wiki.Sources(i).Where(s => s.Kind == "fish" && s.Detail.IndexOf(b.Water, StringComparison.OrdinalIgnoreCase) >= 0).Take(1).Select(s => new Source { Kind = "fish", Item = i, Detail = s.Detail })).ToList(); }
}

// Finds the names of items, bosses and biomes in ordinary sentences, so that every mention can be clicked.
public class Links
{
    public class Part { public string Text; public object Goes; }
    readonly Dictionary<string, List<KeyValuePair<string, object>>> names = new Dictionary<string, List<KeyValuePair<string, object>>>(); readonly Wiki wiki;
    // Items whose names are also everyday words.
    static readonly HashSet<string> Everyday = new HashSet<string> { "Fish", "Safe", "The Merchant", "Heart", "Star", "Pirate", "Bird", "Cloud", "Mouse", "Rat", "Seed", "Nail", "Stake", "Hook", "Book", "Bed", "Chest", "Sign", "Bone", "Cage", "Spear", "Trident", "Seashell", "Bunny", "Duck", "Frog", "Turtle", "Snail", "Owl", "Hay", "Arrow", "Sail", "Spike", "Wood", "Gel", "Bomb", "Torch", "Rope", "Key", "Lever", "Switch", "Timer", "Bench", "Table", "Chair", "Door", "Bottle", "Wire", "Hive", "Vine", "Toilet", "Clock", "Lamp", "Pumpkin", "Apple", "Mushroom", "Marble", "Granite", "Obelisk", "Umbrella", "Teleporter", "Present", "Coal", "Glass", "Hair Dryer" };

    public Links(Wiki wiki, Guide guide, Atlas atlas, Census census)
    {
        this.wiki = wiki; HashSet<string> had = new HashSet<string>(); Action<string, object> add = (name, goes) =>
        {
            if (name.Length < 3 || !had.Add(name)) return; string first = First(name, 0); if (first == "") return; List<KeyValuePair<string, object>> l; if (!names.TryGetValue(first, out l)) names[first] = l = new List<KeyValuePair<string, object>>(); l.Add(new KeyValuePair<string, object>(name, goes));
        };
        foreach (Boss b in guide.Bosses) add(b.Name, b);
        foreach (Biome b in atlas.Biomes) { add(b.Name, b); foreach (string s in b.Also) add(s, b); }
        foreach (Affair a in census.Affairs) { add(a.Name, a); foreach (string s in a.Also) add(s, a); } foreach (Person p in census.People) if (p.Tag != "Town pet") add(p.Name, p); // "Bunny" is usually the wild one
        foreach (KeyValuePair<int, Item> s in wiki.StationItems) if (s.Value != null) add(wiki.Station(s.Key), s.Value); // "Iron or Lead Anvil"
        foreach (Item i in wiki.Sorted) add(i.Name, i);
        foreach (Mob m in census.Mobs) add(m.Name, m.Name == "Slime" ? null : m); // slimes in general aren't the ones in costumes
        foreach (Npc n in wiki.Npcs.Values) add(n.Name, null); // without a page of its own, but "Bound Goblin" mustn't link to part of it
        foreach (List<KeyValuePair<string, object>> l in names.Values) l.Sort((x, y) => y.Key.Length.CompareTo(x.Key.Length));
    }

    static bool Letter(char c) { return char.IsLetterOrDigit(c) || c == '\''; }
    static string First(string s, int at) { int end = at; while (end < s.Length && Letter(s[end])) end++; return s.Substring(at, end - at); }

    // self: the thing the page is about, which needs no link to itself. Each name is linked once in a text.
    public List<Part> Read(string text, object self)
    {
        List<Part> all = new List<Part>(); HashSet<object> seen = new HashSet<object>(); if (self != null) seen.Add(self); int from = 0; Action<int> plain = to => { if (to > from) all.Add(new Part { Text = text.Substring(from, to - from) }); };
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '{')
            {
                int end = text.IndexOf('}', i); Item named = end < 0 ? null : wiki.Find(text.Substring(i + 1, end - i - 1)); if (end < 0) continue;
                plain(i); all.Add(new Part { Text = text.Substring(i + 1, end - i - 1), Goes = named == self ? null : named }); if (named != null) seen.Add(named); from = end + 1; i = end; continue;
            }
            if (!char.IsLetterOrDigit(text[i]) || i > 0 && Letter(text[i - 1])) continue;
            List<KeyValuePair<string, object>> maybe; string word = First(text, i); int length = 0; object goes = null;
            foreach (string key in new[] { word, word.EndsWith("'s") ? word.Substring(0, word.Length - 2) : null, word.EndsWith("s") ? word.Substring(0, word.Length - 1) : null, word.EndsWith("es") ? word.Substring(0, word.Length - 2) : null }.Where(k => k != null))
            {
                if (!names.TryGetValue(key, out maybe)) continue;
                foreach (KeyValuePair<string, object> n in maybe)
                {
                    int end = i + n.Key.Length; if (end <= i + length || string.CompareOrdinal(text, i, n.Key, 0, n.Key.Length) != 0) continue;
                    if (end < text.Length && text[end] == 's' && !(n.Value is Biome && n.Key.Length < 5) && !(n.Value is Person) && (end + 1 == text.Length || !Letter(text[end + 1]))) end++; // more than one
                    else if (end + 1 < text.Length && text[end - 1] == 'x' && text[end] == 'e' && text[end + 1] == 's') end += 2;
                    else if (end < text.Length && text[end] == '\'' && !(end + 1 < text.Length && char.IsLetter(text[end + 1]) && text[end + 1] != 's')) { }
                    else if (end < text.Length && Letter(text[end])) continue;
                    // At the start of a sentence every word has a capital, so an everyday word there is just that word.
                    if (Everyday.Contains(n.Key) && !(n.Value is Person) || n.Value is Affair && Starts(text, i) && (n.Key == "Rain" || n.Key == "Party") || n.Value is Item && n.Key.IndexOf(' ') < 0 && Starts(text, i) && wiki.Find(n.Key).Get("dmg") == 0 && n.Key.Length < 6) continue;
                    length = end - i; goes = n.Value is Biome && string.CompareOrdinal(text, end, " armor", 0, 6) == 0 ? null : n.Value; break; // "Jungle armor" is no place
                }
            }
            if (length == 0) { i += word.Length - 1; continue; }
            if (goes != null && seen.Add(goes)) { plain(i); all.Add(new Part { Text = text.Substring(i, length), Goes = goes }); from = i + length; }
            i += length - 1;
        }
        plain(text.Length); return all;
    }
    static bool Starts(string s, int at) { int i = at - 1; while (i >= 0 && s[i] == ' ') i--; return i < 0 || s[i] == '.' || s[i] == '!' || s[i] == '?' || s[i] == ':' || s[i] == '\n'; }

    public IEnumerable<Biome> Biomes(string text) { return text == null ? new Biome[0] : Read(text, null).Select(p => p.Goes).OfType<Biome>(); }
}
