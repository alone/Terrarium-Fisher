using System;
using System.Collections.Generic;
using System.Linq;

static partial class Tests
{
    static Belongings Bag(Wiki w, params object[] what) // name, count, name, count...
    {
        var b = new Belongings { Character = "Ann", World = "Test", Life = 100 }; for (int i = 0; i < what.Length; i += 2) b.Items[w.Find((string)what[i]).Id] = (int)what[i + 1]; return b;
    }

    // The builds' steps and advice, with made-up inventories.
    static void Paths()
    {
        Wiki w = new Wiki(); Guide g = new Guide(w); Builds p = new Builds(w, g); var none = new HashSet<int>(); string[] roles = Guide.Classes.Select(c => c.ToLowerInvariant()).ToArray();
        Func<string, Step> step = n => p.Steps.First(s => s.Name == n);
        Ok("13 steps, and every class has a weapon, armor and accessories in each", p.Steps.Count == 13 && p.Steps.Skip(1).All(s => roles.All(r => { var a = p.Goals(s, r, null, none); return a.Count(x => x.Group == "Weapon" && !x.Extra) == 1 && a.Count(x => x.Group == "Armor") >= 2 && a.Count(x => x.Group == "Accessories") == 5; })));
        var used = g.Bosses.Select(b => b.Gear).Distinct().ToList(); Ok("every set of the boss guide has a step", used.All(x => p.Steps.Any(s => s.Gear == x)) && p.Steps.Skip(1).All(s => s.Bosses.All(b => b.Gear == s.Gear)));

        Belongings b0 = Bag(w); Ok("a new world starts at the first step", p.At(b0, 0, "melee", none) == 0 && p.At(null, 0, "melee", none) == 0);
        b0.Beaten.Add("downedBoss1"); Ok("a beaten boss moves you on", p.Steps[p.At(b0, 0, "melee", none)].Name == "The evil boss");
        b0.Beaten.Add("downedBoss3"); Ok("a skipped optional boss doesn't hold you back", p.Steps[p.At(b0, 0, "melee", none)].Name == "Wall of Flesh");
        b0.Hardmode = true; b0.Beaten.Add("downedMechBoss1"); Ok("one mechanical boss isn't all three", p.Steps[p.At(b0, 0, "melee", none)].Name == "Mechanical bosses");
        Ok("moving on by hand is kept, and never goes past the end", p.At(b0, 8, "melee", none) == 8 && p.At(b0, 99, "melee", none) == p.Steps.Count - 1);

        List<Need> miss; Ok("materials there: it can be made", p.Near(w.Find("Molten Helmet"), Bag(w, "Hellstone Bar", 10), out miss) == 1 && miss.Count == 0);
        double half = p.Near(w.Find("Molten Helmet"), Bag(w, "Hellstone Bar", 5), out miss); Ok("half the bars is half way, and the ore for the rest is missing", half > .4 && half < .7 && miss.Any(n => n.Item.Name == "Hellstone" && n.Count == 15));
        p.Near(w.Find("Molten Helmet"), Bag(w), out miss); Ok("nothing there: nothing is close", p.Near(w.Find("Molten Helmet"), Bag(w), out miss) == 0 && miss.Count > 0);
        Ok("any wood will do where the game says so", p.Near(w.Find("Campfire"), Bag(w, "Boreal Wood", 10, "Torch", 5), out miss) == 1);

        var first = p.Goals(p.Steps[0], "melee", Bag(w, "Wood", 44), none); Goal todo = p.Next(first, false)[0];
        Ok("44 Wood: make a Work Bench first. " + p.Say(todo), todo.Ready && todo.Aim.Name == "Work Bench");
        var bars = p.Next(p.Goals(step("Queen Bee"), "melee", Bag(w, "Hellstone Bar", 10), none), false)[0]; Ok("what can be made comes first. " + p.Say(bars), bars.Ready && bars.Aim.Name == "Molten Helmet");

        var molten = p.Goals(step("Queen Bee"), "melee", Bag(w, "Night's Edge", 1, "Hellstone Bar", 25), none).Where(x => x.Group == "Armor").ToList(); Ok("25 bars don't make a set that takes 45", molten.Count(x => x.Ready) < 3 && molten.Any(x => x.Ready)); Ok("what's left to gather leaves out the bars the other pieces take", molten.First(x => x.Label == "Body").Missing.Any(n => n.Item.Name == "Hellstone" && n.Count == 60));

        Func<string, string, Belongings, HashSet<int>, string, Goal> goal = (s, r, b, seen, item) => p.Goals(step(s), r, b, seen).First(x => x.Choices.Any(i => i.Name == item));
        Ok("Lightning Boots stand for the Hermes Boots in them", goal("Eye of Cthulhu", "melee", Bag(w, "Lightning Boots", 1), none, "Hermes Boots").Done);
        Ok("a later weapon counts as well", goal("Eye of Cthulhu", "melee", Bag(w, "Night's Edge", 1), none, "Starfury").Done);
        Ok("Gold does as well as Platinum", p.Goals(step("Eye of Cthulhu"), "melee", Bag(w, "Gold Helmet", 1, "Gold Chainmail", 1, "Gold Greaves", 1), none).Where(x => x.Group == "Armor").All(x => x.Done));
        var before = new HashSet<int> { w.Find("Hermes Boots").Id, w.Find("Ironskin Potion").Id }; Ok("boots once seen stay yours, a potion that's gone doesn't", goal("Eye of Cthulhu", "melee", Bag(w), before, "Hermes Boots").Done && !goal("Eye of Cthulhu", "melee", Bag(w), before, "Ironskin Potion").Done);

        Belongings red = Bag(w); red.Crimson = true; Func<Belongings, List<string>> evil = b => p.Goals(step("The evil boss"), "melee", b, none).SelectMany(x => x.Choices).Select(i => i.Name).ToList();
        Ok("only what your world has: Corruption or Crimson", !evil(red).Contains("Ball O' Hurt") && evil(red).Contains("The Rotted Fork") && evil(Bag(w)).Contains("Ball O' Hurt") && !evil(Bag(w)).Contains("The Rotted Fork"));
        Func<bool, List<string>> worn = x => { Belongings b = Bag(w); b.Expert = x; return p.Goals(step("The evil boss"), "melee", b, none).Where(y => y.Group == "Accessories").Select(y => y.Aim.Name).ToList(); };
        Ok("what only Treasure Bags hold is left out of a Classic world, and something else takes its place", worn(true).Contains("Shield of Cthulhu") && !worn(false).Contains("Shield of Cthulhu") && worn(false).Count == 5);
        var wall = p.Steps.FindIndex(s => s.Beaten.Contains("hardMode")); var late = p.Steps.Take(wall + 1).SelectMany(s => roles.SelectMany(r => p.Next(p.Goals(s, r, Bag(w), none), false))).Where(x => w.Hardmode(x.Aim) == true).ToList(); Ok("no tip before Hardmode asks for something from it", late.Count == 0);
        var said = p.Steps.SelectMany(s => roles.SelectMany(r => p.Goals(s, r, Bag(w), none))).Select(x => new { x.Aim, Text = p.Say(x) }).ToList(); var dumb = said.Where(x => x.Text.Contains("wiki says more") || x.Text.Contains("..") || x.Text.Contains("  ") || x.Text.Contains("(-")).Select(x => x.Aim.Name + " => " + x.Text).Distinct().ToList();
        Ok("every tip says where to go. " + string.Join(" | ", dumb.Take(6)), dumb.Count == 0);
    }

    static void Follow(System.Windows.Window w, MainWindow m, string dir)
    {
        Hub hub = Hidden<Hub>(m, "hub"); for (int i = 0; i < 100 && hub.Text == null; i++) Pump(50); BuildsTab tab = Hidden<BuildsTab>(m, "builds"); ((System.Windows.Controls.RadioButton)w.FindName("BuildsTab")).IsChecked = true; Pump(800); Shot(w, dir + "/f1.png");
        tab.Look(Bag(hub.Wiki, "Copper Shortsword", 1, "Wood", 44, "Gel", 5, "Wood Helmet", 1)); Pump(500); Shot(w, dir + "/f2.png");
        Belongings b = Bag(hub.Wiki, "Night's Edge", 1, "Hellstone Bar", 25, "Lightning Boots", 1, "Ironskin Potion", 3); b.Life = 300; b.Beaten.Add("downedBoss1"); b.Beaten.Add("downedBoss2"); tab.Look(b); Pump(900); Shot(w, dir + "/f3.png");
        ((System.Windows.Controls.ScrollViewer)w.FindName("BuildScroll")).ScrollToVerticalOffset(420); Pump(200); Shot(w, dir + "/f4.png");
        Ok("the page moved to the step after the last boss", ((System.Windows.Controls.TextBlock)w.FindName("BuildStep")).Text.StartsWith("Step 4 of 13"));
        Func<string, System.Windows.Controls.CheckBox> tick = n => Hidden<List<System.Windows.Controls.CheckBox>>(tab, "ticks").First(x => System.Windows.Automation.AutomationProperties.GetName(x).StartsWith(n + ",")); Action<string> click = n => { tick(n).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump(100); };
        Ok("what the game shows is ticked and stays so", tick("Night's Edge").IsChecked == true && !tick("Night's Edge").IsEnabled); var bar = (System.Windows.Controls.Primitives.UniformGrid)w.FindName("BuildBar"); Func<int> full = () => bar.Children.OfType<System.Windows.Controls.Border>().Count(x => x.Tag != null); int two = full(); click("Bezoar"); Pump(500); Ok("a box can be ticked by hand", tick("Bezoar").IsChecked == true && tick("Bezoar").IsEnabled);
        Ok("the bar has a piece for each thing and fills by one", bar.Children.Count == 9 && two == 2 && full() == 3); Shot(w, dir + "/f6.png"); click("Bezoar"); Ok("and unticked again", tick("Bezoar").IsChecked == false);
        for (int c = 0; c < 4; c++) { tab.Follow(c); for (int n = 0; n < 13; n++) { tab.Show(n); w.UpdateLayout(); Pump(1); } } Ok("every step draws for every class", true);
        w.Width = 960; w.Height = 640; tab.Show(5); Pump(700); Shot(w, dir + "/f5.png"); var tabs = (System.Windows.FrameworkElement)w.FindName("Tabs"); var close = (System.Windows.FrameworkElement)w.FindName("Minimise"); double end = tabs.TranslatePoint(new System.Windows.Point(tabs.ActualWidth, 0), w).X, start = close.TranslatePoint(new System.Windows.Point(0, 0), w).X; Ok("nine tabs fit the smallest window: " + (int)end + " of " + (int)start, end <= start - 100);
    }
}
