// Everyone and everything that lives or happens in a world: the mobs, grouped by name, the townspeople of npcs.txt and the events of events.txt.
using System;
using System.Collections.Generic;
using System.Linq;

// All creatures that share a name. Kinds are its sizes and looks, the ordinary one first.
public class Mob
{
    public string Name, Note; public List<Npc> Kinds = new List<Npc>(), Parts = new List<Npc>(); // Parts: pieces the Bestiary doesn't count, such as a worm's body
    public bool Hardmode, Critter, Rare, Shot, Special; public Boss Boss; public List<Biome> Biomes = new List<Biome>(); public List<Affair> Affairs = new List<Affair>(); public string Time = "", Where = "";
    public Npc Main { get { return Kinds[0]; } }
    public string What { get { return Boss != null ? "Boss" : Critter ? "Critter" : Shot ? "Can be shot down" : Proof ? "Can't be hurt" : Rare ? "Rare enemy" : "Enemy"; } }
    public bool Proof { get { return Note != null && (Note.Contains("can't be killed") || Note.Contains("can't be hurt")); } } // a trap rather than an enemy
    public override string ToString() { return Name; }
}

public class Person
{
    public int Id; public Npc Npc; public string Name, Portrait, Role, About, Tag = "Moves in"; public bool Hardmode; public Item Icon;
    public List<string> Move = new List<string>(), Does = new List<string>(), Tips = new List<string>();
    public List<Mood> Moods = new List<Mood>(); public override string ToString() { return Name; }
}

public class Affair
{
    public string Name, Kind, Scene, About, Time, End; public bool Hardmode; public Item Icon, Call; public Person Brings;
    public List<string> Also = new List<string>(), Npcs = new List<string>(), Cast = new List<string>(), Start = new List<string>(), Do = new List<string>(), Care = new List<string>(), After = new List<string>();
    public List<Item> Prize = new List<Item>(); public List<Boss> Bosses = new List<Boss>(); public List<Mob> Mobs = new List<Mob>(); public override string ToString() { return Name; }
}

// One suggested home: a biome and who should live next door.
public class Home { public Biome Biome; public List<Person> With = new List<Person>(); public double Price; }

public class Census
{
    public readonly List<Mob> Mobs = new List<Mob>(); public readonly List<Person> People = new List<Person>(); public readonly List<Affair> Affairs = new List<Affair>(); readonly Wiki wiki; readonly Atlas atlas;
    readonly Dictionary<int, Mob> byNpc = new Dictionary<int, Mob>(); readonly Dictionary<int, Person> byPerson = new Dictionary<int, Person>();
    public Mob Mob(string name) { return Mobs.FirstOrDefault(m => m.Name == name); } public Mob Mob(Npc n) { Mob m; return n != null && byNpc.TryGetValue(n.Id, out m) ? m : null; }
    public Person Person(string name) { return People.FirstOrDefault(p => p.Name == name); } public Person Person(int npc) { Person p; return byPerson.TryGetValue(npc, out p) ? p : null; }
    public Affair Affair(string name) { return Affairs.FirstOrDefault(a => a.Name == name); }

    // Things the game counts as creatures but that nobody would look up as one.
    static readonly HashSet<string> Not = new HashSet<string> { "Target Dummy", "???", "Webbed Stylist", "Sleeping Angler", "Unconscious Man", "Old Shaking Chest", "Mysterious Portal", "Eternia Crystal", "Mysterious Tablet", "Twinkle" };

    // The Bestiary's words for the evil and holy versions of caves and deserts, which no biome lists as its own.
    static readonly Dictionary<string, string> Mixed = new Dictionary<string, string> { { "Corrupt", "The Corruption" }, { "Crimson", "The Crimson" }, { "Hallow", "The Hallow" } };

    static List<string> Cut(string v) { return v.Split(';').Select(x => x.Trim()).Where(x => x != "").ToList(); }

    public Census(Wiki wiki, Guide guide, Atlas atlas)
    {
        this.wiki = wiki; this.atlas = atlas; Person p = null; Affair a = null;
        Read("npcs.txt", v => People.Add(p = new Person { Name = v }), (key, v) =>
        {
            switch (key)
            {
                case "id": p.Id = int.Parse(v); p.Npc = wiki.Npcs[p.Id]; byPerson[p.Id] = p; p.Moods = wiki.Moods.Where(m => m.Who == p.Id).ToList(); break;
                case "face": p.Portrait = v; break; case "role": p.Role = v; break; case "about": p.About = v; break; case "tag": p.Tag = v; break; case "late": p.Hardmode = true; break;
                case "icon": p.Icon = wiki.Find(v); break; case "move": p.Move.Add(v); break; case "does": p.Does.Add(v); break; case "tip": p.Tips.Add(v); break; default: throw new Exception(key);
            }
        });
        Read("events.txt", v => Affairs.Add(a = new Affair { Name = v }), (key, v) =>
        {
            switch (key)
            {
                case "kind": a.Kind = v; break; case "scene": a.Scene = v; break; case "about": a.About = v; break; case "time": a.Time = v; break; case "end": a.End = a.End == null ? v : a.End + "\n" + v; break; case "late": a.Hardmode = true; break;
                case "icon": a.Icon = wiki.Find(v); break; case "call": a.Call = wiki.Find(v); break; case "also": a.Also = Cut(v); break; case "npcs": a.Npcs = Cut(v); break; case "cast": a.Cast = Cut(v); break;
                case "start": a.Start.Add(v); break; case "do": a.Do.Add(v); break; case "care": a.Care.Add(v); break; case "after": a.After.Add(v); break; case "brings": a.Brings = Person(v); break;
                case "prize": a.Prize = Cut(v).Select(wiki.Find).Where(i => i != null).ToList(); break; case "boss": a.Bosses = Cut(v).Select(n => guide.Bosses.FirstOrDefault(b => b.Name == n)).Where(b => b != null).ToList(); break; default: throw new Exception(key);
            }
        });

        Dictionary<string, string> notes = new Dictionary<string, string>(); foreach (string line in Wiki.Lines("mobs.txt")) { string[] v = line.Split('\t'); foreach (string n in Cut(v[0])) notes[n] = v[1]; }
        foreach (IGrouping<string, Npc> g in wiki.Npcs.Values.Where(n => !n.Town && !(n.Is.Contains("bound") && n.Where == "") && !n.Name.StartsWith("NPCName.") && !Not.Contains(n.Name) && !byPerson.ContainsKey(n.Id)).GroupBy(n => n.Name))
        {
            Mob m = new Mob { Name = g.Key }; bool known = g.Any(n => n.Is.Contains("listed")); // others of an unlisted name are all there is to show
            foreach (Npc n in g.OrderBy(n => n.Is.Contains("listed") ? 0 : 1).ThenBy(n => n.Id < 0 ? 1 : 0).ThenBy(n => Math.Abs(n.Id))) { byNpc[n.Id] = m; if (n.Is.Contains("listed") || n.Id < 0 || !known) m.Kinds.Add(n); else m.Parts.Add(n); }
            notes.TryGetValue(m.Name, out m.Note); m.Hardmode = wiki.LateEnemy(m.Main); m.Boss = guide.Bosses.FirstOrDefault(b => g.Any(n => b.Npcs.Contains(n.Id))); m.Critter = m.Main.Is.Contains("critter") || m.Main.Damage[0] == "0" && m.Note != null && m.Note.Contains("Palworld"); m.Rare = m.Main.Is.Contains("rare"); m.Shot = m.Main.Life[0] == "1" && m.Boss == null && !m.Critter && !known;
            bool day = false, night = false; // the ordinary kind says when; the others can add places
            foreach (string[] words in m.Kinds.Select(n => n.Where.Split(',').Select(w => w.Trim()).Where(w => w != "").ToArray()).Where(w => w.Length > 0))
            {
                if (words.Contains("Daytime")) day = true; else if (words.Contains("Nighttime")) night = true; else day = night = true;
                List<Affair> events = Affairs.Where(x => x.Npcs.Any(words.Contains)).ToList(); List<Biome> places = atlas.Biomes.Where(b => b.Npcs.Any(w => words.Contains(w) && w != "Surface" && w != "Daytime" && w != "Nighttime") || Mixed.Any(x => x.Value == b.Name && words.Any(w => w.StartsWith(x.Key + " ")))).ToList();
                if (places.Count == 0 && events.Count == 0) places.Add(atlas.Find("Forest")); // "Surface" and nothing more exact
                m.Affairs = m.Affairs.Union(events).ToList(); m.Biomes = m.Biomes.Union(places).ToList();
            }
            foreach (Affair x in m.Affairs) x.Mobs.Add(m); bool special = Affairs.Any(x => m.Main.Where.Split(',').Any(w => x.Npcs.Contains(w.Trim())));
            m.Time = day == night ? "" : day ? "by day" : "at night"; m.Where = string.Join(", ", (special ? m.Affairs.Select(x => x.Name).Concat(m.Biomes.Select(b => b.Name)) : m.Biomes.Select(b => b.Name).Concat(m.Affairs.Select(x => x.Name))).Take(2)); m.Special = special; Mobs.Add(m);
        }
        Mobs.Sort((x, y) => string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));
    }

    static void Read(string file, Action<string> begin, Action<string, string> on) { foreach (string line in Wiki.Lines(file)) { int at = line.IndexOf(' '); string key = line.Substring(0, at), v = line.Substring(at + 1).Trim(); if (key == "=") begin(v); else on(key, v); } }

    // ---- who gets along

    static readonly Dictionary<string, string> Places = new Dictionary<string, string> { { "Forest", "Forest" }, { "Hallow", "The Hallow" }, { "Desert", "Desert" }, { "Jungle", "Jungle" }, { "Snow", "Snow biome" }, { "Ocean", "Ocean" }, { "NormalUnderground", "Underground" }, { "Mushroom", "Glowing Mushroom biome" } };
    public Biome Place(Mood m) { return m.Place == null ? null : atlas.Find(Places[m.Place]); }
    static double Factor(int level) { return level == 2 ? .88 : level == 1 ? .94 : level == -1 ? 1.06 : level == -2 ? 1.12 : 1; } // the game's own numbers
    public int Feels(Person who, Person about) { Mood m = who.Moods.FirstOrDefault(x => x.Other == about.Id); return m == null ? 0 : m.Level; }
    public int Feels(Person who, Biome b) { Mood m = who.Moods.FirstOrDefault(x => x.Place != null && Place(x) == b); return m == null ? 0 : m.Level; }
    public double Price(Person p, Biome b, IEnumerable<Person> near) { return Math.Max(.75, Math.Min(1.5, near.Aggregate(Factor(Feels(p, b)), (x, n) => x * Factor(Feels(p, n))))); }

    // Three neighbours for each kind of town, everyone in one place only.
    public List<KeyValuePair<Biome, List<Person>>> Groups()
    {
        List<Person> free = People.Where(p => p.Tag == "Moves in" && p.Name != "Princess" && p.Name != "Truffle").ToList(); List<Biome> left = new[] { "Forest", "Desert", "Snow biome", "Ocean", "Jungle", "Underground", "The Hallow" }.Select(atlas.Find).ToList(); List<KeyValuePair<Biome, List<Person>>> all = new List<KeyValuePair<Biome, List<Person>>>();
        while (left.Count > 0)
        {
            double least = 99; Biome where = null; List<Person> who = null; // the happiest group first, so that it gets the people it needs
            foreach (Biome b in left) for (int i = 0; i < free.Count; i++) for (int j = i + 1; j < free.Count; j++) for (int k = j + 1; k < free.Count; k++)
            {
                List<Person> three = new List<Person> { free[i], free[j], free[k] }; double[] each = three.Select(p => Price(p, b, three.Where(x => x != p))).ToArray(); double sum = each.Sum() + (each.Max() > 1 ? .5 : 0); if (sum < least - .0001) { least = sum; where = b; who = three; }
            }
            all.Add(new KeyValuePair<Biome, List<Person>>(where, who)); left.Remove(where); free.RemoveAll(who.Contains);
        }
        return all.OrderBy(g => atlas.Biomes.IndexOf(g.Key)).ToList();
    }

    // The best biome with one or two neighbours, so that everyone there is content, not just the one asked about.
    public Home Best(Person p)
    {
        if (p.Moods.All(m => m.Place == null)) return null; Home best = null; double score = 99; List<Person> friends = People.Where(x => x != p && x.Tag == "Moves in" && x.Name != "Princess" && Feels(p, x) > 0).ToList();
        foreach (Biome b in p.Moods.Where(m => m.Place != null && m.Level > 0).Select(Place))
            foreach (List<Person> near in friends.Select(x => new List<Person> { x }).Concat(friends.SelectMany((x, i) => friends.Skip(i + 1).Select(y => new List<Person> { x, y }))).DefaultIfEmpty(new List<Person>()))
            {
                List<Person> all = near.Concat(new[] { p }).ToList(); double own = Price(p, b, near), others = near.Count == 0 ? 1 : near.Average(n => Price(n, b, all.Where(x => x != n))), s = own + .5 * others + (near.Any(n => Price(n, b, all.Where(x => x != n)) > 1) ? .25 : 0) + (near.Any(n => n.Hardmode) && !p.Hardmode ? .04 : 0);
                if (s < score - .0001) { score = s; best = new Home { Biome = b, With = near, Price = own }; }
            }
        return best;
    }
}
