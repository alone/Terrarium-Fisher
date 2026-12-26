// Checks of the Mobs, NPCs and Events tabs, the example houses and the swapping ingredients.
using System;
using System.Collections.Generic;
using System.Linq;

static partial class Tests
{
    static void Folk()
    {
        var w = new Wiki(); var g = new Guide(w); var a = new Atlas(w, g); var sw = System.Diagnostics.Stopwatch.StartNew(); var c = new Census(w, g, a); Ok("mobs, people and events are ready in " + sw.ElapsedMilliseconds + " ms", sw.ElapsedMilliseconds < 900);
        // every name in the lists must be real
        var wrong = new List<string>(); string now = ""; var where = new HashSet<string>(w.Npcs.Values.SelectMany(n => n.Where.Split(',')).Select(x => x.Trim())); Func<string, bool> npc = n => w.Npcs.Values.Any(x => x.Name == n);
        foreach (string file in new[] { "npcs.txt", "events.txt", "mobs.txt" }) foreach (string line in Wiki.Lines(file))
        {
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line, "\\{(.+?)\\}")) if (w.Find(m.Groups[1].Value) == null) wrong.Add(m.Groups[1].Value);
            if (file == "mobs.txt") { foreach (string n in line.Split('\t')[0].Split(';').Select(x => x.Trim())) if (!npc(n)) wrong.Add(n); continue; }
            int at = line.IndexOf(' '); if (at < 0) continue; string key = line.Substring(0, at); if (key == "=") now = line.Substring(2); if (file != "events.txt") continue;
            foreach (string n in line.Substring(at + 1).Split(';').Select(x => x.Trim())) if ((key == "prize" || key == "call" || key == "icon") && w.Find(n) == null || key == "cast" && !npc(n) || key == "boss" && !g.Bosses.Any(b => b.Name == n) || key == "npcs" && !where.Contains(n)) wrong.Add(now + ": " + n);
        }
        Ok("every name in the guides of mobs, people and events is real " + string.Join(", ", wrong), wrong.Count == 0);

        var thin = c.Affairs.Where(x => x.About == null || x.Kind == null || x.Time == null || x.End == null || x.Icon == null || x.Start.Count == 0 || x.Do.Count == 0 || !BossStage.Knows(x.Scene)).Select(x => x.Name).ToList(); Ok(c.Affairs.Count + " events, each with a scene, a start and an end " + string.Join(", ", thin), c.Affairs.Count >= 24 && thin.Count == 0);
        Ok("events know their mobs", new[] { "Blood Moon", "Goblin Army", "Pirate Invasion", "Pumpkin Moon", "Frost Moon", "Martian Madness", "Lunar Events", "Solar Eclipse", "Old One's Army", "Frost Legion" }.All(n => c.Affair(n).Mobs.Count >= 3));
        var poor = c.People.Where(p => p.Role == null || p.About == null || p.Move.Count == 0 || p.Does.Count + p.Tips.Count + w.Stock(p.Id).Count == 0 && !p.Tag.StartsWith("Town ")).Select(p => p.Name).ToList(); Ok(c.People.Count + " people, pets and visitors, each with a way to meet them " + string.Join(", ", poor), poor.Count == 0);
        var missing = w.Npcs.Values.Where(n => n.Town).Select(n => n.Name).Distinct().Where(n => c.Person(n) == null).ToList(); Ok("nobody in town is missing " + string.Join(", ", missing), missing.Count == 0);
        Ok("shops are full", new[] { "Merchant", "Arms Dealer", "Dryad", "Demolitionist", "Goblin Tinkerer", "Mechanic", "Wizard", "Painter", "Steampunker", "Cyborg", "Truffle", "Traveling Merchant" }.All(n => w.Stock(c.Person(n).Id).Count >= 4));

        // every creature with a name has a page, except parts of others, townspeople and things that aren't alive
        var paged = new HashSet<Npc>(c.Mobs.SelectMany(m => m.Kinds.Concat(m.Parts))); Ok(c.Mobs.Count + " mobs with " + paged.Count + " kinds and parts", c.Mobs.Count > 420 && paged.Count > 600);
        var lost = w.Npcs.Values.Where(n => n.Where != "" && !n.Town && c.Mob(n.Name) == null && c.Person(n.Name) == null).Select(n => n.Name).Distinct().ToList(); Ok("everything in the Bestiary has a page " + string.Join(", ", lost), lost.Count == 0);
        Ok("a Zombie lives in the Forest, a Blood Zombie comes with the Blood Moon", c.Mob("Zombie").Biomes.Any(b => b.Name == "Forest") && c.Mob("Blood Zombie").Affairs.Contains(c.Affair("Blood Moon")));

        foreach (Plan p in Houses.All) Ok("the game accepts: " + p.Name + " " + string.Join("; ", p.Wrong()), p.Rows.All(r => r.Length == p.Wide) && p.Wrong().Count == 0 && p.Takes(w).All(n => n.Item != null));
        Plan bad = new Plan { Name = "x", Rows = Houses.All[0].Rows.Select(r => r.Replace('t', '.')).ToArray(), Things = Houses.All[0].Things }; Ok("and it would notice a missing torch", bad.Wrong().Count == 1);
        var groups = c.Groups(); Ok("neighbours get along, everyone in one place: " + string.Join("; ", groups.Select(x => x.Key + " " + string.Join("+", x.Value))), groups.Count == 7 && groups.SelectMany(x => x.Value).Distinct().Count() == 21 && groups.All(x => x.Value.All(p => c.Price(p, x.Key, x.Value.Where(o => o != p)) <= 1)));
        var home = c.Best(c.Person("Goblin Tinkerer")); Ok("the Goblin Tinkerer belongs underground with the Mechanic", home.Biome.Name == "Underground" && home.With.Any(p => p.Name == "Mechanic") && home.Price < .85);

        // what the Angler wants and pays
        Ok("the Angler's 41 fish all have a place: " + string.Join(", ", w.Quests.GroupBy(q => q.Place).Select(q => q.Key + " " + q.Count())), w.Quests.Count == 41 && w.Quests.All(q => q.Fish.Is("quest") && a.Find(q.Place) != null)); Func<string, Quest> quest = n => w.Quests.First(q => q.Fish.Name == n);
        Ok("each fish is where the game says", quest("Mirage Fish").Place == "The Hallow" && quest("Mirage Fish").Hardmode && quest("Mirage Fish").Depth == "underground" && quest("Bumblebee Tuna").Place == "Bee Hive" && quest("Scarab Fish").Place == "Desert" && quest("Angelfish").Boss && quest("Fishotron").Place == "Caverns" && quest("Fallen Starfish").Depth == "surface or sky" && quest("Slimefish").Place == "Forest");
        Ok("Hardmode fish and rewards say so", w.Hardmode(w.Find("Mirage Fish")) == true && w.Hardmode(w.Find("Batfish")) == false && w.Hardmode(w.Find("Fin Wings")) == true && w.Hardmode(w.Find("Hotline Fishing Hook")) == true && w.Hardmode(w.Find("Golden Fishing Rod")) == false);
        Ok("the promised rewards: " + string.Join(", ", w.Gifts.Select(x => x.Key + " " + x.Value)), w.Gifts.Count == 6 && w.Gifts[10].Name == "Angler Hat" && w.Gifts[30].Name == "Golden Fishing Rod"); double[] one = Enumerable.Range(0, 3).Select(k => w.Pays.Where(x => (x.Kind == "main" || x.Kind == "potion") && !x.Hardmode).Sum(x => x.Odds[k]) - w.Pays.Where(x => x.Kind == "main").GroupBy(x => string.Join(" ", x.Odds)).Sum(x => (x.Count() - 1) * x.First().Odds[k])).ToArray();
        Ok("each quest pays exactly one thing of the first group " + string.Join(" ", one.Select(x => x.ToString("0.00"))), one.All(x => Math.Abs(x - 1) < .02)); Ok("every reward's page names the Angler", w.Pays.Where(x => x.Kind != "coins").Select(x => x.Item).Concat(w.Gifts.Values).All(i => w.Sources(i).Count(s => s.Kind == "quest") == 1));

        // modifiers
        Func<string, string> mod = n => string.Join("/", w.Best(w.Find(n)).Select(x => x.Name)); var odd = new[] { "Terra Blade=Legendary/Godly", "Terrarian=Legendary/Godly", "Megashark=Unreal/Godly", "Minishark=Demonic/Rapid", "Last Prism=Mythical/Godly", "Stardust Dragon Staff=Fabled/Eager", "Leather Whip=Legendary/Godly", "Daybreak=Godly/Superior", "Chain Gun=Rapid/Godly", "Slime Staff=Fabled/Eager", "Blade Staff=Eager/Worthy" }.Where(x => mod(x.Split('=')[0]) != x.Split('=')[1]).Select(x => x + " but " + mod(x.Split('=')[0])).ToList(); Ok("best modifiers " + string.Join(", ", odd), odd.Count == 0);
        var bare = w.Items.Values.Where(i => i.Weapon && w.Best(i).Count == 0 && !i.Is("cons") && !i.Is("acc")).Select(i => i.Name).ToList(); Ok("every weapon that can be reforged has one " + string.Join(", ", bare), bare.Count == 0); Ok("a modifier says what it does", string.Join(" ", w.Best(w.Find("Last Prism"))[0].Does().Select(x => x.Key + " " + x.Value)) == "+15% Damage +5% Critical chance +10% Speed +15% Knockback -10% Mana cost");

        // ingredients that can be swapped
        Func<string, string> swaps = n => string.Join("|", w.Tree(w.Find(n), 1).Parts.Select(x => x.Need).Where(n2 => n2.Swaps != null).Select(n2 => string.Join("/", n2.Swaps.Select(s => s.Item.Name)))); string worm = swaps("Mechanical Worm"), torch = swaps("Torch"); Ok("a Mechanical Worm takes Rotten Chunks or Vertebrae", worm.Contains("Rotten Chunk") && worm.Contains("Vertebra")); 
        Ok("an item with one recipe never swaps", w.Tree(w.Find("Bloody Spine"), 1).Parts.All(x => x.Need.Swaps == null));

        var l = new Links(w, g, a, c); Func<string, string> read = t => string.Join("|", l.Read(t, null).Where(p => p.Goes != null).Select(p => p.Text + ">" + p.Goes.GetType().Name));
        Ok("texts link to events, people and mobs", read("The Merchant hides from a Blood Moon and from Angry Bones.") == "Merchant>Person|Blood Moon>Affair|Angry Bones>Mob");
        var changed = new[] { "npcs.txt", "events.txt", "mobs.txt" }.SelectMany(Wiki.Lines).Where(p => string.Concat(l.Read(p, null).Select(x => x.Text)) != p.Replace("{", "").Replace("}", "")).ToList(); Ok("links never change a text about them " + string.Join(" / ", changed.Take(2)), changed.Count == 0);
    }

    // Opens every page of the three tabs and photographs some.
    static void Alive(System.Windows.Window w, MainWindow m, string dir)
    {
        Hub hub = Hidden<Hub>(m, "hub"); for (int i = 0; i < 200 && hub.Text == null; i++) Pump(50); Func<string, string> text = n => ((System.Windows.Controls.TextBlock)w.FindName(n)).Text; Func<string, bool> on = n => ((System.Windows.Controls.RadioButton)w.FindName(n)).IsChecked == true; var c = hub.Census;
        Action<string, IEnumerable<object>, string, string> all = (name, things, title, body) =>
        {
            var bad = new List<string>(); var bare = new List<string>(); var sw = System.Diagnostics.Stopwatch.StartNew(); double most = 0; string slow = ""; int count = 0;
            foreach (object o in things) { var one = System.Diagnostics.Stopwatch.StartNew(); hub.Open(o); w.UpdateLayout(); double t = one.Elapsed.TotalMilliseconds; if (count > 3 && t > most) { most = t; slow = o.ToString(); } count++; if (text(title) != o.ToString()) bad.Add(o.ToString()); if (((System.Windows.Controls.StackPanel)w.FindName(body)).Children.Count < 2) bare.Add(o.ToString()); if (count % 12 == 0) Pump(20); }
            Ok(count + " pages of " + name + " open, the slowest in " + most.ToString("0") + " ms (" + slow + ") " + string.Join(", ", bad), bad.Count == 0 && most < 900); Ok("none of them is empty " + string.Join(", ", bare), bare.Count == 0);
        };
        all("mobs", c.Mobs.Cast<object>(), "MobName", "MobBody"); all("people", c.People.Cast<object>(), "PersonName", "PersonBody"); all("events", c.Affairs.Cast<object>(), "EventName", "EventBody");
        var faceless = c.Mobs.Where(x => hub.Look(x) == null).Select(x => x.Name).Concat(c.People.Where(x => hub.Look(x) == null || hub.Pictures.Portrait(x.Portrait) == null).Select(x => x.Name)).Concat(c.Affairs.Where(x => hub.Look(x) == null).Select(x => x.Name)).ToList(); Ok("everyone has a picture " + string.Join(", ", faceless), faceless.Count == 0);

        foreach (Plan p in Houses.All) { var s = Houses.Draw(p, hub.Wiki, hub.Pictures); Ok("house drawn: " + p.Name, s.W == Houses.Wide * 16 && s.Pixels.Distinct().Count() > 60); }
        hub.OpenPerson(null); Pump(1500); Ok("the house guide shows its " + Houses.All.Length + " houses", text("PersonName") == "How to get started" && Seek<System.Windows.Controls.Image>((System.Windows.DependencyObject)w.FindName("PersonBody")).Count(i => i.Width == Houses.Wide * 16) == Houses.All.Length); Shot(w, dir + "/l_guide.png");

        // links between the tabs
        Action<string, string> press = (body, label) => { Seek<System.Windows.Controls.Button>((System.Windows.DependencyObject)w.FindName(body)).First(b => System.Windows.Automation.AutomationProperties.GetName(b).StartsWith(label)).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump(400); };
        hub.OpenItem(hub.Wiki.Find("Lens")); Pump(400); press("WikiBody", "Read about Demon Eye"); Ok("a drop leads to the mob", on("MobsTab") && text("MobName") == "Demon Eye");
        hub.OpenItem(hub.Wiki.Find("Torch")); Pump(400); press("WikiBody", "Read about Merchant"); Ok("a shop leads to the shopkeeper", on("PeopleTab") && text("PersonName") == "Merchant");
        hub.OpenAffair(c.Affair("Goblin Army")); Pump(400); press("EventBody", "Goblin Sorcerer"); Ok("an event leads to its mobs", on("MobsTab") && text("MobName") == "Goblin Sorcerer"); hub.OpenAffair(c.Affair("Goblin Army")); Pump(300); press("EventBody", "Goblin Tinkerer"); Ok("and to who moves in after it", text("PersonName") == "Goblin Tinkerer");
        hub.OpenBiome(hub.Atlas.Find("Desert")); Pump(400); press("BiomeBody", "Sandstorm"); Ok("a biome leads to its events", on("EventsTab") && text("EventName") == "Sandstorm");

        // the whole thing fits the smallest window, and what it costs to draw
        w.Width = 960; w.Height = 640; Pump(300); var tabs = (System.Windows.FrameworkElement)w.FindName("Tabs"); double end = tabs.TranslatePoint(new System.Windows.Point(tabs.ActualWidth, 0), w).X; Ok("all eight tabs fit at the smallest size, up to " + end.ToString("0"), end < 960 - 145);
        double worst = 0; string heavy = "";
        foreach (Affair x in c.Affairs)
        {
            hub.OpenAffair(x); Pump(350); Shot(w, dir + "/l_" + x.Scene + ".png"); Stage stage = (Stage)((System.Windows.Controls.Border)w.FindName("EventHost")).Child; var dv = new System.Windows.Media.DrawingVisual(); var easel = Hidden2<Easel>(stage); double from = Hidden3(stage); var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 30; i++) using (var dc = dv.RenderOpen()) { easel.Dc = dc; easel.Size = 1; easel.Cx = easel.Cy = 0; typeof(Stage).GetMethod("Paint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(stage, new object[] { dc, from + i * .07, stage.ActualWidth, stage.ActualHeight }); }
            double t = sw.Elapsed.TotalMilliseconds / 30; if (t > worst) { worst = t; heavy = x.Name; }
        }
        Ok("scenes of events draw in " + worst.ToString("0.00") + " ms at most (" + heavy + ")", worst < 6);
    }
}
