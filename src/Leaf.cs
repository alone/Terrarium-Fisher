// What the pages about mobs, people and events are put together from.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

public class Leaf
{
    public readonly StackPanel Body; readonly Hub hub;
    public Leaf(Hub hub, StackPanel body) { this.hub = hub; Body = body; }
    public void Add(UIElement e) { Body.Children.Add(e); }

    public void Head(string text) { TextBlock h = hub.Heading(text); if (Body.Children.Count == 0) h.Margin = new Thickness(0, 2, 0, 10); Add(h); }
    public void Text(string text, double size = 15, string key = null) { TextBlock t = hub.Rich(text, size, key); t.MaxWidth = 720; t.HorizontalAlignment = HorizontalAlignment.Left; t.Margin = new Thickness(0, 0, 0, 8); Add(t); }

    // The one thing to read first.
    public void Note(string label, string text)
    {
        StackPanel p = new StackPanel(); p.Children.Add(hub.Words(label, 13, "Gold", true)); TextBlock t = hub.Rich(text, 15); t.Margin = new Thickness(0, 4, 0, 0); p.Children.Add(t);
        Border b = hub.Card(p); b.BorderThickness = new Thickness(4, 0, 0, 0); b.CornerRadius = new CornerRadius(0, 4, 4, 0); b.SetResourceReference(Border.BorderBrushProperty, "Gold"); if (Body.Children.Count > 0) b.Margin = new Thickness(0, 12, 0, 0); Add(b);
    }

    // steps: things to do one after the other are numbered, the rest get a dot.
    public void Points(string head, List<string> all, string dot = "Gold", bool steps = false)
    {
        if (all.Count == 0) return; if (head != null) Head(head); steps &= all.Count > 1;
        for (int i = 0; i < all.Count; i++)
        {
            DockPanel d = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
            if (steps) { TextBlock n = hub.Words((i + 1).ToString(), 15, dot, true); n.LineHeight = 21; n.Width = 20; n.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(n); }
            else { Border b = new Border { Width = 6, Height = 6, Margin = new Thickness(2, 8, 12, 0), VerticalAlignment = VerticalAlignment.Top }; b.SetResourceReference(Border.BackgroundProperty, dot); d.Children.Add(b); }
            TextBlock t = hub.Rich(all[i], 15); t.MaxWidth = 720; t.HorizontalAlignment = HorizontalAlignment.Left; d.Children.Add(t); Add(d);
        }
    }

    public static WrapPanel Wrap(IEnumerable<UIElement> all) { WrapPanel w = new WrapPanel(); foreach (UIElement e in all) w.Children.Add(e); return w; }
    public static StackPanel Pile(IEnumerable<UIElement> all) { StackPanel w = new StackPanel(); foreach (UIElement e in all) w.Children.Add(e); return w; }
    public void Chips(string head, IEnumerable<Item> items) { if (!items.Any()) return; Head(head); Add(Wrap(items.Select(i => (UIElement)hub.Chip(i)))); }

    // Shows the first few and unfolds the rest on request.
    public void Capped(List<Func<UIElement>> all, int most, string what = "", Func<IEnumerable<UIElement>, Panel> lay = null)
    {
        if (all.Count == 0) return; lay = lay ?? Wrap; if (all.Count <= most + 3) { Add(lay(all.Select(f => f()))); return; }
        Add(lay(all.Take(most).Select(f => f()))); int place = Body.Children.Count; Button more = null;
        more = hub.Link("Show all " + all.Count + (what == "" ? "" : " " + what), delegate { Panel rest = lay(all.Skip(most).Select(f => f())); Body.Children.Remove(more); Body.Children.Insert(place, rest); Hub.Unfold(rest, true); }); Add(more);
    }

    // An item with what it's made of, taking turns where a world can have either.
    public void Made(Item i)
    {
        StackPanel p = new StackPanel(); WrapPanel line = new WrapPanel(); line.Children.Add(hub.Chip(i)); p.Children.Add(line); Recipe r = hub.Wiki.Main(i) ?? hub.Wiki.Recipes(i).FirstOrDefault(); string from;
        if (r != null) { TextBlock t = hub.Words("needs", 14, "Muted"); t.Margin = new Thickness(4, 9, 10, 0); line.Children.Add(t); Node whole = hub.Wiki.Tree(i, 1); foreach (Need n in whole.Parts.Count > 0 ? whole.Parts.Select(x => x.Need).ToList() : r.Needs) line.Children.Add(hub.Chip(n)); from = "Made " + hub.Wiki.At(r) + "."; }
        else { from = hub.Wiki.Place(i); if (from == null) return; }
        TextBlock made = hub.Rich(from, 13, "Muted"); made.Margin = new Thickness(2, 2, 0, 0); p.Children.Add(made); Border c = hub.Card(p); c.Margin = new Thickness(0, 4, 0, 0); Add(c);
    }

    // One line about a mob, which leads to its page. late: say so when it's only there in Hardmode.
    public UIElement Foe(Mob m, bool late)
    {
        DockPanel d = new DockPanel { Margin = new Thickness(10, 6, 10, 6) }; Npc n = m.Main; ImageSource art = hub.Look(m); d.Children.Add(new Border { Width = 58, Height = 48, Margin = new Thickness(0, 0, 14, 0), Child = Hub.Picture(art, 56, 46) });
        List<Source> drops = m.Kinds.SelectMany(k => hub.Wiki.Drops(k.Id)).Where(s => s.Item != n.Banner && (s.Item.Id < 71 || s.Item.Id > 74)).GroupBy(s => s.Item.Id).Select(g => g.OrderByDescending(s => s.Chance).First()).OrderByDescending(s => s.Chance).ToList();
        StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(right, Dock.Right); foreach (Source s in drops.Take(5)) { Button x = hub.Slot(s.Item, 1, 40); x.Margin = new Thickness(5, 0, 0, 0); AutomationProperties.SetName(x, s.Item.Name + ", drops " + Wiki.Percent(s.Chance)); right.Children.Add(x); } d.Children.Add(right);
        StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; WrapPanel top = new WrapPanel(); TextBlock name = hub.Words(m.Name, 15, null, true); name.Margin = new Thickness(0, 0, 9, 0); top.Children.Add(name); if (m.Hardmode && late) top.Children.Add(Late()); words.Children.Add(top);
        words.Children.Add(hub.Words(m.Critter ? "Critter" : n.Life[0] + " health, " + n.Damage[0] + " damage" + (n.Defence > 0 ? ", " + n.Defence + " defense" : ""), 13, "Muted")); d.Children.Add(words);
        Button b = new Button { Style = (Style)hub.Window.FindResource("Caption"), Template = (ControlTemplate)hub.Window.FindResource("BossRow"), Width = double.NaN, Height = double.NaN, HorizontalAlignment = HorizontalAlignment.Stretch, Cursor = System.Windows.Input.Cursors.Hand, Foreground = (Brush)hub.Window.FindResource("Text"), Content = d, Margin = new Thickness(0, 0, 0, 5) };
        b.SetResourceReference(Control.BackgroundProperty, "Inset"); AutomationProperties.SetName(b, m.Name + (m.Hardmode ? ", Hardmode" : "")); b.Click += delegate { hub.OpenMob(m); }; return b;
    }

    public Border Late() { return new Border { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Padding = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Center, Background = (Brush)hub.Window.FindResource("LateFill"), BorderBrush = (Brush)hub.Window.FindResource("LateLine"), Child = new TextBlock { Text = "Hardmode", FontSize = 12, Foreground = (Brush)hub.Window.FindResource("LateText") } }; }

    public void Turn<T>(IList<T> all, T here, Action<T> open)
    {
        int at = all.IndexOf(here); if (at < 0) return; DockPanel nav = new DockPanel { Margin = new Thickness(0, 26, 0, 0), LastChildFill = false };
        if (at > 0) { T before = all[at - 1]; nav.Children.Add(hub.Quiet("Before: " + before, () => open(before))); }
        if (at < all.Count - 1) { T after = all[at + 1]; Button next = hub.Quiet("Next: " + after, () => open(after)); DockPanel.SetDock(next, Dock.Right); nav.Children.Add(next); } Add(nav);
    }

    // Numbers with what they mean below.
    public Border Facts(params string[] pairs)
    {
        WrapPanel p = new WrapPanel(); for (int i = 0; i < pairs.Length; i += 2) if (pairs[i + 1] != null) { StackPanel s = new StackPanel { Margin = new Thickness(0, 0, 28, 0) }; s.Children.Add(hub.Words(pairs[i + 1], 16, null, true)); s.Children.Add(hub.Words(pairs[i], 12, "Muted")); p.Children.Add(s); }
        return hub.Card(p);
    }
}

// A row in the long list of mobs. Read when it scrolls into view.
public class MobRow
{
    public Mob Mob; public Hub Hub;
    public string Name { get { return Mob.Name; } }
    public string Late { get { return Mob.Hardmode ? "Hardmode" + (Rest == "" ? "" : ", ") : ""; } }
    public string Rest { get { return Mob.Where != "" ? Mob.Where : Mob.Boss != null || Mob.Shot || Mob.Critter || Mob.Proof ? Mob.What : ""; } }
    public ImageSource Image { get { return Hub.Look(Mob); } }
    public override string ToString() { return Name; }
}
