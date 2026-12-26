// The Bosses tab: every boss in order, how to call it, and what to bring for each class.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

public class BossesTab
{
    readonly Hub hub; readonly BossScene scene = new BossScene(); readonly StackPanel body, timeline;
    readonly List<Button> rows = new List<Button>(); StackPanel gear; Boss current; int role;

    public BossesTab(Hub hub)
    {
        this.hub = hub; hub.Get<Border>("BossHost").Child = scene;
        body = hub.Get<StackPanel>("BossBody"); timeline = hub.Get<StackPanel>("Timeline");
        string s; if (hub.Stats.Other.TryGetValue("class", out s)) role = Math.Max(0, Array.IndexOf(Guide.Classes, s));
        Timeline(); hub.Refreshed += delegate { Timeline(); if (current != null) Draw(current, false); };
    }

    public void Shown()
    {
        string s; if (current != null) return;
        hub.Stats.Other.TryGetValue("boss", out s); Draw(hub.Guide.Bosses.FirstOrDefault(b => b.Name == s) ?? hub.Guide.Bosses[0], true);
    }

    public void Open(Boss b) { if (b != current) { Draw(b, true); hub.Stats.Other["boss"] = b.Name; hub.Save(); } }

    ImageSource Face(Boss b)
    {
        ImageSource i = null;
        foreach (int n in b.Npcs) if (i == null && hub.Wiki.Npcs.ContainsKey(n)) i = hub.Pictures.Head(hub.Wiki.Npcs[n].Head);
        return i ?? (b.Icon != null ? hub.Pictures.Item(b.Icon.Id) : b.Summon != null ? hub.Pictures.Item(b.Summon.Id) : null);
    }

    void Timeline()
    {
        timeline.Children.Clear(); rows.Clear(); string stage = null;
        foreach (Boss boss in hub.Guide.Bosses)
        {
            Boss b = boss;
            if (b.Stage != stage) { stage = b.Stage; TextBlock h = hub.Words(stage, 13, "Gold", true); h.Margin = new Thickness(12, timeline.Children.Count == 0 ? 10 : 18, 8, 6); timeline.Children.Add(h); }
            Grid g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            // the thread that ties the bosses together in order
            Border thread = new Border { Width = 2, HorizontalAlignment = HorizontalAlignment.Center }; thread.SetResourceReference(Border.BackgroundProperty, "Raised"); g.Children.Add(thread);
            Border knot = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Margin = new Thickness(0, 4, 0, 4), Child = Hub.Picture(Face(b), 26, 26) };
            knot.SetResourceReference(Border.BackgroundProperty, "Bed"); knot.SetResourceReference(Border.BorderBrushProperty, "Raised"); g.Children.Add(knot);
            StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) }; words.Children.Add(hub.Words(b.Name, 14)); if (b.Optional) words.Children.Add(hub.Words("Optional", 12, "Muted"));
            Grid.SetColumn(words, 1); g.Children.Add(words);
            Button row = new Button { Style = (Style)hub.Window.FindResource("Caption"), Width = double.NaN, Height = double.NaN, Tag = b, Content = g, Cursor = System.Windows.Input.Cursors.Hand, Foreground = (Brush)hub.Window.FindResource("Text") };
            row.Template = (ControlTemplate)hub.Window.FindResource("BossRow"); AutomationProperties.SetName(row, b.Name + (b.Optional ? ", optional" : "")); row.Click += delegate { Open(b); };
            rows.Add(row); timeline.Children.Add(row);
        }
        Mark();
    }

    void Mark()
    {
        foreach (Button r in rows)
        {
            bool on = r.Tag == current; Grid g = (Grid)r.Content; ((Border)g.Children[1]).SetResourceReference(Border.BorderBrushProperty, on ? "Gold" : "Raised");
            r.IsDefault = false; r.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; ((TextBlock)((StackPanel)g.Children[2]).Children[0]).FontWeight = r.FontWeight;
            r.Background = on ? (Brush)hub.Window.FindResource("Raised") : Brushes.Transparent;
            if (on) r.BringIntoView();
        }
    }

    void Draw(Boss b, bool moved)
    {
        current = b; Mark(); Wiki wiki = hub.Wiki; List<Npc> parts = b.Npcs.Where(n => wiki.Npcs.ContainsKey(n)).Select(n => wiki.Npcs[n]).ToList();
        hub.Get<TextBlock>("BossName").Text = b.Name; hub.Get<TextBlock>("BossStage").Text = b.Stage + (b.Optional ? ", optional" : "") + (b.Note == null ? "" : ". " + b.Note); hub.Get<TextBlock>("BossWhere").Text = b.Where;
        if (moved || scene.Portrait == null) scene.Show(b.Scene, Portrait(b, parts));
        body.Children.Clear();

        if (b.How.Count > 0)
        {
            Head("How to summon it"); for (int i = 0; i < b.How.Count; i++) body.Children.Add(Bullet(b.How[i]));
            if (b.Summon != null) SummonItem(b.Summon);
        }

        // what to bring, for one class at a time
        Head("What to bring"); Border box = new Border { CornerRadius = new CornerRadius(3), Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left }; box.SetResourceReference(Border.BackgroundProperty, "Inset");
        StackPanel pick = new StackPanel { Orientation = Orientation.Horizontal }; box.Child = pick; int[] icons = { 368, 98, 165, 1157 }; // Excalibur, Minishark, Water Bolt, Pygmy Staff
        for (int i = 0; i < 4; i++)
        {
            int n = i; StackPanel p = new StackPanel { Orientation = Orientation.Horizontal }; ImageSource art = hub.Pictures.Item(icons[i]);
            if (art != null) { Image im = Hub.Picture(art, 22, 20); im.Margin = new Thickness(0, 0, 8, 0); p.Children.Add(im); }
            p.Children.Add(new TextBlock { Text = Guide.Classes[i], VerticalAlignment = VerticalAlignment.Center });
            RadioButton r = new RadioButton { Style = (Style)hub.Window.FindResource("Segment"), GroupName = "class", Content = p, IsChecked = i == role }; AutomationProperties.SetName(r, Guide.Classes[i]);
            r.Checked += delegate { role = n; hub.Stats.Other["class"] = Guide.Classes[n]; hub.Save(); Gear(b); gear.BeginAnimation(UIElement.OpacityProperty, Hub.Tween(0, 1, .2)); };
            pick.Children.Add(r);
        }
        body.Children.Add(box); gear = new StackPanel(); body.Children.Add(gear); Gear(b);

        if (b.Tips.Count > 0) { Head(parts.Count > 0 ? "How to win" : "Good to know"); foreach (string t in b.Tips) body.Children.Add(Bullet(t)); }
        if (parts.Count > 0) Health(parts);
        if (parts.Count > 0) Drops(b, parts);
        if (b.After != null) { Head("After the fight"); TextBlock t = hub.Rich(b.After, 15); body.Children.Add(t); }

        int at = hub.Guide.Bosses.IndexOf(b); DockPanel nav = new DockPanel { Margin = new Thickness(0, 26, 0, 0), LastChildFill = false };
        if (at > 0) nav.Children.Add(hub.Quiet("Before: " + hub.Guide.Bosses[at - 1].Name, () => Open(hub.Guide.Bosses[at - 1])));
        if (at < hub.Guide.Bosses.Count - 1) { Button next = hub.Quiet("Next: " + hub.Guide.Bosses[at + 1].Name, () => Open(hub.Guide.Bosses[at + 1])); DockPanel.SetDock(next, Dock.Right); nav.Children.Add(next); }
        body.Children.Add(nav);
        if (!moved) return;
        hub.Get<ScrollViewer>("BossScroll").ScrollToTop(); Hub.Arrive(body, 0, 10); Hub.Arrive(hub.Get<StackPanel>("BossWords"), -12, 0);
    }

    Sprite Portrait(Boss b, List<Npc> parts)
    {
        foreach (Npc n in parts) { Sprite s = hub.Pictures.NpcSprite(n); if (s != null) return s; }
        return b.Icon == null ? null : hub.Pictures.ItemSprite(b.Icon.Id);
    }

    void Head(string text) { TextBlock h = hub.Heading(text); if (body.Children.Count == 0) h.Margin = new Thickness(0, 2, 0, 10); body.Children.Add(h); }

    UIElement Bullet(string text)
    {
        DockPanel d = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
        Border dot = new Border { Width = 6, Height = 6, Margin = new Thickness(2, 8, 12, 0), VerticalAlignment = VerticalAlignment.Top }; dot.SetResourceReference(Border.BackgroundProperty, "Gold");
        d.Children.Add(dot); d.Children.Add(hub.Rich(text, 15)); return d;
    }

    void SummonItem(Item i)
    {
        List<Recipe> all = hub.Wiki.Recipes(i); StackPanel p = new StackPanel(); WrapPanel line = new WrapPanel(); line.Children.Add(hub.Chip(i));
        if (all.Count > 0)
        {
            Recipe r = all[0]; TextBlock from = hub.Words("needs", 14, "Muted"); from.Margin = new Thickness(4, 9, 10, 0); line.Children.Add(from);
            foreach (Need n in r.Needs)
            {
                line.Children.Add(hub.Chip(n.Item, n.Count.ToString(), null, n.Any));
                // Corruption and Crimson worlds, for example, each have their own version of an ingredient.
                foreach (Recipe other in all.Skip(1).Where(x => !x.Needs.Any(y => y.Item == n.Item)))
                    foreach (Need swap in other.Needs.Where(y => !r.Needs.Any(z => z.Item == y.Item)).Skip(r.Needs.Where(z => !other.Needs.Any(y => y.Item == z.Item)).ToList().IndexOf(n)).Take(1))
                    { TextBlock or = hub.Words("or", 14, "Muted"); or.Margin = new Thickness(2, 9, 8, 0); line.Children.Add(or); line.Children.Add(hub.Chip(swap.Item, swap.Count.ToString(), null, swap.Any)); }
            }
            p.Children.Add(line); TextBlock at = hub.Words("Made " + hub.Wiki.At(r) + ".", 13, "Muted"); at.Margin = new Thickness(2, 2, 0, 0); p.Children.Add(at);
        }
        else { p.Children.Add(line); string place = hub.Wiki.Place(i); if (place != null) p.Children.Add(hub.Rich(place, 13, "Muted")); }
        Border c = hub.Card(p); c.Margin = new Thickness(0, 4, 0, 0); body.Children.Add(c);
    }

    void Gear(Boss b)
    {
        gear.Children.Clear(); Guide g = hub.Guide; string k = Guide.Classes[role].ToLowerInvariant();
        string combo = g.Text(b, k + ".combo");
        if (combo != "")
        {
            StackPanel p = new StackPanel(); p.Children.Add(hub.Words("Best combination", 13, "Gold", true)); TextBlock t = hub.Rich(combo, 15); t.Margin = new Thickness(0, 4, 0, 0); p.Children.Add(t);
            Border c = hub.Card(p); c.BorderThickness = new Thickness(4, 0, 0, 0); c.CornerRadius = new CornerRadius(0, 4, 4, 0); c.SetResourceReference(Border.BorderBrushProperty, "Gold"); c.Margin = new Thickness(0, 12, 0, 6); gear.Children.Add(c);
        }
        Line("Weapons", g.Gear(b, k + ".weapons")); Line("Ammo", g.Gear(b, k + ".ammo"));
        List<ArmorSet> sets = g.Armor(b, k + ".armor");
        if (sets.Count > 0)
        {
            WrapPanel w = new WrapPanel();
            foreach (ArmorSet s in sets)
            {
                StackPanel p = new StackPanel { Margin = new Thickness(0, 0, 18, 4) }; TextBlock t = hub.Words(s.Name, 13); t.Margin = new Thickness(0, 0, 0, 4); p.Children.Add(t);
                StackPanel three = new StackPanel { Orientation = Orientation.Horizontal }; foreach (Item i in s.Pieces) three.Children.Add(hub.Slot(i)); p.Children.Add(three); w.Children.Add(p);
            }
            Labelled("Armor", w);
        }
        Line("Accessories", g.Gear(b, k + ".accessories").Concat(g.Gear(b, "all.accessories")).Distinct().ToList());
        Line("Potions and food", g.Gear(b, k + ".buffs").Concat(g.Gear(b, "all.buffs")).Distinct().ToList());
    }

    void Line(string label, List<Item> items)
    {
        if (items.Count == 0) return;
        WrapPanel w = new WrapPanel(); foreach (Item i in items) w.Children.Add(hub.Chip(i)); Labelled(label, w);
    }

    void Labelled(string label, UIElement what)
    {
        Grid g = new Grid { Margin = new Thickness(0, 10, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) }); g.ColumnDefinitions.Add(new ColumnDefinition());
        TextBlock t = hub.Words(label, 14, "Muted"); t.Margin = new Thickness(0, 9, 8, 0); g.Children.Add(t); Grid.SetColumn(what, 1); g.Children.Add(what); gear.Children.Add(g);
    }

    void Health(List<Npc> parts)
    {
        Head("What you're up against"); Grid g = new Grid(); string[] heads = { "", "Normal", "Expert", "Master", "Damage", "Defense" };
        foreach (string h in heads) g.ColumnDefinitions.Add(new ColumnDefinition { Width = h == "" ? new GridLength(1.7, GridUnitType.Star) : new GridLength(1, GridUnitType.Star) });
        Action<int, int, string, string, bool> put = (r, c, text, key, bold) => { TextBlock t = hub.Words(text, 14, key, bold); t.Margin = new Thickness(0, 4, 8, 4); Grid.SetRow(t, r); Grid.SetColumn(t, c); g.Children.Add(t); };
        g.RowDefinitions.Add(new RowDefinition()); for (int c = 1; c < 6; c++) put(0, c, heads[c], "Muted", false); put(0, 0, "Health", "Muted", false);
        int row = 1;
        foreach (Npc n in parts.GroupBy(p => p.Name + p.Life[0]).Select(x => x.First()))
        {
            g.RowDefinitions.Add(new RowDefinition()); put(row, 0, n.Name, null, false);
            for (int m = 0; m < 3; m++) put(row, m + 1, int.Parse(n.Life[m]).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture), null, true);
            put(row, 4, n.Damage[0], null, false); put(row, 5, n.Defence.ToString(), null, false); row++;
        }
        body.Children.Add(hub.Card(g));
    }

    void Drops(Boss b, List<Npc> parts)
    {
        List<Source> all = parts.SelectMany(p => hub.Wiki.Drops(p.Id)).GroupBy(s => s.Item.Id).Select(g => g.OrderByDescending(s => s.Chance).First()).OrderByDescending(s => s.Chance).ThenBy(s => s.Item.Name).ToList();
        if (all.Count == 0) return;
        Head("What it drops"); WrapPanel w = new WrapPanel(); foreach (Source s in all) w.Children.Add(hub.Chip(s.Item, null, Wiki.Percent(s.Chance) + (s.Detail == "" ? "" : ", " + s.Detail))); body.Children.Add(w);
    }
}
