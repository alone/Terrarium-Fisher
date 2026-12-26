// The Hotkeys tab: the hotbar as it is in the game, and a key for each slot.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

public class HotkeysTab
{
    readonly Hub hub; readonly Hotkeys keys; readonly HallowStage scene = new HallowStage();
    readonly Hotkey[] slots = new Hotkey[10]; readonly Button[] bar = new Button[10];
    readonly CheckBox on; readonly Button setKey; readonly RadioButton stay, once;
    int slot, inHand = -1; bool filling; View view = new View(); HashSet<int> taken = new HashSet<int>(); string note;
    public bool Listening { get; private set; }

    public HotkeysTab(Hub hub, Engine engine)
    {
        this.hub = hub; keys = new Hotkeys(engine);
        hub.Get<Border>("HallowHost").Child = scene; scene.Arrived += (earth, color) => hub.Dress("HotkeysPage", "KeysGround", earth, color); hub.Refreshed += delegate { scene.Load(hub.Pictures.Loader); };
        on = hub.Get<CheckBox>("HotkeysOn"); setKey = hub.Get<Button>("SetKey"); stay = hub.Get<RadioButton>("Stay"); once = hub.Get<RadioButton>("Once");
        string s;
        for (int i = 0; i < 10; i++) if (hub.Stats.Other.TryGetValue("hotkey." + i, out s)) slots[i] = Hotkey.Parse(s);
        on.IsChecked = !(hub.Stats.Other.TryGetValue("hotkeys", out s) && s == "off");
        for (int i = 0; i < 10; i++)
        {
            int at = i; bar[i] = new Button { Style = (Style)hub.Window.FindResource("HotSlot"), Width = 80, Height = 88, Margin = new Thickness(4, 0, 4, 0), RenderTransform = new ScaleTransform(1, 1) };
            bar[i].Click += delegate { Select(at); };
            hub.Get<StackPanel>("Hotbar").Children.Add(bar[i]);
        }
        on.Checked += delegate { Changed(); }; on.Unchecked += delegate { Changed(); };
        setKey.Click += delegate { Listen(!Listening); };
        hub.Get<Button>("ClearKey").Click += delegate { slots[slot] = null; note = null; Changed(); setKey.Focus(); };
        stay.Checked += delegate { How(false); }; once.Checked += delegate { How(true); };
        hub.Window.PreviewKeyDown += Pressed;
        hub.Window.PreviewMouseDown += Clicked;
        hub.Window.Deactivated += delegate { Listen(false); };
        keys.Pressed += n => hub.Window.Dispatcher.BeginInvoke(new Action(delegate { Flash(n); }));
        keys.Taken += l => hub.Window.Dispatcher.BeginInvoke(new Action(delegate { taken = new HashSet<int>(l); Draw(); }));
        hub.Refreshed += Draw;
        Apply(); Draw();
    }

    public void Start() { keys.Start(); }

    Item Holds(int i) { Item it; return hub.Carried != null && hub.Wiki.Items.TryGetValue(hub.Carried[i], out it) ? it : null; }
    static string Number(int i) { return i == 9 ? "0" : (i + 1).ToString(); }

    public void Carry(int[] carried, int selected) { inHand = selected; Draw(); }
    public void Show(View v)
    {
        bool same = view.Phase == v.Phase; view = v;
        if (!same) Headline();
    }

    void Select(int i) { if (slot != i) { Listen(false); note = null; } slot = i; Draw(); }

    void How(bool back)
    {
        if (filling || slots[slot] == null) return;
        slots[slot] = new Hotkey { Key = slots[slot].Key, Mods = slots[slot].Mods, Back = back }; Changed();
    }

    void Changed()
    {
        for (int i = 0; i < 10; i++) if (slots[i] == null) hub.Stats.Other.Remove("hotkey." + i); else hub.Stats.Other["hotkey." + i] = slots[i].ToString();
        hub.Stats.Other["hotkeys"] = on.IsChecked == true ? "on" : "off";
        taken.Clear(); hub.Save(); Apply(); Draw();
    }

    void Apply() { keys.Current = new Hotkeys.Setup { On = on.IsChecked == true, Slots = (Hotkey[])slots.Clone() }; }

    // ---- choosing a key

    public void Listen(bool start)
    {
        if (Listening == start) return;
        Listening = start;
        if (start) { note = "Press the key you want, alone or with Ctrl, Alt or Shift. The side buttons of a mouse work too. Esc cancels."; setKey.Focus(); }
        else note = null;
        setKey.BeginAnimation(UIElement.OpacityProperty, start && SystemParameters.ClientAreaAnimation
            ? new DoubleAnimation(1, .55, TimeSpan.FromSeconds(.6)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever } : null);
        Draw();
    }

    void Pressed(object sender, KeyEventArgs e)
    {
        if (!Listening) return;
        e.Handled = true;
        Key k = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key == Key.DeadCharProcessed ? e.DeadCharProcessedKey : e.Key;
        if (k == Key.Escape) { Listen(false); return; }
        if (k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftShift || k == Key.RightShift || k == Key.None) return;
        Assign(KeyInterop.VirtualKeyFromKey(k));
    }

    void Clicked(object sender, MouseButtonEventArgs e)
    {
        if (!Listening) return;
        int b = e.ChangedButton == MouseButton.Middle ? 4 : e.ChangedButton == MouseButton.XButton1 ? 5 : e.ChangedButton == MouseButton.XButton2 ? 6 : 0;
        if (b == 0) return;
        e.Handled = true; Assign(b);
    }

    void Assign(int key)
    {
        ModifierKeys m = Keyboard.Modifiers;
        int mods = ((m & ModifierKeys.Alt) != 0 ? 1 : 0) | ((m & ModifierKeys.Control) != 0 ? 2 : 0) | ((m & ModifierKeys.Shift) != 0 ? 4 : 0);
        string no = Hotkey.Refuse(key, mods);
        if (no != null) { note = no; Draw(); return; }
        // Something that isn't a weapon or tool, such as a Rod of Discord, is usually wanted only for a moment.
        Item i = Holds(slot); bool back = slots[slot] != null ? slots[slot].Back : i != null && !i.Weapon && !i.Tool && i.Get("tile") == 0 && i.Get("wall") == 0;
        Hotkey k = new Hotkey { Key = key, Mods = mods, Back = back };
        int had = Array.FindIndex(slots, s => s != null && s.Key == key && s.Mods == mods);
        if (had >= 0 && had != slot) slots[had] = null;
        slots[slot] = k; Listen(false);
        note = had >= 0 && had != slot ? k.Name + " was on slot " + Number(had) + ". It's on this slot now." : null;
        Changed(); Pop(bar[slot], 1.12); scene.Burst(Across(slot));
    }

    double Across(int i)
    {
        try { return bar[i].TranslatePoint(new Point(40, 0), scene).X / Math.Max(1, scene.ActualWidth); } catch (InvalidOperationException) { return .5; }
    }

    static void Pop(Button b, double by)
    {
        b.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, Hub.Tween(by, 1, .35)); b.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, Hub.Tween(by, 1, .35));
    }

    public void Flash(int i) { if (bar[i].IsVisible) { Pop(bar[i], 1.18); scene.Burst(Across(i)); } }

    // ---- drawing

    void Headline()
    {
        bool game = view.Phase != Phase.Offline && view.Phase != Phase.Connecting; int n = slots.Count(k => k != null);
        hub.Get<TextBlock>("KeysHeadline").Text = on.IsChecked != true ? "Hotkeys are off" : n == 0 ? "Pick a slot, then give it a key" : n == 1 ? "1 hotkey is ready" : n + " hotkeys are ready";
        hub.Get<TextBlock>("KeysDetail").Text = on.IsChecked != true ? "Your keys are kept for when you turn them back on."
            : !game ? "They start working by themselves once Terraria is running." : hub.Carried == null ? "They work as soon as you're in a world." : "They work while you play, and rest while you chat or use the inventory.";
    }

    void Draw()
    {
        Headline();
        for (int i = 0; i < 10; i++)
        {
            Item it = Holds(i); Hotkey k = slots[i]; Grid g = new Grid();
            TextBlock n = hub.Words(Number(i), 13, null, true); n.Margin = new Thickness(6, 3, 0, 0); n.VerticalAlignment = VerticalAlignment.Top; n.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(n);
            if (i == inHand) // what the player is holding right now
            {
                Border held = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = (Brush)hub.Window.FindResource("Gold"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 7, 7, 0), ToolTip = "In your hand" };
                g.Children.Add(held);
            }
            if (it != null) { Image pic = Hub.Picture(hub.Pictures.Item(it.Id), 48, 40); pic.Margin = new Thickness(0, 0, 0, 14); g.Children.Add(pic); }
            Border cap = Cap(k == null ? "No key" : k.Name, k != null, 11); cap.VerticalAlignment = VerticalAlignment.Bottom; cap.HorizontalAlignment = HorizontalAlignment.Center; cap.Margin = new Thickness(3, 0, 3, 4); cap.MaxWidth = 70;
            if (on.IsChecked != true) cap.Opacity = .5;
            g.Children.Add(cap);
            bar[i].Content = g; bar[i].Tag = i == slot ? "on" : null;
            bar[i].ToolTip = it == null ? null : it.Name;
            AutomationProperties.SetName(bar[i], "Slot " + Number(i) + (it == null ? "" : ", " + it.Name) + (k == null ? ", no key" : ", key " + k.Name));
        }

        Item item = Holds(slot); Hotkey key = slots[slot]; filling = true;
        hub.Get<TextBlock>("SlotName").Text = "Slot " + Number(slot) + (item == null ? "" : ": " + item.Name);
        setKey.Content = Listening ? "Press a key" : key == null ? "Choose a key" : "Key: " + key.Name;
        hub.Get<Button>("ClearKey").Visibility = key == null || Listening ? Visibility.Collapsed : Visibility.Visible;
        string replaces = key == null ? null : key.Replaces;
        hub.Get<TextBlock>("KeyNote").Text = note ?? (key != null && taken.Contains(slot) ? "Another program already uses " + key.Name + ", so it can't work here. Choose another key."
            : replaces != null ? key.Name + " is Terraria's key for " + replaces + ". While hotkeys are on, it does this instead."
            : key == null ? "Then choose what the key does." : "Select the button to change the key.");
        stay.IsEnabled = once.IsEnabled = key != null; stay.IsChecked = key != null && !key.Back; once.IsChecked = key != null && key.Back; filling = false;

        StackPanel list = hub.Get<StackPanel>("KeysList"); list.Children.Clear(); bool any = slots.Any(k => k != null);
        hub.Get<TextBlock>("KeysListTitle").Text = any ? "Your hotkeys" : "Ideas for boss fights";
        if (any) for (int i = 0; i < 10; i++) { if (slots[i] != null) list.Children.Add(Row(i)); }
        else
        {
            list.Children.Add(Idea("Rod of Discord", "Teleport out of an attack and keep your weapon in hand.")); list.Children.Add(Idea("Greater Healing Potion", "Drink from a slot of your own choice."));
            list.Children.Add(Idea("Daedalus Stormbow", "Swap to a second weapon for the next phase.")); list.Children.Add(Idea("Magic Mirror", "Get home in one key press."));
        }
    }

    Border Cap(string text, bool filled, double size)
    {
        TextBlock t = new TextBlock { Text = text, FontSize = size, FontWeight = filled ? FontWeights.Bold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, filled ? "Ink" : "Muted");
        Border b = new Border { CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 2, 6, 2), Child = t };
        if (filled) b.SetResourceReference(Border.BackgroundProperty, "Gold");
        return b;
    }

    Button Row(int i)
    {
        Item it = Holds(i); DockPanel d = new DockPanel { Margin = new Thickness(8, 6, 8, 6) };
        Border cap = Cap(slots[i].Name, true, 13); cap.MinWidth = 40; cap.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(cap, Dock.Right); d.Children.Add(cap);
        Image pic = Hub.Picture(it == null ? null : hub.Pictures.Item(it.Id), 36, 32); pic.Margin = new Thickness(0, 0, 12, 0); DockPanel.SetDock(pic, Dock.Left); d.Children.Add(pic);
        StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = "Slot " + Number(i) + (it == null ? "" : ": " + it.Name), TextTrimming = TextTrimming.CharacterEllipsis });
        words.Children.Add(hub.Words(taken.Contains(i) ? "Used by another program" : slots[i].Back ? "Use once, then back" : "Switch to it", 12, taken.Contains(i) ? "Gold" : "Muted"));
        d.Children.Add(words);
        Button b = new Button { Style = (Style)hub.Window.FindResource("Slot"), Content = d, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 6) };
        AutomationProperties.SetName(b, "Slot " + Number(i) + ", key " + slots[i].Name); b.Click += delegate { Select(i); };
        return b;
    }

    FrameworkElement Idea(string name, string why)
    {
        Item i = hub.Wiki.Find(name); DockPanel d = new DockPanel { Margin = new Thickness(6) };
        Button s = hub.Slot(i, 1, 44); s.Margin = new Thickness(0, 0, 12, 0); d.Children.Add(s);
        StackPanel p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(hub.Words(name, 14, null, true)); p.Children.Add(hub.Words(why, 13, "Muted")); d.Children.Add(p);
        return d;
    }
}
