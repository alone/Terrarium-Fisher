// The Biomes tab: every place in the world in the order you'd visit it, where it is, what to do there and what lives there.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

public class BiomesTab
{
    readonly Hub hub; readonly BossStage scene = new BossStage(); readonly StackPanel body, list; readonly WorldMap map;
    readonly List<Button> rows = new List<Button>(); Biome current;

    public BiomesTab(Hub hub)
    {
        this.hub = hub; hub.Get<Border>("BiomeHost").Child = scene; scene.Arrived += (earth, color) => hub.Dress("BiomesPage", "BiomeGround", earth, color);
        body = hub.Get<StackPanel>("BiomeBody"); list = hub.Get<StackPanel>("Atlas"); map = new WorldMap(hub.Atlas) { Go = Open, HorizontalAlignment = HorizontalAlignment.Left };
        List(); hub.Refreshed += delegate { List(); if (current != null) Draw(current, false); };
    }

    public void Shown()
    {
        string s; if (current != null) return;
        hub.Stats.Other.TryGetValue("biome", out s); Draw(hub.Atlas.Find(s) ?? hub.Atlas.Biomes[0], true);
    }

    public void Open(Biome b) { if (b != current) { Draw(b, true); hub.Stats.Other["biome"] = b.Name; hub.Save(); } }

    void List()
    {
        list.Children.Clear(); rows.Clear();
        foreach (Biome biome in hub.Atlas.Biomes)
        {
            Biome b = biome;
            DockPanel d = new DockPanel { Margin = new Thickness(8, 4, 6, 4) }; Border frame = new Border { Width = 62, Height = 36, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 11, 0) }; ImageSource art = hub.Pictures.Painting(b.Map);
            if (art != null) frame.Background = new ImageBrush(art) { Stretch = Stretch.UniformToFill }; else frame.SetResourceReference(Border.BackgroundProperty, "Inset"); RenderOptions.SetBitmapScalingMode(frame, BitmapScalingMode.HighQuality);
            d.Children.Add(frame); TextBlock name = hub.Words(b.Name, 14); name.TextWrapping = TextWrapping.Wrap; StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(name); if (b.Hardmode) { Border late = Late(); late.HorizontalAlignment = HorizontalAlignment.Left; late.Margin = new Thickness(0, 2, 0, 0); words.Children.Add(late); } d.Children.Add(words);
            Button row = new Button { Style = (Style)hub.Window.FindResource("Caption"), Width = double.NaN, Height = double.NaN, Tag = b, Content = d, Cursor = System.Windows.Input.Cursors.Hand, Foreground = (Brush)hub.Window.FindResource("Text") };
            row.Template = (ControlTemplate)hub.Window.FindResource("BossRow"); AutomationProperties.SetName(row, b.Name + (b.Hardmode ? ", Hardmode" : "")); row.Click += delegate { Open(b); }; rows.Add(row); list.Children.Add(row);
        }
        Mark();
    }

    Border Late() { return new Border { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Padding = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Center, Background = (Brush)hub.Window.FindResource("LateFill"), BorderBrush = (Brush)hub.Window.FindResource("LateLine"), Child = new TextBlock { Text = "Hardmode", FontSize = 12, Foreground = (Brush)hub.Window.FindResource("LateText") } }; }

    void Mark()
    {
        foreach (Button r in rows)
        {
            bool on = r.Tag == current; DockPanel d = (DockPanel)r.Content; ((Border)d.Children[0]).SetResourceReference(Border.BorderBrushProperty, on ? "Gold" : "Raised"); ((TextBlock)((StackPanel)d.Children[1]).Children[0]).FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
            if (on) { r.SetResourceReference(Control.BackgroundProperty, "Raised"); Button at = r; r.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate { if (at == rows[0]) hub.Get<ScrollViewer>("AtlasScroll").ScrollToTop(); else at.BringIntoView(); })); } else r.Background = Brushes.Transparent;
        }
    }

    void Head(string text) { TextBlock h = hub.Heading(text); if (body.Children.Count == 0) h.Margin = new Thickness(0, 2, 0, 10); body.Children.Add(h); }

    void Points(string head, List<string> all, string dot)
    {
        if (all.Count == 0) return; Head(head);
        foreach (string text in all)
        {
            DockPanel d = new DockPanel { Margin = new Thickness(0, 0, 0, 7) }; Border b = new Border { Width = 6, Height = 6, Margin = new Thickness(2, 8, 12, 0), VerticalAlignment = VerticalAlignment.Top }; b.SetResourceReference(Border.BackgroundProperty, dot);
            TextBlock t = hub.Rich(text, 15); t.MaxWidth = 720; t.HorizontalAlignment = HorizontalAlignment.Left; d.Children.Add(b); d.Children.Add(t); body.Children.Add(d);
        }
    }

    void Draw(Biome b, bool moved)
    {
        current = b; hub.Here = b; Mark(); map.Current = b; if (map.Parent != null) ((Panel)map.Parent).Children.Remove(map);
        hub.Get<TextBlock>("BiomeName").Text = b.Name; hub.Get<Border>("BiomeStage").Visibility = b.Hardmode ? Visibility.Visible : Visibility.Collapsed; hub.Fill(hub.Get<TextBlock>("BiomeWhere"), b.About);
        if (moved || !scene.Ready) scene.Show(b, hub.Wiki, hub.Pictures.Loader); body.Children.Clear();

        StackPanel ready = new StackPanel(); ready.Children.Add(hub.Words("When to go", 13, "Gold", true)); TextBlock when = hub.Rich(b.Ready, 15); when.Margin = new Thickness(0, 4, 0, 0); ready.Children.Add(when);
        Border note = hub.Card(ready); note.BorderThickness = new Thickness(4, 0, 0, 0); note.CornerRadius = new CornerRadius(0, 4, 4, 0); note.SetResourceReference(Border.BorderBrushProperty, "Gold"); body.Children.Add(note);

        Points("How to find it", b.Find, "Gold"); StackPanel world = new StackPanel(); world.Children.Add(map); TextBlock hint = hub.Words("An example world. Yours can be laid out differently, and has either the Corruption or the Crimson. Click a place to read about it.", 13, "Muted"); hint.Margin = new Thickness(0, 9, 0, 0); world.Children.Add(hint);
        Border card = hub.Card(world); card.Margin = new Thickness(0, 6, 0, 0); body.Children.Add(card);

        Points("What to do there", b.Do, "Gold"); Points("What to watch out for", b.Care, "Danger"); Points(b.Hardmode ? "Good to know" : "Once Hardmode begins", b.Hard, "LateLine");
        Chips("Worth taking home", b.Take); Bosses(b);
        Doors("Events here", hub.Census.Affairs.Where(a => hub.Links.Biomes(a.About + " " + a.Time + " " + string.Join(" ", a.Start)).Contains(b))); Lives(b); Doors("Critters", hub.Census.Mobs.Where(m => m.Critter && m.Biomes.Contains(b)));
        Doors("Who likes living here", hub.Census.People.Where(p => p.Moods.Any(m => m.Level > 0 && hub.Census.Place(m) == b)));

        List<Source> fish = hub.Atlas.Fish(b); if (fish.Count > 0) { Head(b.Water == "in lava" ? "Fishing in its lava" : b.Water == "in honey" ? "Fishing in its honey" : "Fishing here"); Capped(fish.OrderByDescending(s => s.Item.Rare).ThenBy(s => s.Item.Name).Select(s => (Func<UIElement>)(() => hub.Chip(s.Item, null, Short(s.Detail, b)))).ToList(), 12); }
        Blocks(b);
        HashSet<Item> had = new HashSet<Item>(b.Take.Concat(b.Blocks)); List<Item> more = hub.Wiki.Sorted.Where(i => !had.Contains(i) && hub.Links.Biomes(hub.Wiki.Place(i)).Contains(b)).ToList();
        if (more.Count > 0) { Head("Also found here"); Capped(more.Select(i => (Func<UIElement>)(() => hub.Chip(i))).ToList(), 12); }

        int at = hub.Atlas.Biomes.IndexOf(b); DockPanel nav = new DockPanel { Margin = new Thickness(0, 26, 0, 0), LastChildFill = false };
        if (at > 0) nav.Children.Add(hub.Quiet("Before: " + hub.Atlas.Biomes[at - 1].Name, () => Open(hub.Atlas.Biomes[at - 1])));
        if (at < hub.Atlas.Biomes.Count - 1) { Button next = hub.Quiet("Next: " + hub.Atlas.Biomes[at + 1].Name, () => Open(hub.Atlas.Biomes[at + 1])); DockPanel.SetDock(next, Dock.Right); nav.Children.Add(next); }
        body.Children.Add(nav);
        if (!moved) return;
        hub.Get<ScrollViewer>("BiomeScroll").ScrollToTop(); Hub.Arrive(body, 0, 10); Hub.Arrive(hub.Get<StackPanel>("BiomeWords"), -12, 0);
    }

    // "Uncommon, in the Jungle, in Hardmode" on the Jungle's own page
    static string Short(string detail, Biome b) { string s = string.Join(", ", detail.Split(new[] { ", " }, StringSplitOptions.None).Where(x => !x.Equals(b.Water, StringComparison.OrdinalIgnoreCase))).ToLowerInvariant().Replace("hardmode", "Hardmode").Replace("angler", "Angler"); return s == "" ? null : s; }

    void Chips(string head, List<Item> items) { if (items.Count == 0) return; Head(head); WrapPanel w = new WrapPanel(); foreach (Item i in items) w.Children.Add(hub.Chip(i)); body.Children.Add(w); }

    void Capped(List<Func<UIElement>> all, int most)
    {
        WrapPanel w = new WrapPanel(); bool cut = all.Count > most + 3; foreach (Func<UIElement> f in cut ? all.Take(most) : all) w.Children.Add(f()); body.Children.Add(w); if (!cut) return; int place = body.Children.Count; Button more = null;
        more = hub.Link("Show all " + all.Count, delegate { WrapPanel rest = new WrapPanel(); foreach (Func<UIElement> f in all.Skip(most)) rest.Children.Add(f()); body.Children.Remove(more); body.Children.Insert(place, rest); Hub.Unfold(rest, true); }); body.Children.Add(more);
    }

    void Bosses(Biome b)
    {
        if (b.Bosses.Count == 0) return; Head(b.Bosses.Count == 1 ? "The boss here" : "The bosses here"); WrapPanel w = new WrapPanel();
        foreach (Boss one in b.Bosses)
        {
            Boss boss = one; StackPanel p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 5, 14, 5) }; ImageSource face = boss.Npcs.Where(hub.Wiki.Npcs.ContainsKey).Select(n => hub.Pictures.Head(hub.Wiki.Npcs[n].Head)).FirstOrDefault(i => i != null) ?? (boss.Icon != null ? hub.Pictures.Item(boss.Icon.Id) : null);
            if (face != null) { Image im = Hub.Picture(face, 34, 34); im.Margin = new Thickness(0, 0, 10, 0); p.Children.Add(im); } StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(hub.Words(boss.Name, 15, "Gold", true)); words.Children.Add(hub.Words("How to summon and beat it", 12, "Muted")); p.Children.Add(words);
            Button go = new Button { Style = (Style)hub.Window.FindResource("Slot"), Content = p, Margin = new Thickness(0, 0, 8, 6) }; AutomationProperties.SetName(go, boss.Name + ", boss guide"); go.Click += delegate { hub.OpenBoss(boss); }; w.Children.Add(go);
        }
        body.Children.Add(w);
    }

    void Doors(string head, IEnumerable<object> all)
    {
        List<object> these = all.ToList(); if (these.Count == 0) return; Head(head); Capped(these.Select(o => (Func<UIElement>)(() => hub.Door(o))).ToList(), 12);
    }

    void Lives(Biome b)
    {
        List<Npc> all = hub.Atlas.Enemies(b).Where(n => hub.Census.Mob(n.Name) != null && !hub.Census.Mob(n.Name).Critter).ToList(); if (all.Count == 0) return; Head("Who lives there"); int most = 8; Func<IEnumerable<Npc>, StackPanel> lay = some => { StackPanel p = new StackPanel(); foreach (Npc n in some) p.Children.Add(new Leaf(hub, p).Foe(hub.Census.Mob(n.Name), !b.Hardmode)); return p; };
        if (all.Count <= most + 2) { body.Children.Add(lay(all)); return; } body.Children.Add(lay(all.Take(most))); int place = body.Children.Count; Button more = null;
        more = hub.Link("Show all " + all.Count + " enemies", delegate { StackPanel rest = lay(all.Skip(most)); body.Children.Remove(more); body.Children.Insert(place, rest); Hub.Unfold(rest, true); }); body.Children.Add(more);
    }

    void Blocks(Biome b)
    {
        if (b.Blocks.Count == 0) return; Head("What it's built of"); WrapPanel w = new WrapPanel(); foreach (Item i in b.Blocks) w.Children.Add(hub.Chip(i)); if (b.Pylon != null) w.Children.Add(hub.Chip(b.Pylon, null, "teleports you here")); body.Children.Add(w);
    }
}
