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
    public readonly Guide Guide;
    public Pictures Pictures = new Pictures(null);
    public GameText Text;                       // null until the installed game has been read
    public int[] Carried;                       // null when not in a world
    public Action<Item> OpenItem = delegate { };
    public Action<Boss> OpenBoss = delegate { };
    public event Action Refreshed = delegate { }; // pictures and descriptions have arrived
    bool looking;

    public Hub() { Guide = new Guide(Wiki); }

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

    // {Item} becomes a link to that item's page.
    public TextBlock Rich(string text, double size = 14, string key = null)
    {
        TextBlock t = Words("", size, key); t.LineHeight = size * 1.4;
        foreach (string part in Regex.Split(text, "(\\{.+?\\})"))
        {
            Item i = part.StartsWith("{") ? Wiki.Find(part.Trim('{', '}')) : null;
            if (i == null) { t.Inlines.Add(new Run(part)); continue; }
            Hyperlink link = new Hyperlink(new Run(i.Name)) { TextDecorations = null, FontWeight = FontWeights.Bold, Foreground = Rarity(i), Cursor = Cursors.Hand };
            link.MouseEnter += delegate { link.TextDecorations = System.Windows.TextDecorations.Underline; };
            link.MouseLeave += delegate { link.TextDecorations = null; };
            link.Click += delegate { OpenItem(i); };
            link.ToolTipOpening += delegate { };
            t.Inlines.Add(link);
        }
        return t;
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

    ToolTip Tip(Item i)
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
    public Button Slot(Item i, int count = 1, double size = 46)
    {
        Grid g = new Grid(); g.Children.Add(Picture(Pictures.Item(i.Id), size - 12, size - 12));
        if (count > 1) g.Children.Add(Count(count));
        Button b = new Button { Style = (Style)Window.FindResource("Slot"), Width = size, Height = size, Margin = new Thickness(0, 0, 6, 6), Content = g, ToolTip = Tip(i) };
        AutomationProperties.SetName(b, (count > 1 ? count + " " : "") + i.Name);
        b.Click += delegate { OpenItem(i); };
        return b;
    }

    TextBlock Count(int count)
    {
        TextBlock t = Words(count.ToString(), 13, null, true); t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Bottom; t.Margin = new Thickness(0, 0, 4, 1);
        t.Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 3, Opacity = 1, Color = Colors.Black };
        return t;
    }

    // Picture and name, with an optional number in front and note behind.
    public Button Chip(Item i, string count = null, string note = null, string label = null)
    {
        StackPanel p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 3, 10, 3) };
        p.Children.Add(Picture(Pictures.Item(i.Id), 30, 28));
        TextBlock name = Words(label ?? i.Name, 14); name.Foreground = Rarity(i); name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(8, 0, 0, 0);
        if (count != null) { TextBlock n = Words(count, 14, null, true); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(8, 0, 0, 0); name.Margin = new Thickness(5, 0, 0, 0); p.Children.Add(n); }
        p.Children.Add(name);
        if (note != null) { TextBlock t = Words(note, 12, "Muted"); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(8, 1, 0, 0); p.Children.Add(t); }
        Button b = new Button { Style = (Style)Window.FindResource("Slot"), Content = p, Margin = new Thickness(0, 0, 6, 6), ToolTip = Tip(i) };
        AutomationProperties.SetName(b, (count == null ? "" : count + " ") + (label ?? i.Name) + (note == null ? "" : ", " + note));
        b.Click += delegate { OpenItem(i); };
        return b;
    }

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
