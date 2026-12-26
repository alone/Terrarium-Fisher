// The Wiki tab: like showing an item to the Guide, for every item in the game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

public class WikiRow
{
    public Item Item; public Hub Hub;
    public string Name { get { return Item.Name; } }
    public ImageSource Image { get { return Hub.Pictures.Item(Item.Id); } } // read when the row scrolls into view
    public override string ToString() { return Name; }
}

public class WikiTab
{
    static readonly string[] KindNames = { "All", "Weapons", "Armor", "Accessories", "Tools", "Potions", "Building", "Materials", "Carrying" };
    // Things people ask how to get, for the start page.
    static readonly string[] Projects = { "Night's Edge", "Terra Blade", "Zenith", "Terraspark Boots", "Ankh Shield", "Cell Phone", "Rod of Discord", "Celestial Shell", "Drill Containment Unit", "Wormhole Potion" };

    readonly Hub hub; readonly HouseStage scene = new HouseStage(); readonly WeaponStage action = new WeaponStage();
    readonly ListBox list; readonly TextBox search; readonly StackPanel body; readonly ScrollViewer scroll;
    readonly List<WikiRow> rows; readonly List<Item> trail = new List<Item>(); readonly Dictionary<string, RadioButton> kinds = new Dictionary<string, RadioButton>();
    HashSet<string> opened = new HashSet<string>(); int at = -1; string kind = "All"; bool filling; string carrying = "";
    Item Current { get { return at < 0 ? null : trail[at]; } } // null is the start page

    public WikiTab(Hub hub)
    {
        this.hub = hub; hub.Get<Border>("HouseHost").Child = scene; scene.Arrived += (earth, color) => hub.Dress("WikiPage", "WikiGround", earth, color);
        list = hub.Get<ListBox>("WikiList"); search = hub.Get<TextBox>("WikiSearch"); body = hub.Get<StackPanel>("WikiBody"); scroll = hub.Get<ScrollViewer>("WikiScroll");
        rows = hub.Wiki.Sorted.Select(i => new WikiRow { Item = i, Hub = hub }).ToList();
        foreach (string k in KindNames)
        {
            string name = k; RadioButton b = new RadioButton { Style = (Style)hub.Window.FindResource("Segment"), GroupName = "kind", Content = k, IsChecked = k == "All", FontSize = 13 };
            b.Checked += delegate { kind = name; Filter(); }; kinds[k] = b;
            hub.Get<WrapPanel>("Kinds").Children.Add(b);
        }
        kinds["Carrying"].Visibility = Visibility.Collapsed;
        search.TextChanged += delegate { Filter(); };
        search.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape) search.Clear();
            else if (e.Key == Key.Enter && list.Items.Count > 0) hub.OpenItem(((WikiRow)list.Items[0]).Item);
            else if (e.Key == Key.Down && list.Items.Count > 0)
            {
                list.SelectedIndex = Math.Max(0, list.SelectedIndex); list.ScrollIntoView(list.SelectedItem); list.UpdateLayout();
                ListBoxItem c = list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) as ListBoxItem; if (c != null) c.Focus(); e.Handled = true;
            }
        };
        list.SelectionChanged += delegate { WikiRow r = list.SelectedItem as WikiRow; if (!filling && r != null) hub.OpenItem(r.Item); };
        hub.Get<Button>("Back").Click += delegate { Step(-1); }; hub.Get<Button>("Forward").Click += delegate { Step(1); };
        hub.Get<Button>("WikiHome").Click += delegate { Visit(null); };
        hub.Get<Button>("Online").Click += delegate { if (Current != null) Process.Start("https://terraria.wiki.gg/wiki/" + Uri.EscapeDataString(Current.Name.Replace(' ', '_'))); };
        hub.Get<FrameworkElement>("WikiPage").PreviewKeyDown += (s, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Alt && e.Key == Key.System && (e.SystemKey == Key.Left || e.SystemKey == Key.Right)) { Step(e.SystemKey == Key.Left ? -1 : 1); e.Handled = true; }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { search.Focus(); search.SelectAll(); e.Handled = true; }
        };
        hub.Get<FrameworkElement>("WikiPage").PreviewMouseDown += (s, e) =>
        {
            if (e.ChangedButton == MouseButton.XButton1) { Step(-1); e.Handled = true; } else if (e.ChangedButton == MouseButton.XButton2) { Step(1); e.Handled = true; }
        };
        hub.Refreshed += delegate { scene.Load(hub.Pictures.Loader); list.Items.Refresh(); if (trail.Count > 0) Draw(false); };
        Filter();
    }

    public void Shown() { if (trail.Count == 0) Visit(null); }

    public void Carry()
    {
        string now = hub.Carried == null ? "" : string.Join(",", hub.Carried.Distinct().OrderBy(i => i));
        if (now == carrying) return;
        carrying = now; kinds["Carrying"].Visibility = now == "" ? Visibility.Collapsed : Visibility.Visible;
        if (now == "" && kind == "Carrying") kinds["All"].IsChecked = true; else if (kind == "Carrying") Filter();
        if (trail.Count > 0 && Current == null) Draw(false);
    }

    // ---- finding

    void Filter()
    {
        string q = search.Text.Trim(); hub.Get<TextBlock>("WikiSearchHint").Visibility = search.Text == "" ? Visibility.Visible : Visibility.Hidden;
        IEnumerable<WikiRow> found = rows;
        if (kind == "Carrying") { HashSet<int> ids = new HashSet<int>(hub.Carried ?? new int[0]); found = found.Where(r => ids.Contains(r.Item.Id)); }
        else if (kind != "All") found = found.Where(r => r.Item.Group == kind);
        if (q != "")
            found = found.Where(r => r.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderBy(r => r.Name.Equals(q, StringComparison.CurrentCultureIgnoreCase) ? 0 : r.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase) ? 1 : r.Name.IndexOf(" " + q, StringComparison.CurrentCultureIgnoreCase) >= 0 ? 2 : 3);
        List<WikiRow> shown = found.ToList();
        filling = true; list.ItemsSource = shown; list.SelectedItem = shown.FirstOrDefault(r => r.Item == Current);
        if (list.SelectedItem != null && q == "") list.ScrollIntoView(list.SelectedItem); else if (shown.Count > 0) list.ScrollIntoView(shown[0]);
        filling = false;
        TextBlock empty = hub.Get<TextBlock>("WikiEmpty"); empty.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        empty.Text = kind == "All" ? "No item is called \"" + q + "\"." : "Nothing here matches. Try the All filter.";
    }

    public void Open(Item i) { if (trail.Count == 0 || Current != i) Visit(i); }

    void Visit(Item i)
    {
        if (at < trail.Count - 1) trail.RemoveRange(at + 1, trail.Count - at - 1);
        if (trail.Count == 0 || trail[at] != i) { trail.Add(i); at = trail.Count - 1; }
        opened = new HashSet<string>(); Draw(true);
    }

    void Step(int by) { if (at + by < 0 || at + by >= trail.Count) return; at += by; opened = new HashSet<string>(); Draw(true); }

    // ---- the page

    void Draw(bool moved)
    {
        hub.Get<Button>("Back").IsEnabled = at > 0; hub.Get<Button>("Forward").IsEnabled = at < trail.Count - 1;
        hub.Get<Button>("Online").Visibility = Current == null ? Visibility.Collapsed : Visibility.Visible;
        filling = true; list.SelectedItem = ((List<WikiRow>)list.ItemsSource).FirstOrDefault(r => r.Item == Current);
        if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem); filling = false;
        if (action.Parent != null) ((Border)action.Parent).Child = null;
        body.Children.Clear(); hub.Here = Current;
        if (Current == null) Home(); else Page(Current);
        if (!moved) return;
        scroll.ScrollToTop(); Hub.Arrive(body, 0, 10); scene.Speak();
        Hub.Arrive(hub.Get<Grid>("Speech"), 14, 0);
    }

    void Say(string text) { hub.Get<TextBlock>("GuideSays").Text = text; }

    void Home()
    {
        Say(hub.Carried != null ? "I can see what you're carrying. Pick something and I'll tell you what it makes." : "Show me any item. I'll tell you how to get it and everything you can make with it.");
        List<Item> recent = trail.Where(i => i != null).Reverse().Distinct().Take(12).ToList();
        if (recent.Count > 0) { Head("Looked at recently"); Slots(recent); }
        if (hub.Carried != null) { Head("What you're carrying"); Slots(hub.Carried.Where(i => i > 0).Distinct().Select(i => hub.Wiki.Items.ContainsKey(i) ? hub.Wiki.Items[i] : null).Where(i => i != null)); }
        Head("Worth working towards");
        WrapPanel p = new WrapPanel(); foreach (Item i in Projects.Select(hub.Wiki.Find).Where(i => i != null)) p.Children.Add(hub.Chip(i)); body.Children.Add(p);
        if (hub.Text == null) body.Children.Add(new Border { Margin = new Thickness(0, 20, 0, 0), Child = hub.Words("Pictures and descriptions come from your copy of Terraria. They appear once the game is found; starting it once is enough.", 14, "Muted") });
    }

    void Head(string text) { TextBlock h = hub.Heading(text); if (body.Children.Count == 0) h.Margin = new Thickness(0, 2, 0, 10); body.Children.Add(h); }
    void Slots(IEnumerable<Item> items) { WrapPanel p = new WrapPanel(); foreach (Item i in items) p.Children.Add(hub.Slot(i)); body.Children.Add(p); }

    void Page(Item i)
    {
        Wiki wiki = hub.Wiki; List<Recipe> recipes = wiki.Recipes(i), uses = wiki.UsedIn(i); List<Source> sources = wiki.Sources(i); string place = wiki.Place(i); Recipe main = wiki.Main(i);

        // name, picture, description
        DockPanel top = new DockPanel();
        Image big = new Image { Source = hub.Pictures.Item(i.Id), MaxWidth = 84, MaxHeight = 84, Stretch = Stretch.Uniform };
        if (big.Source != null) { double f = Math.Min(2, 84 / Math.Max(big.Source.Width, big.Source.Height)); big.Width = big.Source.Width * f; big.Height = big.Source.Height * f; RenderOptions.SetBitmapScalingMode(big, f == 2 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality); }
        Border frame = new Border { Width = 104, Height = 104, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(2), Child = big, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 18, 0) };
        frame.SetResourceReference(Border.BackgroundProperty, "Raised"); frame.SetResourceReference(Border.BorderBrushProperty, "Line"); top.Children.Add(frame);
        StackPanel words = new StackPanel(); TextBlock name = hub.Words(i.Name, 25, null, true); name.Foreground = Hub.Rarity(i); words.Children.Add(name);
        StackPanel kind = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) }; bool? late = wiki.Hardmode(i); if (late != null) kind.Children.Add(Stage(late.Value));
        TextBlock what = hub.Words(i.Kind + (hub.Carried != null && hub.Carried.Contains(i.Id) ? ", you're carrying it" : ""), 14, "Muted"); what.VerticalAlignment = VerticalAlignment.Center; kind.Children.Add(what); words.Children.Add(kind);
        if (i.Value >= 5) words.Children.Add(Price(i.Value / 5));
        string about = hub.Text == null ? "" : hub.Text.Tooltip(i);
        if (about != "") { TextBlock t = hub.Words(about, 14); t.Margin = new Thickness(0, 7, 0, 0); words.Children.Add(t); }
        top.Children.Add(words); body.Children.Add(top);
        UIElement stats = Facts(i); if (stats != null) body.Children.Add(stats);
        Best(i); Look(i);

        // how to get it
        Head("How to get it");
        if (place != null && !(place.StartsWith("A reward from the Angler") && sources.Any(s => s.Kind == "quest"))) { TextBlock t = hub.Rich(place, 15); t.Margin = new Thickness(0, 0, 0, 8); body.Children.Add(t); }
        List<Biome> doors = hub.Links.Biomes(place).Concat(sources.Where(s => s.Kind == "drop" && s.Npc != null && !s.Npc.Boss).Take(3).SelectMany(s => hub.Links.Biomes(s.Npc.Where))).Distinct().Take(5).ToList();
        if (doors.Count > 0 || i.Is("quest")) { WrapPanel p = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) }; foreach (Biome b in doors) p.Children.Add(hub.Door(b)); if (i.Is("quest")) { Quest q = wiki.Quests.First(x => x.Fish == i); p.Children.Add(hub.Door(hub.Atlas.Find(q.Place), q.Depth == "" ? null : q.Depth)); p.Children.Add(hub.Door(hub.Census.Person("Angler"), "asks for it")); } body.Children.Add(p); }
        List<Func<UIElement>> ways = new List<Func<UIElement>>();
        if (main != null || recipes.Count > 0 && place == null && sources.Count == 0) ways.Add(() => CraftRow(main ?? recipes[0]));
        List<Source> fish = sources.Where(s => s.Kind == "fish").ToList();
        if (fish.Count > 0) ways.Add(() => Row(Hub.Picture(hub.Pictures.Item(2291), 40, 40), "Fishing", string.Join("\n", fish.Select(s => s.Detail)), null, null));
        foreach (Source source in sources.Where(s => s.Kind != "fish")) { Source s = source; ways.Add(() => SourceRow(s)); }
        if (ways.Count == 0 && place == null) body.Children.Add(hub.Words("The game's data doesn't say where this comes from. It may be unobtainable, or only exist in special worlds. The online wiki link above can tell you more.", 14, "Muted"));
        Capped(ways, 7, "Show all " + ways.Count + " ways", u => { StackPanel p = new StackPanel(); foreach (UIElement x in u) p.Children.Add(x); return p; });

        // crafting
        if (main != null)
        {
            Head("Crafting tree"); StackPanel holder = new StackPanel(); body.Children.Add(holder); Craft(i, holder);
        }
        List<Recipe> shown = main == null ? new List<Recipe>() : wiki.Versions(main), others = recipes.Where(r => !shown.Contains(r)).ToList();
        if (others.Count > 0) { Head(main == null ? "Recipes" : "Other recipes"); foreach (Recipe r in others.Take(8)) body.Children.Add(RecipeRow(r, false)); }

        // what it's for
        List<Recipe> made = uses.GroupBy(r => r.Makes.Id).Select(g => g.First()).OrderByDescending(r => r.Makes.Rare).ThenBy(r => r.Makes.Name).ToList();
        if (made.Count > 0)
        {
            Head(made.Count == 1 ? "Used to make 1 item" : "Used to make " + made.Count + " items");
            Capped(made.Select(r => (Func<UIElement>)(() => hub.Chip(r.Makes))).ToList(), 24, "Show all " + made.Count, u => { WrapPanel p = new WrapPanel(); foreach (UIElement x in u) p.Children.Add(x); return p; });
        }
        ArmorSets(i);
        List<Source> inside = wiki.Contents(i);
        if (inside.Count > 0)
        {
            Head("What's inside"); WrapPanel p = new WrapPanel();
            foreach (Source s in inside.OrderByDescending(x => x.Chance).ThenBy(x => x.Item.Name)) p.Children.Add(hub.Chip(s.Item, null, Wiki.Percent(s.Chance) + (s.Detail == "" ? "" : ", " + s.Detail)));
            body.Children.Add(p);
        }
        Item turns = wiki.ShimmersInto(i);
        if (turns != null) { Head("Thrown into Shimmer"); WrapPanel p = new WrapPanel(); p.Children.Add(hub.Chip(turns, null, "is what it turns into")); body.Children.Add(p); }

        Say(i.Is("quest") ? "The Angler will ask you for " + i.Name + " one day." : main != null ? i.Name + "? You make that " + Where(main) + "." + (made.Count > 0 ? " It's also an ingredient in " + made.Count + (made.Count == 1 ? " other thing." : " other things.") : "")
            : made.Count > 0 ? "With " + i.Name + " you can make " + (made.Count == 1 ? made[0].Makes.Name + "." : made.Count + " different things.")
            : sources.Count > 0 && sources[0].Kind == "drop" ? i.Name + "? " + (sources[0].Who == "Any enemy" ? "Any enemy might drop that." : "Try fighting " + sources[0].Who + ".")
            : sources.Count > 0 && sources[0].Kind == "quest" ? i.Name + "? Bring the Angler his fish." : sources.Count > 0 && sources[0].Kind == "shop" ? i.Name + "? Talk to the " + sources[0].Who + "." : inside.Count > 0 ? "Open " + i.Name + " to see what you get. The odds are below." : "You can't craft anything with " + i.Name + ".");
    }

    // The modifier to reforge a weapon for.
    void Best(Item i)
    {
        if (!i.Weapon) return; List<Modifier> all = hub.Wiki.Best(i); if (all.Count == 0) { if (i.Is("cons")) { Head("Best modifier"); body.Children.Add(hub.Words("None. Weapons that get used up can't be reforged.", 14, "Muted")); } return; }
        Head("Best modifier"); StackPanel p = new StackPanel(); WrapPanel line = new WrapPanel(); TextBlock name = hub.Words(all[0].Name, 21, "Gold", true); name.Margin = new Thickness(0, 0, 30, 6); name.VerticalAlignment = VerticalAlignment.Center; line.Children.Add(name);
        foreach (KeyValuePair<string, string> x in all[0].Does()) { StackPanel s = new StackPanel { Margin = new Thickness(0, 0, 24, 6) }; s.Children.Add(hub.Words(x.Key, 16, "Place", true)); s.Children.Add(hub.Words(x.Value, 12, "Muted")); line.Children.Add(s); }
        p.Children.Add(line); TextBlock how = hub.Rich("Have the Goblin Tinkerer reforge it until it comes up." + (all.Count > 1 ? " Short on coins? " + all[1].Name + " is the next best." : ""), 14, "Muted"); how.Margin = new Thickness(0, 4, 0, 0); p.Children.Add(how); body.Children.Add(hub.Card(p));
    }

    // What it looks like out in the world: a weapon being used, or a block in its place.
    readonly object desk = new object(); int looks;
    void Look(Item i)
    {
        int mine = System.Threading.Interlocked.Increment(ref looks); // one picture at a time, and none for a page you've already left
        bool moves = WeaponStage.Has(i); if (!moves && !InWorld.Has(i) || hub.Pictures.Loader == null) return;
        Border box = new Border { CornerRadius = new CornerRadius(4), Height = moves ? WeaponStage.Tall : InWorld.High, ClipToBounds = true }; box.SetResourceReference(Border.BackgroundProperty, "Inset");
        TextBlock head = hub.Heading(moves ? "In action" : "In the world"); body.Children.Add(head); body.Children.Add(box);
        if (moves) { box.Child = action; AutomationProperties.SetName(action, "A player using " + i.Name); action.Show(i, hub.Pictures.Loader, hub.Wiki); return; }
        SpriteLoader loader = hub.Pictures.Loader; Wiki wiki = hub.Wiki;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            System.Windows.Media.Imaging.BitmapSource s = null; lock (desk) { if (mine != looks) return; try { s = Pictures.Of(InWorld.Draw(i, wiki, new Art(loader))); } catch (Exception) { } } // an unreadable picture costs only this section
            box.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (s == null) { body.Children.Remove(head); body.Children.Remove(box); return; }
                Image im = new Image { Source = s, Width = InWorld.Wide, Height = InWorld.High, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor); AutomationProperties.SetName(im, i.Name + " placed in the world");
                Canvas c = new Canvas { ClipToBounds = true }; c.Children.Add(im); Action centre = () => Canvas.SetLeft(im, Math.Round((c.ActualWidth - InWorld.Wide) / 2)); c.SizeChanged += delegate { centre(); }; box.Child = c; im.BeginAnimation(UIElement.OpacityProperty, Hub.Tween(0, 1, .2));
            }));
        });
    }

    // What a shopkeeper pays, in the game's own coins.
    UIElement Price(int copper)
    {
        StackPanel p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0) }; string all = Wiki.Coins(copper); AutomationProperties.SetName(p, "Sells for " + all);
        TextBlock t = hub.Words("Sells for", 14, "Muted"); t.Margin = new Thickness(0, 0, 8, 0); t.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(t); int size = 1000000;
        for (int coin = 74; coin >= 71; coin--, size /= 100) // platinum down to copper
        {
            int n = copper / size; copper %= size; if (n == 0) continue; ImageSource art = hub.Pictures.Item(coin);
            if (art != null) { Image im = Hub.Picture(art, art.Width, art.Height); RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor); im.VerticalAlignment = VerticalAlignment.Center; im.Margin = new Thickness(0, 0, 5, 0); im.ToolTip = hub.Wiki.Items[coin].Name; p.Children.Add(im); }
            TextBlock v = hub.Words(n + (art == null ? " " + hub.Wiki.Items[coin].Name.Replace(" Coin", "").ToLowerInvariant() : ""), 15, null, true); v.VerticalAlignment = VerticalAlignment.Center; v.Margin = new Thickness(0, 0, 12, 0); p.Children.Add(v);
        }
        return p;
    }

    // When you can first have it.
    Border Stage(bool late)
    {
        TextBlock t = hub.Words(late ? "Hardmode" : "Pre-Hardmode", 13, null, true); t.Foreground = (Brush)hub.Window.FindResource(late ? "LateText" : "EarlyText");
        Border b = new Border { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(2), Padding = new Thickness(8, 1, 8, 2), Margin = new Thickness(0, 0, 10, 0), Child = t, Background = (Brush)hub.Window.FindResource(late ? "LateFill" : "EarlyFill"), BorderBrush = (Brush)hub.Window.FindResource(late ? "LateLine" : "EarlyLine"),
            ToolTip = late ? "You can only get this once Hardmode has begun, by defeating the Wall of Flesh." : "You can get this before defeating the Wall of Flesh." };
        return b;
    }

    string Where(Recipe r) { return r.Station < 0 ? "by hand, no station needed" : hub.Wiki.At(r); }

    // Shows the first few and unfolds the rest on request.
    void Capped(List<Func<UIElement>> all, int most, string label, Func<IEnumerable<UIElement>, FrameworkElement> lay)
    {
        if (all.Count == 0) return;
        if (all.Count <= most + 2) { body.Children.Add(lay(all.Select(f => f()))); return; }
        body.Children.Add(lay(all.Take(most).Select(f => f()))); FrameworkElement rest = null; Button more = null; int place = body.Children.Count;
        more = hub.Link(label, delegate { rest = lay(all.Skip(most).Select(f => f())); body.Children.Remove(more); body.Children.Insert(place, rest); Hub.Unfold(rest, true); });
        body.Children.Add(more);
    }

    UIElement Facts(Item i)
    {
        List<KeyValuePair<string, string>> f = new List<KeyValuePair<string, string>>(); Action<string, string> add = (k, v) => f.Add(new KeyValuePair<string, string>(k, v));
        if (i.Get("dmg") > 0) add("Damage", i.Get("dmg").ToString());
        if (i.Get("crit") > 0 && i.Weapon && !i.Is("summon")) add("Critical chance", i.Get("crit") + 4 + "%");
        if (i.Get("use") > 0 && (i.Weapon || i.Tool)) add("Speed", i.Get("use") <= 8 ? "Insanely fast" : i.Get("use") <= 20 ? "Very fast" : i.Get("use") <= 25 ? "Fast" : i.Get("use") <= 30 ? "Average" : i.Get("use") <= 35 ? "Slow" : "Very slow");
        if (i.Get("mana") > 0) add("Mana", i.Get("mana").ToString());
        if (i.Get("def") > 0) add("Defense", i.Get("def").ToString());
        if (i.Get("pick") > 0) add("Pickaxe power", i.Get("pick") + "%");
        if (i.Get("axe") > 0) add("Axe power", i.Get("axe") * 5 + "%");
        if (i.Get("ham") > 0) add("Hammer power", i.Get("ham") + "%");
        if (i.Get("pole") > 0) add("Fishing power", i.Get("pole") + "%");
        if (i.Get("bait") > 0) add("Bait power", i.Get("bait") + "%");
        if (i.Get("heal") > 0 || i.Get("life") > 0) add("Heals", Math.Max(i.Get("heal"), i.Get("life")).ToString());
        if (f.Count == 0) return null;
        WrapPanel p = new WrapPanel();
        foreach (KeyValuePair<string, string> x in f)
        {
            StackPanel s = new StackPanel { Margin = new Thickness(0, 0, 28, 0) }; s.Children.Add(hub.Words(x.Value, 16, null, true)); s.Children.Add(hub.Words(x.Key, 12, "Muted")); p.Children.Add(s);
        }
        Border c = hub.Card(p); c.Margin = new Thickness(0, 14, 0, 0); return c;
    }

    // ---- ways to get it

    Border Row(UIElement picture, string title, string detail, string right, UIElement action)
    {
        DockPanel d = new DockPanel();
        Border pic = new Border { Width = 48, Height = 44, Margin = new Thickness(0, 0, 14, 0), Child = picture }; DockPanel.SetDock(pic, Dock.Left); d.Children.Add(pic);
        if (right != null) { StackPanel r = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) }; DockPanel.SetDock(r, Dock.Right); TextBlock t = hub.Words(right, 17, null, true); t.TextAlignment = TextAlignment.Right; r.Children.Add(t); d.Children.Add(r); }
        if (action != null) { ((FrameworkElement)action).VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(action, Dock.Right); d.Children.Add(action); }
        StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(hub.Rich(title, 15, null, true)); if (detail != "") words.Children.Add(hub.Rich(detail, 13, "Muted")); d.Children.Add(words);
        Border c = hub.Card(d); c.Padding = new Thickness(10, 6, 14, 6); c.Margin = new Thickness(0, 0, 0, 5); return c;
    }

    Button Small(Item i) { Button b = hub.Slot(i, 1, 44); b.Margin = new Thickness(0); return b; }

    static string Named(Need n, List<Item> all) { return n.Any ?? (all.Count > 4 ? "{" + all[0].Name + "} or something like it" : string.Join(" or ", all.Select(i => "{" + i.Name + "}"))); }

    UIElement CraftRow(Recipe r)
    {
        Item st; hub.Wiki.StationItems.TryGetValue(r.Station, out st);
        return Row(st == null ? null : Small(st), "Craft it " + Where(r), string.Join(", ", r.Needs.Select((n, k) => n.Count + " " + Named(n, hub.Wiki.Versions(r).Select(v => v.Needs[k].Item).Distinct().ToList()))) + (hub.Wiki.Extra(r) == "" ? "" : ". " + r.Extra), null, null);
    }

    // A picture that leads to the page of whoever is on it.
    UIElement Way(Image picture, object goes)
    {
        if (goes == null) return picture; Button b = new Button { Style = (Style)hub.Window.FindResource("Caption"), Template = (ControlTemplate)hub.Window.FindResource("BossRow"), Width = 48, Height = 44, Content = picture, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
        System.Windows.Automation.AutomationProperties.SetName(b, "Read about " + goes); Mob m = goes as Mob; Person p = goes as Person; b.Click += delegate { if (m != null) hub.OpenMob(m); else hub.OpenPerson(p); }; return b;
    }

    UIElement SourceRow(Source s)
    {
        switch (s.Kind)
        {
            case "drop":
                Boss boss = s.Npc == null ? null : hub.Guide.Bosses.FirstOrDefault(b => b.Npcs.Contains(s.Npc.Id));
                string where = s.Npc == null ? "" : s.Npc.Where;
                ImageSource face = s.Npc == null ? null : (s.Npc.Boss ? hub.Pictures.Head(s.Npc.Head) : null) ?? hub.Pictures.Npc(s.Npc); // whole bosses are too big to shrink this far
                return Row(face == null ? null : Way(Hub.Picture(face, 46, 42), s.Npc == null ? null : hub.Census.Mob(s.Npc.Name)), s.Who == "Any enemy" ? "Dropped by any enemy" : "Dropped by " + s.Who, where + (where != "" && s.Detail != "" ? ". " : "") + s.Detail, Wiki.Percent(s.Chance), boss == null ? null : hub.Link("Boss guide", () => hub.OpenBoss(boss)));
            case "shop": return Row(Way(Hub.Picture(hub.Pictures.Npc(s.Npc), 46, 42), hub.Census.Person(s.Who)), "Sold by the " + s.Who, char.ToUpper((s.Detail + " ")[0]) + (s.Detail + " ").Substring(1).Trim(), null, null);
            case "quest": return Row(Way(Hub.Picture(hub.Pictures.Npc(s.Npc), 46, 42), hub.Census.Person(s.Who)), "Reward from the " + s.Who, s.Detail, s.Chance >= 1 ? null : "up to " + Wiki.Percent(s.Chance), null);
            case "bag": return Row(Small(s.Item), "Inside " + s.Who, s.Detail, s.Chance < 0 ? null : Wiki.Percent(s.Chance), null);
            default: return Row(Small(s.Item), "Throw " + s.Who + " into Shimmer", "Shimmer is the glowing pool in the Aether, a cave far out on the Jungle's side of the world", null, null);
        }
    }

    // ---- crafting

    Border RecipeRow(Recipe r, bool showResult)
    {
        WrapPanel p = new WrapPanel(); foreach (Need n in r.Needs) p.Children.Add(hub.Chip(n.Item, n.Count.ToString(), null, n.Any));
        StackPanel s = new StackPanel(); TextBlock t = hub.Rich("Made " + hub.Wiki.At(r) + (r.Extra == "" ? "" : ", " + r.Extra) + (r.Count > 1 ? ", makes " + r.Count : ""), 13, "Muted"); t.Margin = new Thickness(0, 0, 0, 6); s.Children.Add(t); s.Children.Add(p);
        Border c = hub.Card(s); c.Padding = new Thickness(12, 8, 6, 4); c.Margin = new Thickness(0, 0, 0, 6); return c;
    }

    void Craft(Item i, StackPanel holder)
    {
        holder.Children.Clear();
        Node whole = hub.Wiki.Tree(i, 1); CraftTree tree = new CraftTree(hub, whole, opened); holder.Children.Add(tree); Dictionary<Item, Need> swaps = new Dictionary<Item, Need>(); Action<Node> look = null; look = n => { if (n.Need.Swaps != null) swaps[n.Need.Item] = n.Need; foreach (Node below in n.Parts) look(below); }; look(whole);
        if (swaps.Count > 0) { TextBlock t = hub.Words("Where the picture keeps changing, any of those items will do. Point at it to hold it still.", 13, "Muted"); t.Margin = new Thickness(0, 8, 0, 0); holder.Children.Add(t); }

        // Only worth listing when it differs from the recipe itself.
        List<Need> raw = hub.Wiki.Raw(i, 1); Recipe main = hub.Wiki.Main(i);
        if (raw.Count == main.Needs.Count && main.Needs.All(n => raw.Any(x => x.Item == n.Item))) return;
        TextBlock h = hub.Words("Everything to gather", 15, null, true); h.Margin = new Thickness(0, 16, 0, 8); holder.Children.Add(h);
        WrapPanel p = new WrapPanel(); foreach (Need n in raw) { Need like; if (swaps.TryGetValue(n.Item, out like)) n.Swaps = like.Swaps.Select(s => new Need { Item = s.Item, Any = s.Any, Count = Math.Max(1, (int)Math.Round((double)n.Count * s.Count / Math.Max(1, like.Count))) }).ToList(); p.Children.Add(hub.Chip(n)); } holder.Children.Add(p);
    }

    void ArmorSets(Item i)
    {
        if (!i.Armor) return; Wiki wiki = hub.Wiki; bool first = true;
        for (int n = 0, shown = 0; n < wiki.Sets.Count && shown < 6; n++)
        {
            if (!wiki.Sets[n].Contains(i.Id)) continue;
            if (first) Head("Set bonus"); first = false; shown++;
            StackPanel s = new StackPanel(); WrapPanel p = new WrapPanel();
            foreach (int id in wiki.Sets[n]) if (wiki.Items.ContainsKey(id)) p.Children.Add(hub.Chip(wiki.Items[id]));
            s.Children.Add(p); string bonus = hub.Text == null ? "" : hub.Text.SetBonus(wiki.SetText[n]); if (bonus != "") { TextBlock t = hub.Words(bonus, 14); t.Margin = new Thickness(2, 2, 0, 4); s.Children.Add(t); }
            Border c = hub.Card(s); c.Margin = new Thickness(0, 0, 0, 6); body.Children.Add(c);
        }
    }
}
