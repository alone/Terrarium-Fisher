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
using System.Windows.Shapes;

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

    readonly Hub hub; readonly HouseScene scene = new HouseScene();
    readonly ListBox list; readonly TextBox search; readonly StackPanel body; readonly ScrollViewer scroll;
    readonly List<WikiRow> rows; readonly List<Item> trail = new List<Item>(); readonly Dictionary<string, RadioButton> kinds = new Dictionary<string, RadioButton>();
    int at = -1, amount = 1; string kind = "All"; bool filling; string carrying = "";
    Item Current { get { return at < 0 ? null : trail[at]; } } // null is the start page

    public WikiTab(Hub hub)
    {
        this.hub = hub; hub.Get<Border>("HouseHost").Child = scene;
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
        hub.Refreshed += delegate { scene.Guide = hub.Pictures.NpcSprite(hub.Wiki.Npcs[22]); list.Items.Refresh(); if (trail.Count > 0) Draw(false); };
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
        amount = 1; Draw(true);
    }

    void Step(int by) { if (at + by < 0 || at + by >= trail.Count) return; at += by; amount = 1; Draw(true); }

    // ---- the page

    void Draw(bool moved)
    {
        hub.Get<Button>("Back").IsEnabled = at > 0; hub.Get<Button>("Forward").IsEnabled = at < trail.Count - 1;
        hub.Get<Button>("Online").Visibility = Current == null ? Visibility.Collapsed : Visibility.Visible;
        filling = true; list.SelectedItem = ((List<WikiRow>)list.ItemsSource).FirstOrDefault(r => r.Item == Current);
        if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem); filling = false;
        body.Children.Clear();
        if (Current == null) Home(); else Page(Current);
        if (!moved) return;
        scroll.ScrollToTop(); Hub.Arrive(body, 0, 10); scene.Hop();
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
        words.Children.Add(hub.Words(i.Kind + (hub.Carried != null && hub.Carried.Contains(i.Id) ? ", you're carrying it" : ""), 14, "Muted"));
        string about = hub.Text == null ? "" : hub.Text.Tooltip(i);
        if (about != "") { TextBlock t = hub.Words(about, 14); t.Margin = new Thickness(0, 7, 0, 0); words.Children.Add(t); }
        top.Children.Add(words); body.Children.Add(top);
        UIElement stats = Facts(i); if (stats != null) body.Children.Add(stats);

        // how to get it
        Head("How to get it");
        if (place != null) { TextBlock t = hub.Rich(place, 15); t.Margin = new Thickness(0, 0, 0, 8); body.Children.Add(t); }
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
        List<Recipe> others = recipes.Where(r => r != main).ToList();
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

        Say(main != null ? i.Name + "? You make that " + Where(main) + "." + (made.Count > 0 ? " It's also an ingredient in " + made.Count + (made.Count == 1 ? " other thing." : " other things.") : "")
            : made.Count > 0 ? "With " + i.Name + " you can make " + (made.Count == 1 ? made[0].Makes.Name + "." : made.Count + " different things.")
            : sources.Count > 0 && sources[0].Kind == "drop" ? i.Name + "? " + (sources[0].Who == "Any enemy" ? "Any enemy might drop that." : "Try fighting " + sources[0].Who + ".")
            : sources.Count > 0 && sources[0].Kind == "shop" ? i.Name + "? Talk to the " + sources[0].Who + "." : inside.Count > 0 ? "Open " + i.Name + " to see what you get. The odds are below." : "You can't craft anything with " + i.Name + ".");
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
        if (i.Value >= 5) add("Sells for", Wiki.Coins(i.Value / 5));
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
        StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(hub.Words(title, 15, null, true)); if (detail != "") words.Children.Add(hub.Words(detail, 13, "Muted")); d.Children.Add(words);
        Border c = hub.Card(d); c.Padding = new Thickness(10, 6, 14, 6); c.Margin = new Thickness(0, 0, 0, 5); return c;
    }

    Button Small(Item i) { Button b = hub.Slot(i, 1, 44); b.Margin = new Thickness(0); return b; }

    UIElement CraftRow(Recipe r)
    {
        Item st; hub.Wiki.StationItems.TryGetValue(r.Station, out st);
        return Row(st == null ? null : Small(st), "Craft it " + Where(r), string.Join(", ", r.Needs.Select(n => n.Count + " " + n.Label)) + (r.Extra == "" ? "" : ". " + r.Extra), null, null);
    }

    UIElement SourceRow(Source s)
    {
        switch (s.Kind)
        {
            case "drop":
                Boss boss = s.Npc == null ? null : hub.Guide.Bosses.FirstOrDefault(b => b.Npcs.Contains(s.Npc.Id));
                string where = s.Npc == null ? "" : s.Npc.Where;
                return Row(s.Npc == null ? null : Hub.Picture(hub.Pictures.Npc(s.Npc), 46, 42), s.Who == "Any enemy" ? "Dropped by any enemy" : "Dropped by " + s.Who, where + (where != "" && s.Detail != "" ? ". " : "") + s.Detail, Wiki.Percent(s.Chance), boss == null ? null : hub.Link("Boss guide", () => hub.OpenBoss(boss)));
            case "shop": return Row(Hub.Picture(hub.Pictures.Npc(s.Npc), 46, 42), "Sold by the " + s.Who, char.ToUpper((s.Detail + " ")[0]) + (s.Detail + " ").Substring(1).Trim(), null, null);
            case "bag": return Row(Small(s.Item), "Inside " + s.Who, s.Detail, Wiki.Percent(s.Chance), null);
            default: return Row(Small(s.Item), "Throw " + s.Who + " into Shimmer", "Shimmer is the glowing pool in the Aether, a cave far out on the Jungle's side of the world", null, null);
        }
    }

    // ---- crafting

    Border RecipeRow(Recipe r, bool showResult)
    {
        WrapPanel p = new WrapPanel(); foreach (Need n in r.Needs) p.Children.Add(hub.Chip(n.Item, n.Count.ToString(), null, n.Any));
        StackPanel s = new StackPanel(); TextBlock t = hub.Words("Made " + hub.Wiki.At(r) + (r.Extra == "" ? "" : ", " + r.Extra) + (r.Count > 1 ? ", makes " + r.Count : ""), 13, "Muted"); t.Margin = new Thickness(0, 0, 0, 6); s.Children.Add(t); s.Children.Add(p);
        Border c = hub.Card(s); c.Padding = new Thickness(12, 8, 6, 4); c.Margin = new Thickness(0, 0, 0, 6); return c;
    }

    void Craft(Item i, StackPanel holder)
    {
        holder.Children.Clear();
        StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        Action<int> set = n => { amount = Math.Max(1, Math.Min(999, n)); Craft(i, holder); };
        buttons.Children.Add(hub.Words("How many?", 14, "Muted")); ((FrameworkElement)buttons.Children[0]).VerticalAlignment = VerticalAlignment.Center;
        Button less = hub.Quiet("−", () => set(amount - 1)), more = hub.Quiet("+", () => set(amount + 1)), ten = hub.Quiet("+10", () => set(amount == 1 ? 10 : amount + 10));
        less.IsEnabled = amount > 1; less.Margin = new Thickness(12, 0, 0, 0); ten.Margin = new Thickness(6, 0, 0, 0); AutomationProperties.SetName(less, "One fewer"); AutomationProperties.SetName(more, "One more"); AutomationProperties.SetName(ten, "Ten more");
        TextBlock count = hub.Words(amount.ToString(), 17, null, true); count.MinWidth = 44; count.TextAlignment = TextAlignment.Center; count.VerticalAlignment = VerticalAlignment.Center;
        buttons.Children.Add(less); buttons.Children.Add(count); buttons.Children.Add(more); buttons.Children.Add(ten); holder.Children.Add(buttons);

        StackPanel tree = new StackPanel(); tree.Children.Add(Branch(hub.Wiki.Tree(i, amount), 0)); Border card = hub.Card(tree); card.Padding = new Thickness(8, 8, 8, 6); holder.Children.Add(card);

        // Only worth listing when it differs from the recipe itself.
        List<Need> raw = hub.Wiki.Raw(i, amount); Recipe main = hub.Wiki.Main(i);
        if (raw.Count == main.Needs.Count && main.Needs.All(n => raw.Any(x => x.Item == n.Item))) return;
        TextBlock h = hub.Words("Everything to gather", 15, null, true); h.Margin = new Thickness(0, 16, 0, 8); holder.Children.Add(h);
        WrapPanel p = new WrapPanel(); foreach (Need n in raw) p.Children.Add(hub.Chip(n.Item, n.Count.ToString(), null, n.Any)); holder.Children.Add(p);
    }

    // One ingredient and, folded under it, what that's made of.
    FrameworkElement Branch(Node n, int depth)
    {
        StackPanel all = new StackPanel(), row = new StackPanel { Orientation = Orientation.Horizontal }; all.Children.Add(row);
        if (n.Recipe == null) { row.Margin = new Thickness(26, 0, 0, 0); row.Children.Add(Tidy(hub.Chip(n.Need.Item, n.Need.Count.ToString(), null, n.Need.Any))); return all; }

        StackPanel parts = new StackPanel(); bool open = depth < 2;
        Border line = new Border { BorderThickness = new Thickness(2, 0, 0, 0), Margin = new Thickness(10, 0, 0, 4), Padding = new Thickness(12, 2, 0, 0), Child = parts, Visibility = Visibility.Collapsed }; line.SetResourceReference(Border.BorderBrushProperty, "Raised");
        Path arrow = new Path { Data = Geometry.Parse("M1,0 L7,6 L1,12"), StrokeThickness = 2.5, Width = 9, Height = 12, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(open ? 90 : 0) }; arrow.SetResourceReference(Shape.StrokeProperty, "Gold");
        Button fold = new Button { Style = (Style)hub.Window.FindResource("Caption"), Width = 22, Height = 30, Margin = new Thickness(0, 0, 4, 4) };
        fold.Template = Bare(); fold.Content = arrow; AutomationProperties.SetName(fold, "Show or hide what " + n.Need.Item.Name + " is made of");
        Action fill = delegate { if (parts.Children.Count == 0) foreach (Node x in n.Parts) parts.Children.Add(Branch(x, depth + 1)); };
        if (open) { fill(); line.Visibility = Visibility.Visible; }
        fold.Click += delegate
        {
            open = !open; fill(); Hub.Unfold(line, open);
            arrow.RenderTransform.BeginAnimation(RotateTransform.AngleProperty, Hub.Tween(open ? 0 : 90, open ? 90 : 0, .18));
        };
        row.Children.Add(fold); row.Children.Add(Tidy(hub.Chip(n.Need.Item, n.Need.Count.ToString(), null, n.Need.Any)));
        TextBlock at = hub.Words((n.Recipe.Station < 0 ? "by hand" : hub.Wiki.Station(n.Recipe.Station)) + (n.Recipe.Extra == "" ? "" : ", " + n.Recipe.Extra), 13, "Muted"); at.VerticalAlignment = VerticalAlignment.Center; at.Margin = new Thickness(4, 0, 0, 5); row.Children.Add(at);
        all.Children.Add(line); return all;
    }

    static Button Tidy(Button b) { b.Margin = new Thickness(0, 0, 6, 5); return b; }

    static ControlTemplate Bare()
    {
        FrameworkElementFactory f = new FrameworkElementFactory(typeof(Border)), c = new FrameworkElementFactory(typeof(ContentPresenter)); f.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        c.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center); c.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); f.AppendChild(c);
        return new ControlTemplate(typeof(Button)) { VisualTree = f };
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
