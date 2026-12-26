// The Events tab: everything that can happen to a world, how to start it, who turns up and what it's good for.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

public class EventsTab
{
    readonly Hub hub; readonly BossStage scene = new BossStage(); readonly Leaf leaf; readonly StackPanel list; readonly List<Button> rows = new List<Button>(); Affair current;

    public EventsTab(Hub hub)
    {
        this.hub = hub; hub.Get<Border>("EventHost").Child = scene; scene.Arrived += (earth, color) => hub.Dress("EventsPage", "EventGround", earth, color);
        leaf = new Leaf(hub, hub.Get<StackPanel>("EventBody")); list = hub.Get<StackPanel>("Affairs"); List(); hub.Refreshed += delegate { List(); if (current != null) Draw(current, false); };
    }

    public void Shown() { string s; if (current != null) return; hub.Stats.Other.TryGetValue("event", out s); Draw(hub.Census.Affair(s) ?? hub.Census.Affairs[0], true); }
    public void Open(Affair a) { if (a == current) return; Draw(a, true); hub.Stats.Other["event"] = a.Name; hub.Save(); }

    void List()
    {
        list.Children.Clear(); rows.Clear();
        foreach (Affair one in hub.Census.Affairs)
        {
            Affair a = one; DockPanel d = new DockPanel { Margin = new Thickness(8, 5, 6, 5) }; Image im = Hub.Picture(hub.Look(a), 34, 32); im.Margin = new Thickness(0, 0, 11, 0); d.Children.Add(im); StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(hub.Words(a.Name, 14));
            TextBlock r = hub.Words("", 12, "Muted"); if (a.Hardmode) { System.Windows.Documents.Run late = new System.Windows.Documents.Run("Hardmode, "); late.Foreground = (Brush)hub.Window.FindResource("LateText"); r.Inlines.Add(late); } r.Inlines.Add(a.Hardmode ? MobsTab.Lower(a.Kind) : a.Kind); words.Children.Add(r); d.Children.Add(words);
            Button row = new Button { Style = (Style)hub.Window.FindResource("Caption"), Width = double.NaN, Height = double.NaN, Tag = a, Content = d, Cursor = System.Windows.Input.Cursors.Hand, Foreground = (Brush)hub.Window.FindResource("Text"), Template = (ControlTemplate)hub.Window.FindResource("BossRow") };
            AutomationProperties.SetName(row, a.Name + ", " + a.Kind + (a.Hardmode ? ", Hardmode" : "")); row.Click += delegate { Open(a); }; rows.Add(row); list.Children.Add(row);
        }
        Mark();
    }

    void Mark()
    {
        foreach (Button r in rows)
        {
            bool on = r.Tag == current; ((TextBlock)((StackPanel)((DockPanel)r.Content).Children[1]).Children[0]).FontWeight = on ? FontWeights.Bold : FontWeights.Normal; if (on) r.SetResourceReference(Control.BackgroundProperty, "Raised"); else r.Background = Brushes.Transparent;
            if (on) { Button at = r; r.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate { if (at == rows[0]) hub.Get<ScrollViewer>("AffairScroll").ScrollToTop(); else at.BringIntoView(); })); }
        }
    }

    void Draw(Affair a, bool moved)
    {
        current = a; hub.Here = a; Mark(); hub.Get<TextBlock>("EventName").Text = a.Name; hub.Get<Border>("EventStage").Visibility = a.Hardmode ? Visibility.Visible : Visibility.Collapsed; hub.Get<TextBlock>("EventWhat").Text = a.Kind; hub.Fill(hub.Get<TextBlock>("EventAbout"), a.About);
        if (moved || !scene.Ready) scene.Show(a.Scene, a.Cast.Select(Actor).Where(n => n != null).ToList(), hub.Pictures, false); leaf.Body.Children.Clear();

        leaf.Points("How it starts", a.Start); if (a.Call != null) leaf.Made(a.Call);
        leaf.Head("When it happens and how it ends"); leaf.Points(null, new[] { a.Time }.Concat(a.End.Split('\n')).ToList());
        leaf.Points("How to make the most of it", a.Do); leaf.Points("What to watch out for", a.Care, "Danger");
        if (a.Bosses.Count > 0) { leaf.Head(a.Bosses.Count == 1 ? "The boss that comes with it" : "The bosses that come with it"); leaf.Add(Leaf.Wrap(a.Bosses.Select(b => (UIElement)hub.Door(b, "How to beat it")))); }
        leaf.Chips("Worth getting", a.Prize);
        List<Mob> mobs = a.Mobs.OrderBy(m => m.Critter ? 1 : 0).ThenBy(m => m.Hardmode && !a.Hardmode ? 1 : 0).ThenBy(m => int.Parse(m.Main.Life[0])).ToList(); if (mobs.Count > 0) { leaf.Head("Who turns up"); leaf.Capped(mobs.Select(m => (Func<UIElement>)(() => leaf.Foe(m, !a.Hardmode))).ToList(), 8, "mobs", Leaf.Pile); }
        if (a.After.Count > 0 || a.Brings != null) { leaf.Points("What it changes", a.After); if (a.Brings != null) { if (a.After.Count == 0) leaf.Head("Who can move in then"); leaf.Add(Leaf.Wrap(new[] { (UIElement)hub.Door(a.Brings, "can move in after this") })); } }
        leaf.Turn(hub.Census.Affairs, a, Open); if (!moved) return; hub.Get<ScrollViewer>("EventScroll").ScrollToTop(); Hub.Arrive(leaf.Body, 0, 10); Hub.Arrive(hub.Get<StackPanel>("EventWords"), -12, 0);
    }

    Npc Actor(string name) { Mob m = hub.Census.Mob(name); if (m != null) return m.Main; Person p = hub.Census.Person(name); return p == null ? null : p.Npc; }
}
