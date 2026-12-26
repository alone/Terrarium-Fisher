// Checks of the biome guide, the links in texts, the pictures of blocks, and weapons in action.
using System;
using System.Collections.Generic;
using System.Linq;

static partial class Tests
{
    static void Lands()
    {
        var w = new Wiki(); var g = new Guide(w); var a = new Atlas(w, g); var sw = System.Diagnostics.Stopwatch.StartNew(); var c = new Census(w, g, a); var l = new Links(w, g, a, c); long ms = sw.ElapsedMilliseconds;
        // every name in the lists must be real
        var wrong = new List<string>(); string now = "";
        foreach (string line in Wiki.Lines("biomes.txt"))
        {
            int at = line.IndexOf(' '); string key = line.Substring(0, at), v = line.Substring(at + 1); if (key == "=") now = v;
            foreach (string n in v.Split(';').Select(x => x.Trim()))
            {
                if ((key == "take" || key == "blocks" || key == "pylon") && w.Find(n) == null) wrong.Add(now + ": " + n);
                if (key == "boss" && !g.Bosses.Any(b => b.Name == n)) wrong.Add(now + ": " + n);
                if (key == "npcs" && !w.Npcs.Values.Any(x => x.Where.Split(',').Any(y => y.Trim() == n))) wrong.Add(now + ": " + n);
                if (key == "cast" && !n.EndsWith(" none") && !w.Npcs.Values.Any(x => n.StartsWith(x.Name))) wrong.Add(now + ": " + n);
            }
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line, "\\{(.+?)\\}")) if (w.Find(m.Groups[1].Value) == null) wrong.Add(m.Groups[1].Value);
        }
        Ok("every name in the biome guide is real " + string.Join(", ", wrong), wrong.Count == 0);
        var thin = a.Biomes.Where(b => b.About == null || b.Ready == null || b.Find.Count == 0 || b.Do.Count < 2 || b.Care.Count == 0 || b.Take.Count < 3 || b.Map == 0 || !BossStage.Knows(b.Scene) || !WorldMap.Has(b.Spot)).Select(b => b.Name).ToList();
        Ok(a.Biomes.Count + " biomes, each with a scene, a place on the map, steps and dangers " + string.Join(", ", thin), a.Biomes.Count >= 24 && thin.Count == 0);
        var known = new HashSet<string>(a.Biomes.SelectMany(b => b.Npcs)); var events = "Daytime;Nighttime;Blood Moon;Christmas;Eclipse;Frost Legion;Frost Moon;Goblin Invasion;Halloween;Martian Madness;Nebula Pillar;Old One's Army;Party;Pirate Invasion;Pumpkin Moon;Rain;Solar Pillar;Stardust Pillar;Vortex Pillar;Windy Day".Split(';');
        var homeless = w.Npcs.Values.SelectMany(n => n.Where.Split(',')).Select(x => x.Trim()).Where(x => x != "" && !known.Contains(x) && !events.Contains(x)).Distinct().ToList(); Ok("every place the Bestiary names has a biome page " + string.Join(", ", homeless), homeless.Count == 0);

        Func<string, object, string> read = (t, self) => string.Join("|", l.Read(t, self).Where(p => p.Goes != null).Select(p => p.Text + ">" + p.Goes));
        Func<string, string, bool> has = (name, link) => read(w.Place(w.Find(name)), w.Find(name)).Split('|').Contains(link);
        Ok("links are ready in " + ms + " ms", ms < 400);
        Ok("Amber links to its deposits, Desert Fossil and the Extractinator", has("Amber", "Underground Desert deposits>Underground Desert") && has("Amber", "Desert Fossil>Desert Fossil") && has("Amber", "Extractinator>Extractinator"));
        Ok("bosses link to the boss guide", l.Read("Most comes from Eye of Cthulhu and Eater of Worlds.", null).Count(p => p.Goes is Boss) == 2);
        Ok("an enemy's name isn't mistaken for a boss or a cave", read("Dropped by Ice Golem and Granite Golems", null) == "Ice Golem>Ice Golem|Granite Golems>Granite Golem");
        Ok("a page doesn't link to itself, and a name links once", read("Desert Fossil and Amber, more Amber", w.Find("Desert Fossil")) == "Amber>Amber");
        Ok("stations link to their item", read("Craft it at an Iron or Lead Anvil", null).StartsWith("Iron or Lead Anvil>"));
        Ok("everyday words stay words", read("Star at the sign. Wood burns. Hook it.", null) == "");
        // no text may change when it's cut into links
        var changed = w.Sorted.Select(w.Place).Where(p => p != null).Distinct().Concat(Wiki.Lines("biomes.txt")).Where(p => string.Concat(l.Read(p, null).Select(x => x.Text)) != p.Replace("{", "").Replace("}", "")).ToList(); Ok("links never change a text " + string.Join(" / ", changed.Take(2)), changed.Count == 0);

        int films = 0, empty = 0; foreach (int id in Reel.All) { Reel r = Reel.Of(id); films++; if (r.Anim.Length != r.Samples || r.Samples < 20) empty++; } Ok(films + " weapons are recorded, all readable", films > 440 && empty == 0);
        var without = w.Sorted.Where(i => i.Weapon && !WeaponStage.Has(i)).Select(i => i.Name).ToList(); Console.WriteLine("   weapons without a moving picture: " + without.Count + ": " + string.Join(", ", without)); Ok("nearly every weapon can be watched", without.Count < 40);
        Ok("blocks know how they stand", w.Tiles[w.Find("Desert Fossil").Id].Block && !w.Tiles[w.Find("Furnace").Id].Block && w.Tiles.Count > 3000);
        if (Environment.GetEnvironmentVariable("LINKS") != null) foreach (string t in w.Sorted.Select(w.Place).Where(p => p != null).Distinct().Concat(Wiki.Lines("biomes.txt").Where(x => "about ready find do care hard".Split(' ').Contains(x.Split(' ')[0]))).Concat(Wiki.Lines("bosses.txt").Where(x => "where summon tip after".Split(' ').Contains(x.Split(' ')[0])))) foreach (var p in l.Read(t, null).Where(x => x.Goes != null)) Console.WriteLine("LINK " + p.Text + " > " + p.Goes + " [" + p.Goes.GetType().Name + "]");
    }

    // The Biomes tab and the pictures on item pages, photographed and checked.
    static void Places(System.Windows.Window w, MainWindow m, string dir, bool items)
    {
        Action<string> go = n => { ((System.Windows.Controls.RadioButton)w.FindName(n)).IsChecked = true; Pump(500); }; Hub hub = Hidden<Hub>(m, "hub"); for (int i = 0; i < 200 && hub.Text == null; i++) Pump(50);
        Func<string, string> text = n => new System.Windows.Documents.TextRange(((System.Windows.Controls.TextBlock)w.FindName(n)).ContentStart, ((System.Windows.Controls.TextBlock)w.FindName(n)).ContentEnd).Text;
        if (items) { foreach (string name in new[] { "Desert Fossil", "Amber", "Gold Ore", "Glowing Mushroom", "Gray Brick", "Furnace", "Chandelier", "Stone Wall", "Hive", "Ruby", "Life Crystal", "Daybloom", "Moonglow", "Vicious Mushroom", "Life Fruit", "Coral", "Torch" }.Where(n => hub.Wiki.Find(n) != null)) { hub.OpenItem(hub.Wiki.Find(name)); Pump(600); Shot(w, dir + "/i_" + name.Replace(" ", "") + ".png"); }
        foreach (string name in new[] { "Night's Edge", "Minishark", "Terra Blade", "Zenith", "Spear", "Leather Whip", "Finch Staff", "Last Prism", "Water Bolt", "Blue Moon", "Wooden Bow", "Terrarian" })
        {
            hub.OpenItem(hub.Wiki.Find(name)); Pump(900); Stage stage = Seek<WeaponStage>((System.Windows.DependencyObject)w.FindName("WikiBody")).FirstOrDefault(); Ok("in action: " + name, stage != null && stage.ActualWidth > 300); for (int k = 0; k < 3; k++) { Piece(stage, dir + "/a_" + name.Replace(" ", "").Replace("'", "") + k + ".png"); Pump(230); }
        }
        hub.OpenItem(hub.Wiki.Find("Zenith")); Pump(300); Ok("the crafting tree has no counter", !Seek<System.Windows.Controls.TextBlock>((System.Windows.DependencyObject)w.FindName("WikiBody")).Any(t => t.Text == "How many?"));
        // a link in a text really goes somewhere
        hub.OpenItem(hub.Wiki.Find("Amber")); Pump(300); var links = Seek<System.Windows.Controls.TextBlock>((System.Windows.DependencyObject)w.FindName("WikiBody")).SelectMany(t => t.Inlines.OfType<System.Windows.Documents.Hyperlink>()).ToList(); links.First(x => x.Tag is Biome).DoClick(); Pump(700);
        Ok("clicking the deposits on Amber's page opens the Underground Desert", ((System.Windows.Controls.RadioButton)w.FindName("BiomesTab")).IsChecked == true && text("BiomeName") == "Underground Desert"); Shot(w, dir + "/m_amber.png");
        var atlas = (System.Windows.Controls.StackPanel)w.FindName("Atlas"); var marked = Seek<System.Windows.Controls.Button>(atlas).Where(x => Seek<System.Windows.Controls.TextBlock>(x).Any(y => y.Text == "Hardmode")).Select(x => ((Biome)x.Tag).Name).ToList();
        Ok("the list has no headings, only a mark on " + string.Join(" and ", marked), atlas.Children.Cast<object>().All(x => x is System.Windows.Controls.Button) && marked.SequenceEqual(new[] { "The Hallow", "Jungle Temple" }));
        var chosen = Seek<System.Windows.Controls.Button>((System.Windows.DependencyObject)w.FindName("Atlas")).First(x => x.Tag is Biome && ((Biome)x.Tag).Name == "Underground Desert"); var frame = (System.Windows.Controls.ScrollViewer)w.FindName("AtlasScroll"); double rowAt = chosen.TranslatePoint(new System.Windows.Point(), frame).Y; Ok("and the list shows where you are", rowAt >= 0 && rowAt + chosen.ActualHeight <= frame.ActualHeight + 1);
        } if (!items) { var scroll = (System.Windows.Controls.ScrollViewer)w.FindName("BiomeScroll"); int number = 0;
        foreach (Biome b in hub.Atlas.Biomes)
        {
            hub.OpenBiome(b); Pump(700); Shot(w, dir + "/m" + number.ToString("00") + ".png"); if (number % 6 == 1 || number == 12) { scroll.ScrollToVerticalOffset(520); Pump(150); Shot(w, dir + "/m" + number.ToString("00") + "b.png"); scroll.ScrollToVerticalOffset(1040); Pump(150); Shot(w, dir + "/m" + number.ToString("00") + "c.png"); } number++;
        }
        var map = Seek<WorldMap>((System.Windows.DependencyObject)w.FindName("BiomeBody")).First(); var missed = new List<string>(); foreach (Biome b in hub.Atlas.Biomes.GroupBy(x => x.Spot).Select(x => x.First())) { map = Seek<WorldMap>((System.Windows.DependencyObject)w.FindName("BiomeBody")).First(); map.Press(map.Middle(b.Spot)); w.UpdateLayout(); if (text("BiomeName") != b.Name) missed.Add(b.Name); } Ok("every place on the map opens its page " + string.Join(", ", missed), missed.Count == 0);
        foreach (var size in new[] { new System.Windows.Size(960, 640), new System.Windows.Size(1700, 950) }) { w.Width = size.Width; w.Height = size.Height; hub.OpenBiome(hub.Atlas.Biomes[0]); Pump(500); Shot(w, dir + "/ms" + size.Width + ".png"); hub.OpenItem(hub.Wiki.Find("Minishark")); Pump(700); Shot(w, dir + "/as" + size.Width + ".png"); }
        // how long the new scenes take to draw
        } go("BiomesTab"); foreach (string kind in new[] { items ? "weapons" : "biomes" })
        {
            double most = 0; string slow = ""; foreach (object o in kind == "biomes" ? hub.Atlas.Biomes.Cast<object>().Where((x, i) => i % 3 == 0) : new[] { "Zenith", "Last Prism", "Minishark", "Star Wrath" }.Select(hub.Wiki.Find).Cast<object>())
            {
                hub.Open(o); Pump(500); Stage stage = kind == "biomes" ? (Stage)((System.Windows.Controls.Border)w.FindName("BiomeHost")).Child : Seek<WeaponStage>((System.Windows.DependencyObject)w.FindName("WikiBody")).First(); var dv = new System.Windows.Media.DrawingVisual(); var easel = Hidden2<Easel>(stage); var sw = System.Diagnostics.Stopwatch.StartNew(); double from = Hidden3(stage);
                for (int i = 0; i < 40; i++) using (var dc = dv.RenderOpen()) { easel.Dc = dc; easel.Size = 1; easel.Cx = easel.Cy = 0; typeof(Stage).GetMethod("Paint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(stage, new object[] { dc, from + i * .07, stage.ActualWidth, stage.ActualHeight }); }
                double t = sw.Elapsed.TotalMilliseconds / 40; if (t > most) { most = t; slow = o.ToString(); }
            }
            Ok("scenes of " + kind + " draw in " + most.ToString("0.00") + " ms at most (" + slow + ")", most < 6);
        }
        go("FishingTab");
    }
    static double Hidden3(Stage s) { return (double)typeof(Stage).GetProperty("Now", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(s, null); }
    static void Piece(System.Windows.FrameworkElement e, string file)
    {
        if (e == null) return; var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)e.ActualWidth, (int)e.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); var dv = new System.Windows.Media.DrawingVisual(); using (var dc = dv.RenderOpen()) dc.DrawRectangle(new System.Windows.Media.VisualBrush(e), null, new System.Windows.Rect(0, 0, e.ActualWidth, e.ActualHeight)); b.Render(dv); Png(b, file);
    }
}
