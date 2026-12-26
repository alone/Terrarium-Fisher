// The Mobs tab: every creature in the game with its kinds, where it lives, how strong it is and what it drops.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

public class MobsTab
{
    static readonly string[] KindNames = { "All", "Enemies", "Hardmode", "Rare", "Critters", "Bosses" };
    readonly Hub hub; readonly BossStage scene = new BossStage(); readonly Leaf leaf; readonly ListBox list; readonly TextBox search; readonly List<MobRow> rows; readonly Dictionary<string, RadioButton> kinds = new Dictionary<string, RadioButton>();
    Mob current; Npc shown; string kind = "All"; bool filling;

    public MobsTab(Hub hub)
    {
        this.hub = hub; hub.Get<Border>("MobHost").Child = scene; scene.Arrived += (earth, color) => hub.Dress("MobsPage", "MobGround", earth, color);
        leaf = new Leaf(hub, hub.Get<StackPanel>("MobBody")); list = hub.Get<ListBox>("MobList"); search = hub.Get<TextBox>("MobSearch"); rows = hub.Census.Mobs.Select(m => new MobRow { Mob = m, Hub = hub }).ToList();
        foreach (string k in KindNames)
        {
            string name = k; RadioButton b = new RadioButton { Style = (Style)hub.Window.FindResource("Segment"), GroupName = "mobkind", Content = k, IsChecked = k == "All", FontSize = 13 };
            b.Checked += delegate { kind = name; Filter(); }; kinds[k] = b; hub.Get<WrapPanel>("MobKinds").Children.Add(b);
        }
        search.TextChanged += delegate { Filter(); };
        search.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape) search.Clear();
            else if (e.Key == Key.Enter && list.Items.Count > 0) Open(((MobRow)list.Items[0]).Mob);
            else if (e.Key == Key.Down && list.Items.Count > 0) { list.SelectedIndex = Math.Max(0, list.SelectedIndex); list.ScrollIntoView(list.SelectedItem); list.UpdateLayout(); ListBoxItem c = list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) as ListBoxItem; if (c != null) c.Focus(); e.Handled = true; }
        };
        hub.Get<FrameworkElement>("MobsPage").PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { search.Focus(); search.SelectAll(); e.Handled = true; } };
        list.SelectionChanged += delegate { MobRow r = list.SelectedItem as MobRow; if (!filling && r != null) Open(r.Mob); };
        hub.Refreshed += delegate { list.Items.Refresh(); if (current != null) Draw(current, shown, false); }; Filter();
    }

    public void Shown()
    {
        string s; if (current != null) return;
        hub.Stats.Other.TryGetValue("mob", out s); Draw(hub.Census.Mob(s) ?? hub.Census.Mob("Zombie"), null, true);
    }

    public void Open(Mob m) { if (m == current) return; Draw(m, null, true); hub.Stats.Other["mob"] = m.Name; hub.Save(); }

    static bool Has(string s, string q) { return s != null && s.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0; }
    bool Fits(Mob m) { return kind == "All" || (kind == "Hardmode" ? m.Hardmode : kind == "Rare" ? m.Rare : kind == "Critters" ? m.Critter : kind == "Bosses" ? m.Boss != null : !m.Critter && !m.Shot && m.Boss == null); }

    // Names first, then the places and events they belong to, then what they drop.
    void Filter()
    {
        string q = search.Text.Trim(); hub.Get<TextBlock>("MobSearchHint").Visibility = search.Text == "" ? Visibility.Visible : Visibility.Hidden; IEnumerable<MobRow> found = rows.Where(r => Fits(r.Mob));
        if (q != "")
            found = found.Select(r => new { r, rank = r.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase) ? 0 : Has(r.Name, " " + q) ? 1 : Has(r.Name, q) ? 2 : r.Mob.Affairs.Any(a => Has(a.Name, q)) || r.Mob.Biomes.Any(b => Has(b.Name, q)) || Has(r.Mob.Main.Where, q) ? 3 : q.Length > 2 && Drops(r.Mob).Any(s => Has(s.Item.Name, q)) ? 4 : 9 }).Where(x => x.rank < 9).OrderBy(x => x.rank).Select(x => x.r);
        List<MobRow> all = found.ToList(); filling = true; list.ItemsSource = all; list.SelectedItem = all.FirstOrDefault(r => r.Mob == current); if (list.SelectedItem != null && q == "") list.ScrollIntoView(list.SelectedItem); else if (all.Count > 0) list.ScrollIntoView(all[0]); filling = false;
        TextBlock empty = hub.Get<TextBlock>("MobEmpty"); empty.Visibility = all.Count == 0 ? Visibility.Visible : Visibility.Collapsed; empty.Text = kind == "All" ? "Nothing is called \"" + q + "\", lives there or drops it." : "Nothing here matches. Try the All filter.";
    }

    static bool Small(Item i) { return i.Id >= 71 && i.Id <= 74; }
    IEnumerable<Source> Drops(Mob m) { return m.Kinds.Concat(m.Parts).SelectMany(n => hub.Wiki.Drops(n.Id)).Where(s => !Small(s.Item) && s.Item != m.Main.Banner); }

    static string Number(string n) { int v; return int.TryParse(n, out v) ? v.ToString("#,0", CultureInfo.InvariantCulture) : n; }
    public static string Lower(string s) { return s == "" ? s : char.ToLower(s[0]) + s.Substring(1); }

    // "Small Bald" for SmallBaldZombie. The plain one has no label of its own.
    public static string Label(Mob m, Npc n)
    {
        string own = n.Key.Replace(m.Name.Replace(" ", "").Replace("'", ""), ""); if (m.Name == "Slimer" && own == "2") return "Without wings"; if (m.Name == "Scarecrow") return "Costume " + own; if (m.Name == "The Hungry" && own != "") return "Torn loose";
        string s = new Npc { Key = own }.Kind.Replace("Eskimo", "Parka").Replace("Dialated", "Dilated").Replace("Astonaut", "Astronaut").Replace("Xmas", "Christmas").Replace("Spikey", "Spiky").Trim(); if (s.EndsWith("2")) s = (n.Scale < 100 ? "Small " : "Big ") + s.TrimEnd('2'); // the same look in another size
        s = s.Trim(); return s == "" ? "Ordinary" : char.ToUpper(s[0]) + s.Substring(1).ToLowerInvariant();
    }

    void Draw(Mob m, Npc n, bool moved)
    {
        bool same = m == current; current = m; shown = n ?? m.Main; hub.Here = m; n = shown; if (moved && !same && !Fits(m)) kinds["All"].IsChecked = true;
        filling = true; list.SelectedItem = ((List<MobRow>)list.ItemsSource).FirstOrDefault(r => r.Mob == m); if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem); filling = false;
        hub.Get<TextBlock>("MobName").Text = m.Name; hub.Get<Border>("MobStage").Visibility = m.Hardmode ? Visibility.Visible : Visibility.Collapsed; hub.Get<TextBlock>("MobWhat").Text = m.What;
        string said = hub.Text == null ? "" : hub.Text.Flavor(n); TextBlock about = hub.Get<TextBlock>("MobAbout"); about.Text = said; about.Visibility = said == "" ? Visibility.Collapsed : Visibility.Visible;
        if (moved || !scene.Ready) scene.Show(Scene(m), new[] { n }, hub.Pictures, true);
        leaf.Body.Children.Clear();

        if (m.Boss != null)
        {
            leaf.Head("How to beat it"); leaf.Add(Leaf.Wrap(new[] { (UIElement)hub.Door(m.Boss, "How to summon it and what to bring") }));
        }
        if (m.Note != null) leaf.Note("How to meet it", m.Note);
        Place(m);

        leaf.Head("How strong it is"); leaf.Add(Strength(n, m.Proof));
        leaf.Add(Spaced(leaf.Facts("Pushed back by hits", n.Push <= 0 ? "Never" : n.Push < 35 ? "Barely" : n.Push < 80 ? "A little" : n.Push <= 100 ? "Normally" : "A lot", "Coins it carries", n.Value > 0 ? "about " + Wiki.Coins(Rounded(n.Value)) : "None",
            "How it moves", m.Main.Is.Contains("ghost") ? "Through walls" : n.Is.Contains("fly") ? "It flies or swims" : n.Ai == 1 ? "It hops" : null, "Lava", n.Is.Contains("fire") ? "Doesn't hurt it" : null)));

        if (m.Kinds.Count > 1)
        {
            leaf.Head(m.Kinds.Count + " kinds"); if (m.Kinds.Select(k => string.Join(",", k.Life) + k.Damage[0]).Distinct().Count() > 1) leaf.Text("They aren't all equally strong. Click one to see its own numbers above.", 14, "Muted");
            leaf.Capped(m.Kinds.Select(k => (Func<UIElement>)(() => Kind(m, k))).ToList(), 14, "kinds");
        }

        Loot(m);
        Effects("What it can do to you", "Being hit by it, or by what it shoots, can cause these.", n.Causes); Effects("What doesn't work on it", "These effects do nothing to it.", n.Immune);
        List<UIElement> other = new List<UIElement>(); if (n.Catch != null) other.Add(hub.Chip(n.Catch, null, "when you catch it with a net")); if (m.Main.Banner != null) other.Add(hub.Chip(m.Main.Banner, null, "for every " + m.Main.Kills + " you defeat"));
        if (n.Gives != null) other.Add(hub.Chip(n.Gives, null, "when it touches Shimmer")); Mob turned; if (n.Becomes > 0 && hub.Wiki.Npcs.ContainsKey(n.Becomes)) { turned = hub.Census.Mob(hub.Wiki.Npcs[n.Becomes]); if (turned != null && turned != m) other.Add(hub.Door(turned, "is what Shimmer turns it into")); }
        if (other.Count > 0) { leaf.Head("More to get from it"); leaf.Add(Leaf.Wrap(other)); if (m.Main.Banner != null) { TextBlock t = hub.Words("Hang the banner up and everyone near it hits this enemy harder and takes less damage from it.", 13, "Muted"); t.Margin = new Thickness(0, 3, 0, 0); leaf.Add(t); } }
        if (!m.Main.Is.Contains("listed") && m.Boss == null) { TextBlock t = hub.Words(m.Shot ? "It's something an enemy shoots, not a creature of its own, so the Bestiary doesn't count it." : "The game's Bestiary doesn't count this one.", 13, "Muted"); t.Margin = new Thickness(0, 20, 0, 0); leaf.Add(t); }
        leaf.Turn(((List<MobRow>)list.ItemsSource).Select(r => r.Mob).ToList(), m, Open);
        if (!moved || same) return;
        hub.Get<ScrollViewer>("MobScroll").ScrollToTop(); Hub.Arrive(leaf.Body, 0, 10); Hub.Arrive(hub.Get<StackPanel>("MobWords"), -12, 0);
    }

    static int Rounded(int copper) { int unit = 1; while (copper / unit >= 100) unit *= 10; return copper / unit * unit; }
    static Border Spaced(Border b) { b.Margin = new Thickness(0, 6, 0, 0); return b; }

    public string Scene(Mob m)
    {
        if (m.Boss != null) return m.Boss.Scene; string s = m.Biomes.Count > 0 && !(m.Special && m.Affairs.Count > 0) ? m.Biomes[0].Scene : m.Affairs.Count > 0 ? m.Affairs[0].Scene : hub.Links.Biomes(m.Note).Select(b => b.Scene).FirstOrDefault() ?? "forest"; return s == "forest" && m.Time == "at night" ? "night" : s;
    }

    void Place(Mob m)
    {
        if (m.Biomes.Count + m.Affairs.Count == 0) { if (m.Note == null && m.Boss == null && !m.Shot) { leaf.Head("Where to find it"); leaf.Text("The game's data doesn't name a place for it.", 14, "Muted"); } return; }
        leaf.Head("Where to find it"); if (m.Time != "") leaf.Text("It only comes out " + m.Time + "."); leaf.Add(Leaf.Wrap((m.Special ? m.Affairs.Cast<object>().Concat(m.Biomes) : m.Biomes.Cast<object>().Concat(m.Affairs)).Select(o => (UIElement)hub.Door(o))));
    }

    UIElement Strength(Npc n, bool proof)
    {
        Grid g = new Grid(); string[] heads = { "", "Normal", "Expert", "Master" }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) }); for (int i = 0; i < 3; i++) g.ColumnDefinitions.Add(new ColumnDefinition()); for (int i = 0; i < 4; i++) g.RowDefinitions.Add(new RowDefinition());
        Action<int, int, string, string, bool> put = (r, c, text, key, bold) => { TextBlock t = hub.Words(text, 15, key, bold); t.Margin = new Thickness(0, 4, 8, 4); Grid.SetRow(t, r); Grid.SetColumn(t, c); g.Children.Add(t); };
        for (int c = 1; c < 4; c++) { put(0, c, heads[c], "Muted", false); if (!proof) put(1, c, Number(n.Life[c - 1]), null, true); put(2, c, n.Damage[c - 1] == "0" ? "None" : Number(n.Damage[c - 1]), null, true); if (!proof) put(3, c, n.Defence.ToString(), null, true); }
        if (!proof) put(1, 0, "Health", "Muted", false); put(2, 0, "Damage when it touches you", "Muted", false); if (!proof) put(3, 0, "Defense", "Muted", false); return hub.Card(g);
    }

    UIElement Kind(Mob m, Npc n)
    {
        StackPanel p = new StackPanel { Width = 104, Margin = new Thickness(5, 7, 5, 6) }; Image im = Hub.Picture(hub.Pictures.Npc(n), 92, 60); p.Children.Add(im); TextBlock t = hub.Words(Label(m, n), 13, null, n == shown); t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(0, 5, 0, 0); p.Children.Add(t);
        TextBlock life = hub.Words(Number(n.Life[0]) + " health", 12, "Muted"); life.TextAlignment = TextAlignment.Center; p.Children.Add(life);
        Button b = new Button { Style = (Style)hub.Window.FindResource("Slot"), Content = p, Margin = new Thickness(0, 0, 6, 6) }; if (n == shown) b.SetResourceReference(Control.BorderBrushProperty, "Gold"); AutomationProperties.SetName(b, Label(m, n) + " " + m.Name + (n == shown ? ", shown" : "")); b.Click += delegate { Draw(m, n, true); }; return b;
    }

    // Each item once, with the best chance and what that depends on.
    void Loot(Mob m)
    {
        List<IGrouping<int, Source>> all = Drops(m).GroupBy(s => s.Item.Id).OrderByDescending(g => g.Max(s => s.Chance)).ThenBy(g => g.First().Item.Name).ToList(); leaf.Head("What it drops");
        if (all.Count == 0) { leaf.Text(m.Shot || m.Critter || m.Proof ? "Nothing." : m.Main.Value > 0 ? "Only coins, and what any enemy can drop." : "Nothing of its own.", 14, "Muted"); return; }
        List<Npc> can = m.Kinds.Concat(m.Parts).Where(n => hub.Wiki.Drops(n.Id).Any()).ToList();
        leaf.Capped(all.Select(g => (Func<UIElement>)(() =>
        {
            Source best = g.OrderByDescending(s => s.Chance).First(); List<Npc> from = m.Kinds.Where(n => hub.Wiki.Drops(n.Id).Any(s => s.Item == best.Item)).ToList(); string more = BossesTab.Without(best.Detail), only = m.Boss == null && from.Count == 1 && can.Count > 1 && m.Kinds.Count > 1 ? "only from " + Lower(Label(m, from[0])) : "";
            return hub.Chip(best.Item, null, string.Join(", ", new[] { Wiki.Percent(best.Chance), Lower(more), only }.Where(x => x != "")));
        })).ToList(), 16, "drops");
    }

    void Effects(string head, string what, int[] ids)
    {
        List<int> all = ids.Where(hub.Wiki.Buffs.ContainsKey).Distinct().ToList(); if (all.Count == 0) return; leaf.Head(head); leaf.Text(what, 14, "Muted");
        leaf.Capped(all.Select(b => (Func<UIElement>)(() =>
        {
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 18, 8) }; ImageSource art = hub.Pictures.Buff(b); if (art != null) { Image im = Hub.Picture(art, 26, 26); im.Margin = new Thickness(0, 0, 8, 0); p.Children.Add(im); } TextBlock t = hub.Words(hub.Wiki.Buffs[b], 14); t.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(t); return p;
        })).ToList(), 12);
    }
}
