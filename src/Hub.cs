// What the tabs share: the data, item buttons, links and motion.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

public class Hub
{
    public Window Window; public Stats Stats; public Action Save;
    public readonly Wiki Wiki = new Wiki();
    public readonly Guide Guide; public readonly Atlas Atlas; public readonly Census Census; public readonly Links Links;
    public object Here;                         // what the open page is about; it needs no links to itself
    public Pictures Pictures = new Pictures(null);
    public GameText Text;                       // null until the installed game has been read
    public int[] Carried;                       // null when not in a world
    public Action<Item> OpenItem = delegate { };
    public Action<Boss> OpenBoss = delegate { };
    public Action<Biome> OpenBiome = delegate { };
    public Action<Mob> OpenMob = delegate { };
    public Action<Person> OpenPerson = delegate { };
    public Action<Affair> OpenAffair = delegate { };
    public event Action Refreshed = delegate { }; // pictures and descriptions have arrived
    bool looking;

    public Hub() { Guide = new Guide(Wiki); Atlas = new Atlas(Wiki, Guide); Census = new Census(Wiki, Guide, Atlas); Links = new Links(Wiki, Guide, Atlas, Census); }

    // Pictures and descriptions come from the installed game, which doesn't need to be running.
    public void FindGame(string known)
    {
        if (looking || Text != null) return;
        looking = true;
        ThreadPool.QueueUserWorkItem(delegate
        {
            string exe = Engine.FindGame(known); Pictures pictures = null; GameText text = null;
            try { if (exe != null) { pictures = new Pictures(exe); text = new GameText(new GameInfo(exe)); } }
            catch (Exception) { } // an unreadable game file only costs the descriptions
            Window.Dispatcher.BeginInvoke(new Action(delegate
            {
                looking = false;
                if (pictures == null) return;
                Pictures = pictures; Text = text; Stats.Other["game"] = exe; Refreshed();
            }));
        });
    }

    public T Get<T>(string name) where T : class { return (T)Window.FindName(name); }

    // ---- building blocks

    // key: a colour's name in Window.xaml. Followed live, because each page has its own tint.
    public TextBlock Words(string text, double size = 14, string key = null, bool bold = false)
    {
        TextBlock t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal };
        if (key != null) t.SetResourceReference(TextBlock.ForegroundProperty, key);
        return t;
    }

    // Names of items, bosses and biomes become links to their pages, whether or not they are written as {Item}.
    public TextBlock Rich(string text, double size = 14, string key = null, bool bold = false)
    {
        TextBlock t = Words("", size, key, bold); t.LineHeight = size * 1.4; Fill(t, text); return t;
    }

    public void Fill(TextBlock t, string text)
    {
        t.Inlines.Clear();
        foreach (Links.Part part in Links.Read(text, Here))
        {
            object goes = part.Goes; if (goes == null) { t.Inlines.Add(new Run(part.Text)); continue; }
            Hyperlink link = new Hyperlink(new Run(part.Text)) { FontWeight = FontWeights.Bold, Cursor = Cursors.Hand, Tag = goes }; Item i = goes as Item;
            if (i != null) link.Foreground = Rarity(i); else link.Foreground = (Brush)Window.FindResource(Shade(goes));
            // a faint line says it can be clicked, a full one that you're on it
            link.TextDecorations = Line(link.Foreground, .45); link.MouseEnter += delegate { link.TextDecorations = Line(link.Foreground, 1); }; link.MouseLeave += delegate { link.TextDecorations = Line(link.Foreground, .45); };
            link.ToolTip = i != null ? Tip(i) : Tip(goes); link.Click += delegate { Open(goes); }; t.Inlines.Add(link);
        }
    }
    static TextDecorationCollection Line(Brush b, double alpha) { b = b.CloneCurrentValue(); b.Opacity = alpha; TextDecoration d = new TextDecoration(TextDecorationLocation.Underline, new Pen(b, 1), 1, TextDecorationUnit.Pixel, TextDecorationUnit.Pixel); return new TextDecorationCollection(new[] { d }); }
    public void Open(object o) { if (o is Item) OpenItem((Item)o); else if (o is Boss) OpenBoss((Boss)o); else if (o is Biome) OpenBiome((Biome)o); else if (o is Mob) OpenMob((Mob)o); else if (o is Person) OpenPerson((Person)o); else if (o is Affair) OpenAffair((Affair)o); }
    static string Shade(object o) { return o is Boss ? "Gold" : o is Biome ? "Place" : o is Person ? "Folk" : o is Affair ? "Occasion" : "Beast"; }

    // The picture that stands for something, small.
    public ImageSource Look(object o)
    {
        Boss boss = o as Boss; Mob m = o as Mob; Person who = o as Person; Affair a = o as Affair; Biome b = o as Biome; if (m != null && m.Boss != null) boss = m.Boss;
        if (boss != null) { ImageSource face = (m != null ? Pictures.Head(m.Main.Head) : null) ?? (m != null ? Pictures.Npc(m.Main) : null) ?? boss.Npcs.Where(Wiki.Npcs.ContainsKey).Select(n => Pictures.Head(Wiki.Npcs[n].Head)).FirstOrDefault(i => i != null); return face ?? (boss.Icon != null ? Pictures.Item(boss.Icon.Id) : null); }
        return m != null ? Pictures.Npc(m.Main) : who != null ? Pictures.Face(who.Npc.Face) ?? Pictures.Npc(who.Npc) : a != null ? Pictures.Item(a.Icon.Id) : b != null ? Pictures.Painting(b.Map) : null;
    }
    static string About(object o)
    {
        Boss boss = o as Boss; Mob m = o as Mob; Person who = o as Person; Affair a = o as Affair; Biome b = o as Biome;
        return boss != null ? "Boss, " + char.ToLower(boss.Stage[0]) + boss.Stage.Substring(1) : b != null ? b.About : who != null ? who.Role : a != null ? a.About : m.What + (m.Hardmode ? ", Hardmode" : "") + (m.Where == "" ? "" : ". " + m.Where) + ".\n" + m.Main.Life[0] + " health, " + m.Main.Damage[0] + " damage";
    }

    // A button with the picture and name of anything that has a page.
    public Button Door(object goes, string note = null)
    {
        StackPanel p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 5, 14, 5) }; ImageSource art = Look(goes); if (art != null) { Image im = Picture(art, goes is Biome ? 58 : 38, 34); im.Margin = new Thickness(0, 0, 10, 0); p.Children.Add(im); }
        StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(Words(goes.ToString(), 14, Shade(goes), true)); if (note != null) words.Children.Add(Words(note, 12, "Muted")); p.Children.Add(words);
        Button go = new Button { Style = (Style)Window.FindResource("Slot"), Content = p, Margin = new Thickness(0, 0, 6, 6), ToolTip = Tip(goes) }; AutomationProperties.SetName(go, goes + (note == null ? "" : ", " + note)); go.Click += delegate { Open(goes); }; return go;
    }

    ToolTip Tip(object goes)
    {
        ToolTip tip = new ToolTip(); tip.Opened += delegate
        {
            if (tip.Content != null) return; StackPanel p = new StackPanel(); Biome place = goes as Biome;
            if (place != null) { ImageSource art = Pictures.Painting(place.Map); if (art != null) { Image im = Picture(art, 230, 130); im.StretchDirection = StretchDirection.Both; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor); im.Margin = new Thickness(0, 0, 0, 6); p.Children.Add(im); } }
            else { Image im = Picture(Look(goes), 90, 70); im.HorizontalAlignment = HorizontalAlignment.Left; im.Margin = new Thickness(0, 0, 0, 6); if (im.Source != null) { im.Width = Math.Min(90, im.Source.Width); im.Height = Math.Min(70, im.Source.Height); p.Children.Add(im); } }
            p.Children.Add(Words(goes.ToString(), 15, Shade(goes), true)); p.Children.Add(Words(About(goes), 13)); p.MaxWidth = 250; tip.Content = p;
        }; return tip;
    }

    public static Image Picture(ImageSource source, double w, double h)
    {
        Image i = new Image { Source = source, Width = w, Height = h, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
        RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
        return i;
    }

    // The game's own name colours, the two darkest lightened to stay readable here.
    static readonly Dictionary<int, SolidColorBrush> rarities = new Dictionary<int, uint>
    {
        { -13, 0xFFB04A }, { -12, 0x8CF0E0 }, { -11, 0xFFAF00 }, { -1, 0xB9B9C4 }, { 0, 0xFFFFFF }, { 1, 0xA9A9FF }, { 2, 0x96FF96 }, { 3, 0xFFC896 }, { 4, 0xFF9696 }, { 5, 0xFF96FF },
        { 6, 0xD2A0FF }, { 7, 0x96FF0A }, { 8, 0xFFFF0A }, { 9, 0x4FD6FF }, { 10, 0xFF94B0 }, { 11, 0xDAA4FF },
    }.ToDictionary(p => p.Key, p => Frozen(p.Value));
    public static IEnumerable<Color> NameColours { get { return rarities.Values.Select(b => b.Color); } }
    static SolidColorBrush Frozen(uint c) { SolidColorBrush b = new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c)); b.Freeze(); return b; }
    public static Brush Rarity(Item i) { SolidColorBrush b; return rarities.TryGetValue(i.Rare, out b) ? b : rarities[0]; }

    public ToolTip Tip(Item i)
    {
        ToolTip tip = new ToolTip();
        tip.Opened += delegate // built when first needed
        {
            if (tip.Content != null) return;
            StackPanel p = new StackPanel(); TextBlock name = Words(i.Name, 15, null, true); name.Foreground = Rarity(i);
            p.Children.Add(name); p.Children.Add(Words(i.Kind, 12, "Muted"));
            string text = Text == null ? "" : Text.Tooltip(i);
            if (text != "") p.Children.Add(Words(text, 13));
            tip.Content = p;
        };
        return tip;
    }

    // An inventory-style square.
    public Button Slot(Item i, int count = 1, double size = 46, Func<Item> now = null) // now: what it shows at the moment, when that changes
    {
        Grid g = new Grid(); g.Children.Add(Picture(Pictures.Item(i.Id), size - 12, size - 12));
        if (count > 1) g.Children.Add(Count(count));
        Button b = new Button { Style = (Style)Window.FindResource("Slot"), Width = size, Height = size, Margin = new Thickness(0, 0, 6, 6), Content = g, ToolTip = Tip(i) };
        AutomationProperties.SetName(b, (count > 1 ? count + " " : "") + i.Name);
        b.Click += delegate { OpenItem(now == null ? i : now()); };
        return b;
    }

    TextBlock Count(int count)
    {
        TextBlock t = Words(count.ToString(), 13, null, true); t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Bottom; t.Margin = new Thickness(0, 0, 4, 1);
        t.Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 3, Opacity = 1, Color = Colors.Black };
        return t;
    }

    // Picture and name, with an optional number in front and note behind.
    public Button Chip(Item i, string count = null, string note = null, string label = null, Func<Item> now = null)
    {
        StackPanel p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 3, 10, 3) };
        p.Children.Add(Picture(Pictures.Item(i.Id), 30, 28));
        TextBlock name = Words(label ?? i.Name, 14); name.Foreground = Rarity(i); name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(8, 0, 0, 0);
        if (count != null) { TextBlock n = Words(count, 14, null, true); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(8, 0, 0, 0); name.Margin = new Thickness(5, 0, 0, 0); p.Children.Add(n); }
        p.Children.Add(name);
        if (note != null) { TextBlock t = Words(note, 12, "Muted"); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(8, 1, 0, 0); p.Children.Add(t); }
        Button b = new Button { Style = (Style)Window.FindResource("Slot"), Content = p, Margin = new Thickness(0, 0, 6, 6), ToolTip = Tip(i) };
        AutomationProperties.SetName(b, (count == null ? "" : count + " ") + (label ?? i.Name) + (note == null ? "" : ", " + note));
        b.Click += delegate { OpenItem(now == null ? i : now()); };
        return b;
    }

    // A chip that goes through everything that does the same job.
    public Button Chip(Need n)
    {
        if (n.Swaps == null) return Chip(n.Item, n.Count.ToString(), null, n.Any);
        Need shown = n.Swaps[0]; Button b = Chip(n.Item, n.Count.ToString(), null, n.Any, () => shown.Item); StackPanel p = (StackPanel)b.Content; Image pic = (Image)p.Children[0]; TextBlock count = (TextBlock)p.Children[1], name = (TextBlock)p.Children[2];
        if (n.Any == null) { name.Width = Math.Ceiling(n.Swaps.Max(s => { TextBlock t = Words(s.Item.Name, 14); t.FontFamily = Window.FontFamily; t.Measure(new Size(999, 99)); return t.DesiredSize.Width; })) + 1; } // so nothing beside it moves
        AutomationProperties.SetName(b, n.Count + " " + Swappable(n));
        Turns(b, n.Swaps.Count, at => { shown = n.Swaps[at]; pic.Source = Pictures.Item(shown.Item.Id); count.Text = shown.Count.ToString(); if (n.Any == null) { name.Text = shown.Item.Name; name.Foreground = Rarity(shown.Item); } b.ToolTip = Tip(shown.Item); }, pic, n.Any == null ? name : null); return b;
    }
    public static string Swappable(Need n) { return n.Any ?? string.Join(" or ", n.Swaps.Select(s => s.Item.Name).Distinct()); }

    // One clock for everything that takes turns, so that things belonging together change together. It waits while you point at one of them.
    System.Windows.Threading.DispatcherTimer turning; int turn; readonly HashSet<FrameworkElement> held = new HashSet<FrameworkElement>(); event Action Turned = delegate { };
    public void Turns(FrameworkElement on, int many, Action<int> show, params UIElement[] fade)
    {
        if (turning == null) { turning = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; turning.Tick += delegate { held.RemoveWhere(x => !x.IsMouseOver); if (held.Count == 0) { turn++; Turned(); } }; turning.Start(); }
        Action next = delegate { if (!on.IsVisible) return; show(turn % many); foreach (UIElement e in fade) if (e != null) e.BeginAnimation(UIElement.OpacityProperty, Tween(.15, 1, .22)); }; bool listening = false;
        on.Loaded += delegate { if (listening) return; listening = true; show(turn % many); Turned += next; }; on.Unloaded += delegate { listening = false; Turned -= next; held.Remove(on); }; on.MouseEnter += delegate { held.Add(on); }; on.MouseLeave += delegate { held.Remove(on); };
    }
    public void Turn() { turn++; Turned(); }

    public Button Link(string text, Action go)
    {
        Button b = new Button { Style = (Style)Window.FindResource("Link"), Content = text, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-4, 0, 0, 0) };
        b.Click += delegate { go(); }; return b;
    }

    public Button Quiet(string text, Action go)
    {
        Button b = new Button { Style = (Style)Window.FindResource("Quiet"), Content = text }; b.Click += delegate { go(); }; return b;
    }

    public TextBlock Heading(string text)
    {
        TextBlock t = Words(text, 18, null, true); t.Margin = new Thickness(0, 22, 0, 10); return t;
    }

    public Border Card(UIElement child)
    {
        Border b = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(14, 11, 14, 11), Child = child };
        b.SetResourceReference(Border.BackgroundProperty, "Inset"); return b;
    }

    // Gives a page the colours of its scene, and the ground of that scene as its backdrop.
    public void Dress(string page, string ground, Brush earth, int color)
    {
        FrameworkElement p = Get<FrameworkElement>(page); foreach (KeyValuePair<string, Color> c in Shades(color))
        {
            SolidColorBrush b = p.Resources[c.Key] as SolidColorBrush;
            if (b == null || b.IsFrozen) p.Resources[c.Key] = new SolidColorBrush(c.Value);
            else b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c.Value, TimeSpan.FromSeconds(SystemParameters.ClientAreaAnimation ? .3 : 0)));
        }
        Border g = Get<Border>(ground); g.Background = earth; g.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, .3));
    }

    // Never so light that a name or note on it gets hard to read; the tests measure this.
    public static Dictionary<string, Color> Shades(int c)
    {
        Func<Color, double, Color> cap = (x, most) => { while (.2126 * Math.Pow(x.R / 255.0, 2.2) + .7152 * Math.Pow(x.G / 255.0, 2.2) + .0722 * Math.Pow(x.B / 255.0, 2.2) > most) x = Color.FromArgb(x.A, (byte)(x.R * .97), (byte)(x.G * .97), (byte)(x.B * .97)); return x; };
        Func<int, double, byte, Color> mix = (to, f, a) => { Func<int, byte> one = s => (byte)((c >> s & 255) + ((to >> s & 255) - (c >> s & 255)) * f); return Color.FromArgb(a, one(16), one(8), one(0)); };
        return new Dictionary<string, Color> { { "Bed", cap(mix(0, 0, 255), .034) }, { "Panel", cap(mix(0, .1, 238), .027) }, { "Inset", cap(mix(0, .34, 255), .014) }, { "Raised", cap(mix(0xFFFFFF, .13, 255), .055) }, { "Hover", cap(mix(0xFFFFFF, .06, 255), .044) }, { "Line", mix(0xFFFFFF, .5, 255) }, { "Muted", mix(0xFFFFFF, .74, 255) } };
    }

    // ---- motion

    public static DoubleAnimation Tween(double from, double to, double seconds)
    {
        if (!SystemParameters.ClientAreaAnimation) seconds = 0; // follows Windows' "animation effects" setting
        return new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
    }

    // For new content the user asked for: fades in while sliding a little.
    public static void Arrive(FrameworkElement e, double dx, double dy)
    {
        e.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, .2));
        e.RenderTransform.BeginAnimation(TranslateTransform.XProperty, Tween(dx, 0, .24));
        e.RenderTransform.BeginAnimation(TranslateTransform.YProperty, Tween(dy, 0, .24));
    }

    public static void Unfold(FrameworkElement e, bool open)
    {
        if (!open) { e.Visibility = Visibility.Collapsed; return; }
        e.Visibility = Visibility.Visible; e.LayoutTransform = new ScaleTransform(1, 1);
        e.LayoutTransform.BeginAnimation(ScaleTransform.ScaleYProperty, Tween(0, 1, .18)); e.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, .22));
    }

    public static void Swap(bool first, FrameworkElement a, FrameworkElement b)
    {
        FrameworkElement show = first ? a : b, hide = first ? b : a;
        if (show.Visibility == Visibility.Visible && hide.Visibility != Visibility.Visible) return;
        hide.Visibility = Visibility.Collapsed; show.Visibility = Visibility.Visible;
        show.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, .18));
    }
}
