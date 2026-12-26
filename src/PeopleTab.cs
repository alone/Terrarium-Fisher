// The NPCs tab: how to build houses, and everyone who can live in them with what they need, like and sell.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class PeopleTab
{
    readonly Hub hub; readonly BossStage scene = new BossStage(); readonly Leaf leaf; readonly StackPanel list; readonly List<Button> rows = new List<Button>(); Person current; bool open; // current: null is the house guide

    public PeopleTab(Hub hub)
    {
        this.hub = hub; hub.Get<Border>("PersonHost").Child = scene; scene.Arrived += (earth, color) => hub.Dress("PersonsPage", "PersonGround", earth, color);
        leaf = new Leaf(hub, hub.Get<StackPanel>("PersonBody")); list = hub.Get<StackPanel>("People"); List(); hub.Refreshed += delegate { List(); if (open) Draw(current, false); };
    }

    public void Shown() { string s; if (open) return; hub.Stats.Other.TryGetValue("person", out s); Draw(s == null ? null : hub.Census.Person(s), true); }
    public void Open(Person p) { if (open && p == current) return; Draw(p, true); hub.Stats.Other["person"] = p == null ? "" : p.Name; hub.Save(); }

    void List()
    {
        list.Children.Clear(); rows.Clear(); Row(null, "How to get started", "Build a house for them"); foreach (Person p in hub.Census.People) Row(p, p.Name, p.Role); Mark();
    }

    void Row(Person p, string name, string role)
    {
        DockPanel d = new DockPanel { Margin = new Thickness(8, 5, 6, 5) }; ImageSource art = p == null ? hub.Pictures.Item(25) : hub.Look(p); Image im = Hub.Picture(art, 34, 34); im.Margin = new Thickness(0, 0, 11, 0); d.Children.Add(im);
        StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; TextBlock t = hub.Words(name, 14); words.Children.Add(t); TextBlock r = hub.Words("", 12, "Muted"); if (p != null && p.Hardmode) { System.Windows.Documents.Run late = new System.Windows.Documents.Run("Hardmode, "); late.Foreground = (Brush)hub.Window.FindResource("LateText"); r.Inlines.Add(late); role = MobsTab.Lower(role); } r.Inlines.Add(role); words.Children.Add(r); d.Children.Add(words);
        Button row = new Button { Style = (Style)hub.Window.FindResource("Caption"), Width = double.NaN, Height = double.NaN, Tag = p, Content = d, Cursor = System.Windows.Input.Cursors.Hand, Foreground = (Brush)hub.Window.FindResource("Text"), Template = (ControlTemplate)hub.Window.FindResource("BossRow") };
        AutomationProperties.SetName(row, name + ", " + role); row.Click += delegate { Open(p); }; if (p == null) row.Margin = new Thickness(0, 0, 0, 8); rows.Add(row); list.Children.Add(row);
    }

    void Mark()
    {
        foreach (Button r in rows)
        {
            bool on = open && r.Tag == current; ((TextBlock)((StackPanel)((DockPanel)r.Content).Children[1]).Children[0]).FontWeight = on ? FontWeights.Bold : FontWeights.Normal; if (on) r.SetResourceReference(Control.BackgroundProperty, "Raised"); else r.Background = Brushes.Transparent;
            if (on) { Button at = r; r.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate { if (at == rows[0]) hub.Get<ScrollViewer>("PeopleScroll").ScrollToTop(); else at.BringIntoView(); })); }
        }
    }

    void Draw(Person p, bool moved)
    {
        current = p; open = true; hub.Here = p; Mark(); leaf.Body.Children.Clear();
        hub.Get<TextBlock>("PersonName").Text = p == null ? "How to get started" : p.Name; hub.Get<Border>("PersonStage").Visibility = p != null && p.Hardmode ? Visibility.Visible : Visibility.Collapsed; hub.Get<TextBlock>("PersonWhat").Text = p == null ? "Building houses" : p.Role;
        hub.Fill(hub.Get<TextBlock>("PersonAbout"), p == null ? "Give people a home and they move in by themselves, one by one. Each brings a shop or a service you'll want." : p.About); if (p == null) Guide(); else Page(p);
        if (moved || !scene.Ready) { Home home = p == null ? null : hub.Census.Best(p); if (p == null) scene.Show("forest", new[] { 22, 17, 18, 20 }.Select(n => hub.Wiki.Npcs[n]).ToList(), hub.Pictures, false); else scene.Show(p.Name == "Old Man" ? "dungeon" : p.Name == "Skeleton Merchant" ? "caverns" : p.Name == "Mystic Slime" ? "jungletop" : home != null ? home.Biome.Scene : p.Name == "Santa Claus" ? "snow" : "forest", new[] { p.Npc }, hub.Pictures, true); }
        if (!moved) return; hub.Get<ScrollViewer>("PersonScroll").ScrollToTop(); Hub.Arrive(leaf.Body, 0, 10); Hub.Arrive(hub.Get<StackPanel>("PersonWords"), -12, 0);
    }

    // ---- one person

    void Page(Person p)
    {
        Census all = hub.Census; bool settles = p.Tag == "Moves in" || p.Name == "Santa Claus"; StackPanel page = leaf.Body;

        // portrait beside the steps
        DockPanel top = new DockPanel(); ImageSource face = hub.Pictures.Portrait(p.Portrait); if (face != null) { Image im = Hub.Picture(face, 150, 150); Border frame = new Border { Child = im, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(2), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 20, 0), Padding = new Thickness(4) }; frame.SetResourceReference(Border.BackgroundProperty, "Inset"); frame.SetResourceReference(Border.BorderBrushProperty, "Line"); top.Children.Add(frame); }
        StackPanel right = new StackPanel(); Leaf steps = new Leaf(hub, right); List<string> how = p.Move.ToList(); if (settles && p.Name != "Guide" || p.Tag.StartsWith("Town ") && p.Name != "Cool Slime") how.Add("Have an empty house ready.");
        steps.Points(settles || p.Tag.StartsWith("Town ") ? "How to get " + The(p) + " to move in" : p.Tag == "Visits" ? "How to get a visit" : "Where to find " + The(p), how, "Gold", settles || p.Tag.StartsWith("Town ")); if (how.Last().StartsWith("Have an empty")) right.Children.Add(hub.Link("How to build a house", () => Open(null))); top.Children.Add(right); leaf.Add(top);
        Affair by = all.Affairs.FirstOrDefault(a => a.Brings == p); if (by != null) { WrapPanel w = Leaf.Wrap(new[] { (UIElement)hub.Door(by, "comes first") }); w.Margin = new Thickness(0, 8, 0, 0); right.Children.Add(w); }

        leaf.Points("What " + The(p) + " does for you", p.Does); if (p.Name == "Angler") Angler();
        Home home = settles ? all.Best(p) : null; if (home != null) Living(p, home); if (settles) Feelings(p); Shop(p); leaf.Points("Good to know", p.Tips); leaf.Turn(all.People, p, Open);
    }

    static string The(Person p) { return p.Name == "Santa Claus" ? p.Name : "the " + p.Name; }
    static string Prices(double x) { int off = (int)Math.Round((1 - x) * 100); return off > 0 ? "everything costs " + off + "% less" : off < 0 ? "everything costs " + -off + "% more" : "prices stay normal"; }

    // ---- what the Angler pays, and what he asks for

    void Angler()
    {
        Wiki wiki = hub.Wiki; leaf.Head("Promised rewards"); leaf.Text("These quests always pay the same thing.", 14, "Muted"); leaf.Add(Leaf.Wrap(wiki.Gifts.Select(g => (UIElement)hub.Chip(g.Value, null, Wiki.Nth(g.Key) + " quest"))));

        leaf.Head("What the other quests pay"); Pay now = wiki.Pays.First(x => x.Kind == "coins" && !x.Hardmode); Func<Pay, int, string> coins = (x, k) => { string lo = Wiki.Coins(x.Lo[k]), hi = Wiki.Coins(x.Hi[k]); return (lo.EndsWith(" gold") ? lo.Replace(" gold", "") : lo) + " to " + hi; };
        leaf.Text("Always coins: " + coins(now, 0) + " at first, " + coins(now, 2) + " from your 150th quest. Hardmode doubles that.");
        leaf.Text("With them comes one thing from the first group below, and with some luck bait and a decoration too. The numbers are your chances.", 14, "Muted");
        Odds(null, "", new[] { "1st quest", "50th", "150th on" }, null);
        List<Pay> main = wiki.Pays.Where(x => x.Kind == "main" && !wiki.Pieces.Contains(x.Item)).ToList(), potions = wiki.Pays.Where(x => x.Kind == "potion").ToList(), show = wiki.Pays.Where(x => x.Kind == "decoration").ToList(); Func<List<Pay>, double[]> sum = l => Enumerable.Range(0, 3).Select(k => l.Sum(x => x.Odds[k])).ToArray();
        Odds(wiki.Pieces, "One of these, and never one you already have. All but the bobber go into the {Fish Finder} and the {Angler Tackle Bag}.", null, wiki.PieceOdds);
        // clothes come as a whole set, so they share their odds
        foreach (List<Pay> set in main.GroupBy(x => string.Join(" ", x.Odds)).Select(g => g.ToList()).OrderBy(g => g[0].Hardmode ? 1 : 0).ThenBy(g => g[0].From).ThenByDescending(g => g[0].Odds[2]))
        {
            Pay x = set[0]; string from = x.From > 1 ? (wiki.Gifts.ContainsValue(x.Item) ? "another one, from your " : "from your ") + Wiki.Nth(x.From) + " quest on" : ""; Odds(set.Select(y => y.Item), set.Count > 1 ? "All three together" : (x.Hardmode ? "Only in Hardmode" + (from == "" ? "" : ", ") : "") + (x.Hardmode || from == "" ? from : char.ToUpper(from[0]) + from.Substring(1)), null, x.Odds);
        }
        Odds(potions.Select(x => x.Item), "Otherwise " + potions[0].Lo[0] + " to " + potions[0].Hi[0] + " of one of these", null, sum(potions));
        TextBlock too = hub.Words("With some luck, on top of that", 14, null, true); too.Margin = new Thickness(0, 12, 0, 7); leaf.Add(too);
        foreach (Pay x in wiki.Pays.Where(y => y.Kind == "bait")) { int last = x.Odds[2] > 0 ? 2 : 1; Odds(new[] { x.Item }, x.Lo[0] + " to " + x.Hi[0] + " of them at first, " + x.Lo[last] + " to " + x.Hi[last] + " later", null, x.Odds); }
        Odds(show.Select(x => x.Item), "One of these " + show.Count + " decorations", null, sum(show));

        leaf.Head("The fish he asks for"); leaf.Text("There are " + wiki.Quests.Count + ". He only asks for those that live in your world, and each bites only on its day.", 14, "Muted");
        Dictionary<string, string> any = new Dictionary<string, string> { { "Forest", "or elsewhere up here" }, { "Underground", "in any cave" }, { "Caverns", "in any deep cave" }, { "Bee Hive", "in honey" }, { "Floating islands", "in their lakes" } };
        foreach (IGrouping<string, Quest> g in wiki.Quests.GroupBy(q => q.Place).OrderBy(g => hub.Atlas.Biomes.IndexOf(hub.Atlas.Find(g.Key))))
        {
            string note; any.TryGetValue(g.Key, out note); DockPanel d = new DockPanel { Margin = new Thickness(0, 0, 0, 6) }; Button place = hub.Door(hub.Atlas.Find(g.Key), note); place.Width = 226; place.HorizontalContentAlignment = HorizontalAlignment.Left; place.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(place);
            d.Children.Add(Leaf.Wrap(g.OrderBy(q => q.Hardmode ? 1 : 0).ThenBy(q => q.Fish.Name).Select(q => (UIElement)hub.Chip(q.Fish, null, string.Join(", ", new[] { q.Depth, q.Hardmode ? "Hardmode" : "", q.Boss ? "after a first boss" : "" }.Where(s => s != "")) == "" ? null : string.Join(", ", new[] { q.Depth, q.Hardmode ? "Hardmode" : "", q.Boss ? "after a first boss" : "" }.Where(s => s != "")))))); leaf.Add(d);
        }
    }

    // A row of the table of rewards: what it is, and its chance at three moments.
    void Odds(IEnumerable<Item> items, string note, string[] heads, double[] odds)
    {
        Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); for (int k = 0; k < 3; k++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) }); TextBlock t = odds == null ? hub.Words(heads[k], 13, "Muted") : hub.Words(odds[k] == 0 ? "" : Wiki.Percent(odds[k]), 15, null, true); t.TextAlignment = TextAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, k + 1); g.Children.Add(t); }
        if (items == null) { g.Margin = new Thickness(14, 4, 14, 5); leaf.Add(g); return; }
        List<Item> all = items.ToList(); StackPanel left = new StackPanel(); WrapPanel w = new WrapPanel(); foreach (Item i in all) w.Children.Add(all.Count > 3 ? hub.Slot(i, 1, 40) : hub.Chip(i)); left.Children.Add(w); if (note != "") { TextBlock t = hub.Rich(note, 13, "Muted"); t.Margin = new Thickness(2, 0, 0, 3); left.Children.Add(t); }
        g.Children.Add(left); Border c = hub.Card(g); c.Padding = new Thickness(10, 7, 14, 3); c.Margin = new Thickness(0, 0, 0, 4); leaf.Add(c); System.Windows.Automation.AutomationProperties.SetName(c, string.Join(", ", all) + ": " + string.Join(", ", odds.Select(Wiki.Percent)));
    }

    void Living(Person p, Home h)
    {
        leaf.Head("The best home"); List<UIElement> row = new List<UIElement> { hub.Door(h.Biome, "build the house here") }; foreach (Person n in h.With) row.Add(hub.Door(n, "next door")); leaf.Add(Leaf.Wrap(row));
        bool sells = hub.Wiki.Stock(p.Id).Count > 0; string trade = p.Name == "Goblin Tinkerer" || sells ? "Together, " + Prices(h.Price) + " than usual at " + The(p) + "'s." : "This keeps " + The(p) + " happy."; leaf.Text(trade + " The neighbours are fine with it too.", 14, "Muted");
    }

    void Feelings(Person p)
    {
        Census all = hub.Census; if (p.Name == "Princess") { leaf.Head("Who gets along with whom"); leaf.Text("The Princess loves living next to anyone, and everyone likes having her around."); return; }
        List<Mood> mine = p.Moods.Where(m => m.Place != null || all.Person(m.Other) != null).ToList(); if (mine.Count == 0) return; leaf.Head("Likes and dislikes"); StackPanel box = new StackPanel(); string[] names = { "Hates", "Dislikes", "", "Likes", "Loves" };
        for (int level = 2; level >= -2; level--)
        {
            List<Mood> these = mine.Where(m => m.Level == level).OrderBy(m => m.Place == null ? 1 : 0).ToList(); if (these.Count == 0) continue;
            Grid g = new Grid { Margin = new Thickness(0, box.Children.Count == 0 ? 0 : 6, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) }); g.ColumnDefinitions.Add(new ColumnDefinition()); TextBlock t = hub.Words(names[level + 2], 14, level > 0 ? "Place" : "Danger", true); t.Margin = new Thickness(0, 13, 8, 0); g.Children.Add(t);
            WrapPanel w = Leaf.Wrap(these.Select(m => (UIElement)hub.Door(m.Place != null ? (object)all.Place(m) : all.Person(m.Other)))); Grid.SetColumn(w, 1); g.Children.Add(w); box.Children.Add(g);
        }
        leaf.Add(box); List<Person> fans = all.People.Where(x => x != p && x.Name != "Princess" && all.Feels(x, p) > 0).ToList(), foes = all.People.Where(x => x != p && all.Feels(x, p) < 0).ToList();
        string say = (fans.Count > 0 ? "Liked by the " + And(fans) + ". " : "") + (foes.Count > 0 ? "Not liked by the " + And(foes) + "." : ""); if (say != "") leaf.Text(say, 14, "Muted");
    }
    static string And(List<Person> all) { return all.Count == 1 ? all[0].Name : string.Join(", ", all.Take(all.Count - 1)) + " and " + all.Last(); }

    void Shop(Person p)
    {
        List<Source> all = hub.Wiki.Stock(p.Id).GroupBy(s => s.Item.Id).Select(g => g.First()).ToList(); if (all.Count == 0) return; string pylon = " Pylon"; List<Source> goods = all.Where(s => !s.Item.Name.EndsWith(pylon)).ToList();
        Func<Source, Func<UIElement>> chip = s => () => hub.Chip(s.Item, null, Wiki.Coins(s.Price) + (s.Detail == "" ? "" : ", " + s.Detail)); Func<Source, bool> always = s => s.Detail == "";
        List<Source> steady = goods.Where(always).OrderBy(s => s.Price < 0 ? 1 : 0).ThenBy(s => Math.Abs(s.Price)).ToList(), rest = goods.Where(s => !always(s)).ToList();
        if (p.Name == "Traveling Merchant") { leaf.Head("What may be for sale"); leaf.Text("You'll see a handful of these each visit.", 14, "Muted"); } else if (steady.Count > 0) leaf.Head("Always for sale");
        leaf.Capped(steady.Select(chip).ToList(), 18, "things"); if (rest.Count == 0) return; leaf.Head(steady.Count == 0 ? "For sale, depending on the day" : "Only for sale sometimes"); leaf.Capped(rest.Select(chip).ToList(), 14, "things");
    }

    // ---- how to get started

    static readonly string[,] needs = {
        { "Wood", "A closed shell", "Blocks, doors or platforms all around, corners too. Together with the space inside it has to be at least 60 tiles, so 10 wide and 6 high is the smallest. 750 is too big." },
        { "Wood Wall", "Walls behind", "Fill the whole background. The walls that caves and the Dungeon come with don't count, so take those down first." },
        { "Torch", "A light", "A torch is enough. Candles, lanterns, lamps and fireplaces work too." },
        { "Work Bench", "Something flat", "A table or a work bench. Bookcases, dressers, pianos and bathtubs count as well." },
        { "Wooden Chair", "Somewhere to sit", "A chair, a sofa, a bed, a throne or even a toilet." },
        { "Wooden Door", "A way in", "A door, a trap door, a tall gate, or a platform in the floor, ceiling or side." } };

    void Guide()
    {
        leaf.Head("What makes a house"); leaf.Text("The game checks six things. A room that has all of them is a house, however plain it is.");
        for (int i = 0; i < needs.GetLength(0); i++)
        {
            DockPanel d = new DockPanel(); Button b = hub.Slot(hub.Wiki.Find(needs[i, 0]), 1, 44); b.Margin = new Thickness(0, 0, 14, 0); b.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(b); StackPanel w = new StackPanel(); w.Children.Add(hub.Words(needs[i, 1], 15, null, true)); w.Children.Add(hub.Rich(needs[i, 2], 14, "Muted")); d.Children.Add(w); Border c = hub.Card(d); c.Padding = new Thickness(10, 9, 14, 9); c.Margin = new Thickness(0, 0, 0, 5); leaf.Add(c);
        }
        leaf.Points("Step by step", new List<string> { "Chop trees until you have about 100 {Wood}, and kill a few slimes for Gel to make torches.", "Craft a {Work Bench} and put it down. Stand next to it to make a {Wooden Chair}, a {Wooden Door}, a {Wooden Table} and {Wood Wall}.", "Build the shell, 12 blocks wide and 8 high. Leave a gap of 3 for the door.", "Fill the back with {Wood Wall}, then put in the door, table, chair and a {Torch}.", "Open your inventory, click the little house icon beside your armor, then the question mark, and click inside the room. The game tells you what's missing.", "Wait for the day. People move in by day, once you've done what they ask for. Their pages on the left say what that is." }, "Gold", true);

        leaf.Head("Houses to copy"); foreach (Plan p in Houses.All) Example(p);
        leaf.Points("Nobody moves in?", new List<string> { "Someone may have the room already. Each person needs a room alone, though a pet can share it.", "Check for a hole. One missing wall or corner is enough, and an open door is fine.", "Leave some clear floor. They need a spot to stand, three blocks wide with nothing on it.", "Nobody moves in at night, or during an invasion or a Solar Eclipse.", "Stay away from evil. Too much Corruption or Crimson within about 45 blocks spoils the house. {Sunflower} helps.", "You can choose who lives where. In the house menu, click a face and then the room." }, "Danger");

        leaf.Head("Keep them happy"); leaf.Text("Happy people sell for less, down to three quarters of the price. Unhappy ones charge up to half more."); leaf.Points(null, new List<string> { "Build in a biome they like. Each has one they like and one they don't.", "Put friends next door. Whoever lives within 25 blocks counts as a neighbour.", "Don't crowd them. More than three neighbours that close annoys everyone.", "Give each group its own place. More than 120 blocks between two groups is ideal.", "Talk to them and click Happiness to hear what bothers them." });
        Together(); leaf.Head("Travel between your towns"); leaf.Text("Pylons teleport you from one town to another. Anyone with a shop sells the one for the biome they live in, as long as someone else lives nearby. It works while two people live around it."); leaf.Add(Leaf.Wrap(hub.Atlas.Biomes.Where(b => b.Pylon != null).GroupBy(b => b.Pylon).Select(g => (UIElement)hub.Chip(g.Key, null, g.First().Name))));
    }

    // Three people for each biome who are glad to have each other. Nobody is needed in two places.
    void Together()
    {
        Census all = hub.Census; List<Person> free = all.People.Where(p => p.Tag == "Moves in" && p.Name != "Princess").ToList(); leaf.Head("Neighbours who get along"); leaf.Text("One group for each biome. Together with a Princess they're happier still.", 14, "Muted");
        foreach (KeyValuePair<Biome, List<Person>> g in all.Groups())
        {
            DockPanel d = new DockPanel { Margin = new Thickness(0, 0, 0, 2) }; Button place = hub.Door(g.Key); place.Width = 206; place.HorizontalContentAlignment = HorizontalAlignment.Left; place.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(place); d.Children.Add(Leaf.Wrap(g.Value.Select(p => (UIElement)hub.Door(p)))); leaf.Add(d);
        }
    }

    static readonly object desk = new object(); static readonly Dictionary<Plan, BitmapSource> drawn = new Dictionary<Plan, BitmapSource>(); static Pictures from;
    void Example(Plan p)
    {
        StackPanel box = new StackPanel(); box.Children.Add(hub.Words(p.Name, 16, null, true)); TextBlock about = hub.Rich(p.About, 14); about.Margin = new Thickness(0, 3, 0, 9); box.Children.Add(about);
        int high = (p.High + (p.Sky == "cave" ? 5 : 4)) * 16; Border shot = new Border { Height = high, MaxWidth = Houses.Wide * 16, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Left }; shot.SetResourceReference(Border.BackgroundProperty, "Bed"); box.Children.Add(shot); Pictures pictures = hub.Pictures;
        Action<BitmapSource> hang = b => { if (b == null) return; Image im = new Image { Source = b, Width = Houses.Wide * 16, Height = high, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor); AutomationProperties.SetName(im, "Picture of the house: " + p.Name); shot.Child = new Viewbox { Child = im, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; };
        if (pictures.Loader == null) shot.Visibility = Visibility.Collapsed;
        else ThreadPool.QueueUserWorkItem(delegate { BitmapSource b = null; lock (desk) { if (from != pictures) { drawn.Clear(); from = pictures; } if (!drawn.TryGetValue(p, out b)) { try { b = Pictures.Of(Houses.Draw(p, hub.Wiki, pictures)); } catch (Exception) { } drawn[p] = b; } } shot.Dispatcher.BeginInvoke(new Action(delegate { hang(b); })); });
        TextBlock take = hub.Words("What it takes", 13, "Muted"); take.Margin = new Thickness(0, 10, 0, 6); box.Children.Add(take); box.Children.Add(Leaf.Wrap(p.Takes(hub.Wiki).Select(n => (UIElement)hub.Chip(n.Item, n.Count.ToString()))));
        TextBlock raw = hub.Rich("That's " + string.Join(", ", p.Raw(hub.Wiki).OrderByDescending(x => x.Value).Select(x => x.Value + " {" + x.Key.Name + "}")) + " to gather.", 14, "Muted"); raw.Margin = new Thickness(0, 2, 0, 0); box.Children.Add(raw); Border c = hub.Card(box); c.Margin = new Thickness(0, 0, 0, 10); leaf.Add(c);
    }
}
