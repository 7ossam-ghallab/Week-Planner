using System.Globalization;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
namespace WeekPlanner;

static class Ui
{
    public const string Stopwatch = "\uE916", Bell = "\uEA8F", Pause = "\uE769", Play = "\uE768", Stop = "\uE71A", Check = "\uE73E", Calendar = "\uE787", Up = "\uE70E", Down = "\uE70D", Note = "\uE70F", Clock = "\uE823";
    public static bool Light => AppSettings.Get("theme", "dark") == "light";
    public static bool Space => AppSettings.Get("theme", "dark") == "space";
    // The "radius" setting (0-24) drives every box: notifications, the top island and their inner controls
    public static double R => Math.Clamp(AppSettings.Get("radius", 10.0), 0, 24);
    public static double Inner => Math.Round(R * 0.7);
    static string Rad(double v) => Math.Round(v).ToString(CultureInfo.InvariantCulture);

    public static SolidColorBrush Hex(string h) => (SolidColorBrush)new BrushConverter().ConvertFromString(h)!;
    static Color C(string h) => (Color)ColorConverter.ConvertFromString(h);
    // surfaces are the base colour tinted with the accent, the same recipe the web UI uses
    static Color Mix(Color accent, double pct, Color back) => Color.FromRgb((byte)Math.Round(accent.R * pct + back.R * (1 - pct)), (byte)Math.Round(accent.G * pct + back.G * (1 - pct)), (byte)Math.Round(accent.B * pct + back.B * (1 - pct)));
    public static string AccentHex { get { var a = AppSettings.Get("accent", "auto"); return a == "auto" ? (Light ? "#376FE8" : "#6D9BFF") : a; } }
    public static Color AccentC => C(AccentHex);
    public static SolidColorBrush Accent => new(AccentC);
    // In Space the native surfaces stay solid near-black (like the web theme), so alerts,
    // alarms and the island match the starfield instead of the blue-tinted dark surfaces.
    public static SolidColorBrush Panel => Space ? new SolidColorBrush(Color.FromArgb(255, 5, 5, 9)) : new(Mix(AccentC, Light ? 0 : .08, C(Light ? "#FFFFFF" : "#131921")));
    public static SolidColorBrush Soft => Space ? new SolidColorBrush(Color.FromArgb(255, 12, 12, 18)) : new(Mix(AccentC, Light ? .06 : .13, C(Light ? "#F7F9FC" : "#18202A")));
    public static SolidColorBrush Edge => Space ? new SolidColorBrush(Color.FromArgb(255, 32, 32, 42)) : new(Mix(AccentC, Light ? .14 : .17, C(Light ? "#DDE3EC" : "#262E39")));
    public static SolidColorBrush Fg => Hex(Light ? "#17202E" : "#EEF2F8");
    public static SolidColorBrush Dim => Space ? Hex("#9A9AA6") : new(Mix(AccentC, Light ? .12 : .14, C(Light ? "#667389" : "#9AA5B5")));
    // readable text colour on top of a coloured background
    public static SolidColorBrush On(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 168 ? Hex("#10141A") : Hex("#FFFFFF");
    // Seeded type names are stored in Arabic; show them in the app's language, like the web UI does.
    public static string TypeName(string name) => AppSettings.Lang() == "en" ? name switch { "دراسة" => "Study", "شغل" => "Work", "رياضة" => "Exercise", "راحة" => "Rest", _ => name } : name;

    const string Ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
    public static Style ButtonStyle => (Style)XamlReader.Parse($"<Style {Ns} TargetType='Button'><Setter Property='Cursor' Value='Hand'/><Setter Property='BorderBrush' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='b' Background='{{TemplateBinding Background}}' BorderBrush='{{TemplateBinding BorderBrush}}' BorderThickness='{{TemplateBinding BorderThickness}}' CornerRadius='{Rad(Inner)}' Padding='{{TemplateBinding Padding}}'><ContentPresenter HorizontalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.78'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.3'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
    public static Style BoxStyle => (Style)XamlReader.Parse($"<Style {Ns} TargetType='TextBox'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border Background='{{TemplateBinding Background}}' CornerRadius='{Rad(Inner)}' Padding='10,8'><ScrollViewer x:Name='PART_ContentHost'/></Border></ControlTemplate></Setter.Value></Setter></Style>");
    static string ArgbHex(Color c, byte a) => $"#{a:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
    // Slim rounded scrollbar used by the dedicated note window (reader + quick editor).
    public static Style ScrollBarStyle
    {
        get
        {
            string thumb = ArgbHex(Dim.Color, 0x80), hover = ArgbHex(AccentC, 0xCC), press = ArgbHex(AccentC, 0xFF);
            var xaml = $$"""
<Style {{Ns}} TargetType='ScrollBar'>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Width' Value='10'/>
  <Setter Property='MinWidth' Value='10'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent'>
          <Track x:Name='PART_Track' Orientation='{TemplateBinding Orientation}' IsDirectionReversed='True'>
            <Track.DecreaseRepeatButton>
              <RepeatButton x:Name='dec' Command='{x:Static ScrollBar.PageUpCommand}' Opacity='0' Focusable='False' IsTabStop='False'/>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton x:Name='inc' Command='{x:Static ScrollBar.PageDownCommand}' Opacity='0' Focusable='False' IsTabStop='False'/>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border x:Name='tb' Background='{{thumb}}' CornerRadius='5' Margin='2'/>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='tb' Property='Background' Value='{{hover}}'/></Trigger>
                      <Trigger Property='IsDragging' Value='True'><Setter TargetName='tb' Property='Background' Value='{{press}}'/></Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='Orientation' Value='Horizontal'>
            <Setter TargetName='PART_Track' Property='IsDirectionReversed' Value='False'/>
            <Setter TargetName='dec' Property='Command' Value='{x:Static ScrollBar.PageLeftCommand}'/>
            <Setter TargetName='inc' Property='Command' Value='{x:Static ScrollBar.PageRightCommand}'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
  <Style.Triggers>
    <Trigger Property='Orientation' Value='Horizontal'>
      <Setter Property='Width' Value='Auto'/>
      <Setter Property='MinWidth' Value='0'/>
      <Setter Property='Height' Value='10'/>
      <Setter Property='MinHeight' Value='10'/>
    </Trigger>
    <Trigger Property='Orientation' Value='Vertical'>
      <Setter Property='Height' Value='Auto'/>
      <Setter Property='MinHeight' Value='0'/>
    </Trigger>
  </Style.Triggers>
</Style>
""";
            return (Style)XamlReader.Parse(xaml);
        }
    }
    public static TextBlock Text(string s, double size, Brush fg, bool bold = false) => new() { Text = s, FontSize = size, Foreground = fg, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
    public static TextBlock Icon(string g, double size, Brush fg) => new() { Text = g, FontSize = size, Foreground = fg, FontFamily = new FontFamily("Segoe MDL2 Assets"), VerticalAlignment = VerticalAlignment.Center };
    // A sheet-of-paper icon drawn as vector paths (folded corner + text lines), for notes.
    public static FrameworkElement PaperIcon(Brush fg, double size = 11)
    {
        var geo = Geometry.Parse("M5 3 L14 3 L19 8 L19 21 L5 21 Z M14 3 L14 8 L19 8 M9 13 L15 13 M9 17 L13 17");
        var path = new Path { Data = geo, Width = 24, Height = 24, Stroke = fg, StrokeThickness = 2, Fill = null,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
        return new Viewbox { Width = size, Height = size, Stretch = Stretch.Uniform, Child = path, VerticalAlignment = VerticalAlignment.Center };
    }
    static (Brush fg, Brush back, System.Windows.Media.Effects.Effect? fx, Brush edge, double edgeW) PrimaryLook(string? bg)
    {
        Brush fg = Fg, back = Soft, edge = Brushes.Transparent; double edgeW = 0;
        System.Windows.Media.Effects.Effect? fx = null;
        if (bg != null)
        {
            // Primary button: exactly the timer page's "Start" button (the web UI's .pri) —
            // 135° gradient accent 90%+white -> accent 80%+black, 1px border (transparent,
            // or #3D3D48 in Space where the primary colour is black), shadow 0 5px 18px accent 38%.
            var c = Space ? Colors.Black : C(bg);
            fg = On(c);
            back = new LinearGradientBrush(Mix(Colors.White, .10, c), Mix(Colors.Black, .20, c), new Point(0, 0), new Point(1, 1));
            fx = new System.Windows.Media.Effects.DropShadowEffect { Color = c, BlurRadius = 18, ShadowDepth = 5, Direction = 270, Opacity = 0.38 };
            edge = Space ? Hex("#3D3D48") : Brushes.Transparent; edgeW = 1;
        }
        return (fg, back, fx, edge, edgeW);
    }
    static Button BtnCore(UIElement icon, string text, Action a, Brush fg, Brush back, System.Windows.Media.Effects.Effect? fx, Brush edge, double edgeW, bool primary)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        p.Children.Add(icon);
        var label = Text(text, 13, fg, true); label.Margin = new Thickness(7, 0, 7, 0); p.Children.Add(label);
        if (primary) label.FontWeight = FontWeights.Bold; // .pri is font-weight 750
        var b = new Button { Content = p, Style = ButtonStyle, Padding = new Thickness(13, 8, 13, 8), Margin = new Thickness(3), Background = back, Effect = fx, BorderBrush = edge, BorderThickness = new Thickness(edgeW) };
        if (primary)
        {
            // web button hover lift: translateY(-1px)
            var tr = new TranslateTransform(); b.RenderTransform = tr;
            b.MouseEnter += (_, _) => tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-1, TimeSpan.FromMilliseconds(160)));
            b.MouseLeave += (_, _) => tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)));
        }
        b.Click += (_, _) => a(); return b;
    }
    public static Button Btn(string glyph, string text, Action a, string? bg = null)
    {
        var l = PrimaryLook(bg);
        return BtnCore(Icon(glyph, 12, l.fg), text, a, l.fg, l.back, l.fx, l.edge, l.edgeW, bg != null);
    }
    public static Button Btn(UIElement icon, string text, Action a, string? bg = null)
    {
        var l = PrimaryLook(bg);
        return BtnCore(icon, text, a, l.fg, l.back, l.fx, l.edge, l.edgeW, bg != null);
    }
    static Button GlowCore(UIElement icon, string text, Action a)
    {
        Brush fg = Hex("#10141A");
        Brush back = new LinearGradientBrush(Colors.White, Color.FromRgb(220, 230, 245), new Point(0, 0), new Point(1, 1));
        var glow = Light
            ? new System.Windows.Media.Effects.DropShadowEffect { Color = AccentC, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.45 }
            : new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.White, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.5 };
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        p.Children.Add(icon);
        var label = Text(text, 13, fg, true); label.Margin = new Thickness(7, 0, 7, 0); p.Children.Add(label);
        var b = new Button { Content = p, Style = ButtonStyle, Padding = new Thickness(13, 8, 13, 8), Margin = new Thickness(3), Background = back, Effect = glow };
        b.Click += (_, _) => a(); return b;
    }
    // Secondary button with a white, glowing background (the island's alternate style).
    public static Button GlowBtn(string glyph, string text, Action a) => GlowCore(Icon(glyph, 12, Hex("#10141A")), text, a);
    public static Button GlowBtn(UIElement icon, string text, Action a) => GlowCore(icon, text, a);
    public static Button IconBtn(string glyph, Action a)
    {
        var b = new Button { Content = Icon(glyph, 12, Fg), Style = ButtonStyle, Background = Brushes.Transparent, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(1) };
        b.Click += (_, _) => a(); return b;
    }
    // flat card used inside the island: no border, no stripe
    public static Border Card(UIElement child) => new() { Child = child, Background = Soft, CornerRadius = new CornerRadius(Math.Round(R * 0.8)), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8) };
    // A labelled island section: a full-width category header in the border colour,
    // flush with the card's edges, followed by the section content.
    public static Border Section(string title, SolidColorBrush color, UIElement child, bool rtl = false)
    {
        double r = R, inner = Math.Max(0, r - 1.5);
        var head = new Border
        {
            Background = color,
            CornerRadius = new CornerRadius(inner, inner, 0, 0),
            Padding = new Thickness(12, 4, 12, 5),
            Child = Text(title, 11, On(color.Color), true)
        };
        var body = new Border { Padding = new Thickness(14, 10, 14, 10), Child = child };
        var stack = new StackPanel();
        stack.Children.Add(head);
        stack.Children.Add(body);
        return new Border
        {
            Background = Soft,
            BorderBrush = color,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(r),
            Child = stack,
            Margin = new Thickness(0, 0, 0, 12)
        };
    }
    public static ProgressBar Bar(double value, Brush fill) => new() { Maximum = 1, Value = value, Height = 4, Margin = new Thickness(0, 8, 0, 0), Foreground = fill, Background = Hex("#33808080"), BorderThickness = new Thickness(0) };

    // Notification box: a normal bordered box plus a coloured strip (the "::before") on the leading edge.
    // The strip's outer corners use the box radius; its inner corners stay square.
    public static Border NotifyBox(UIElement content, Brush stripe, bool rtl = false)
    {
        double r = R;
        // the colour strip always sits on the leading edge (left in LTR, right in RTL)
        var bar = new Border { Width = 6, Background = stripe,
            CornerRadius = rtl ? new CornerRadius(0, r, r, 0) : new CornerRadius(r, 0, 0, r),
            Margin = rtl ? new Thickness(0, -1, -1, -1) : new Thickness(-1, -1, 0, -1) };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(bar, rtl ? 1 : 0);
        Grid.SetColumn(content, rtl ? 0 : 1);
        grid.Children.Add(bar); grid.Children.Add(content);
        return new Border { CornerRadius = new CornerRadius(r), Background = Panel, BorderBrush = Edge, BorderThickness = new Thickness(1), Child = grid,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 5, Direction = 270, Opacity = 0.32 } };
    }
}

public static class Toasts
{
    public static void Show(string head, string body, string bg = "#30A46C", string fg = "#FFFFFF", int seconds = 0)
    {
        Alerts.Notify(head, body, bg, fg, seconds);
        if (AppSettings.Get("sound", true)) System.Media.SystemSounds.Asterisk.Play();
        if (seconds == 0) Alerts.Balloon?.Invoke(head, body == "" ? head : body);
    }
}

// One Dynamic Island configuration: where it sits, what it looks like, and which
// features (sections, notes, timer, action buttons) it shows. Settings can hold many.
public sealed class IslandProfile
{
    public string Id = "", Name = "", Pos = "center", Shape = "round";
    public double Width = 440, HandleSize = 64, Delay = 2, ShowAfter = 1;
    public bool Handle = true, Now = true, Next = true, Notes = true, Timer = true, Reminders = true;
    public bool BtnTimer = true, BtnReminder = true, BtnFast = true, BtnNote = true;
    public bool AnyButton => BtnTimer || BtnReminder || BtnFast || BtnNote;
}

// Parses the "islands" setting; older settings without it fall back to a single island
// built from the legacy flat island keys, so existing setups keep working unchanged.
static class IslandProfiles
{
    static string sig = "";
    static List<IslandProfile> cache = new();
    public static List<IslandProfile> All()
    {
        var root = AppSettings.Load();
        var raw = root.GetRawText();
        if (raw == sig) return cache;
        sig = raw;
        var list = new List<IslandProfile>();
        if (root.TryGetProperty("islands", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            int i = 0;
            foreach (var e in arr.EnumerateArray()) list.Add(Parse(e, i++));
        }
        if (list.Count == 0) list.Add(Legacy(root));
        cache = list;
        return cache;
    }
    static string Str(JsonElement e, string k, string d) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? d : d;
    static double Num(JsonElement e, string k, double d) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : d;
    static bool Flag(JsonElement e, string k, bool d) => e.TryGetProperty(k, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : d;
    static IslandProfile Parse(JsonElement e, int i)
    {
        var p = new IslandProfile();
        p.Id = Str(e, "id", "i" + i); p.Name = Str(e, "name", "");
        p.Pos = Str(e, "pos", "center") is "left" or "right" ? Str(e, "pos", "center") : "center";
        p.Shape = Str(e, "shape", "round") is "pill" or "notch" ? Str(e, "shape", "round") : "round";
        p.Width = Math.Clamp(Num(e, "width", 440), 200, 900);
        p.HandleSize = Math.Clamp(Num(e, "handleSize", 64), 24, 160);
        p.Delay = Math.Clamp(Num(e, "delay", 2), 0, 30);
        p.ShowAfter = Math.Clamp(Num(e, "showAfter", 1), 0, 10);
        p.Handle = Flag(e, "handle", true); p.Now = Flag(e, "now", true); p.Next = Flag(e, "next", true);
        p.Notes = Flag(e, "notes", true); p.Timer = Flag(e, "timer", true); p.Reminders = Flag(e, "reminders", true);
        p.BtnTimer = Flag(e, "btnTimer", true); p.BtnReminder = Flag(e, "btnReminder", true);
        p.BtnFast = Flag(e, "btnFast", true); p.BtnNote = Flag(e, "btnNote", true);
        return p;
    }
    static IslandProfile Legacy(JsonElement r)
    {
        bool actions = Flag(r, "islandActions", true);
        return new IslandProfile {
            Id = "default",
            Pos = Str(r, "islandPos", "center") is "left" or "right" ? Str(r, "islandPos", "center") : "center",
            Shape = Str(r, "islandShape", "round") is "pill" or "notch" ? Str(r, "islandShape", "round") : "round",
            Width = Math.Clamp(Num(r, "islandWidth", 440), 200, 900),
            Handle = Flag(r, "islandHandle", true),
            HandleSize = Math.Clamp(Num(r, "islandHandleSize", 64), 24, 160),
            Delay = Math.Clamp(Num(r, "islandDelay", 2), 0, 30),
            ShowAfter = Math.Clamp(Num(r, "islandShowAfter", 1), 0, 10),
            Now = Flag(r, "islandNow", true), Next = Flag(r, "islandNext", true),
            Notes = Flag(r, "islandNotes", true), Timer = Flag(r, "islandTimer", true),
            Reminders = Flag(r, "islandReminders", true),
            BtnTimer = actions, BtnReminder = actions, BtnFast = actions, BtnNote = actions,
        };
    }
}

// Drops from the top edge when the mouse rests on it; hides after a configurable delay.
// Where it appears, its shape, width and content all come from settings (the "Top island" settings tab).
public class TopPopup : Window
{
    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PT p);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RC r);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

    readonly StackPanel info = new(), remindersBox = new(), notesBox = new(), timerBox = new(), form = new();
    readonly UniformGrid actions = new() { Columns = 4 };
    readonly Border root;
    readonly TranslateTransform slide = new();
    TextBlock? clock; ProgressBar? bar;
    DateTime? left; DateTime drawn;
    // Always read the current language live, so a language switch is reflected immediately.
    bool Ar => AppSettings.Lang() == "ar";
    string builtKey = "";
    IslandProfile active = new();
    readonly Dictionary<string, IslandHandle> handles = new();
    string? hoverId; DateTime hoverSince;
    bool hiding, overlayOpen; int hideGen;

    public TopPopup()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; Width = 440; SizeToContent = SizeToContent.Height;
        FontFamily = new FontFamily("Segoe UI");
        var all = new StackPanel();
        all.Children.Add(info); all.Children.Add(remindersBox); all.Children.Add(notesBox); all.Children.Add(timerBox); all.Children.Add(actions); all.Children.Add(form);
        root = new Border { BorderThickness = new Thickness(0), Padding = new Thickness(16), Margin = new Thickness(18, 12, 18, 22), Child = all, RenderTransform = slide,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Direction = 270, Opacity = 0.45 } };
        Content = root;
        TimeService.Changed += () => { if (IsVisible) Refresh(); };
        NotesService.Changed += () => { if (IsVisible) Refresh(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) SyncLang(); };
        // swipe up on the island = quick note
        IsManipulationEnabled = true;
        ManipulationDelta += (_, e) => { if (e.DeltaManipulation.Translation.Y < -16 && IsVisible && Keyboard.FocusedElement is not TextBox) NoteForm(); };
        PreviewMouseWheel += (_, e) => { if (e.Delta > 0 && IsVisible && Keyboard.FocusedElement is not TextBox) { NoteForm(); e.Handled = true; } };
        active = IslandProfiles.All()[0];
        var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        poll.Tick += (_, _) => Poll(); poll.Start();
    }

    static double PlaceLeftFor(IslandProfile p, double w)
    {
        double sw = SystemParameters.PrimaryScreenWidth;
        return p.Pos switch { "left" => 6, "right" => sw - w - 6, _ => (sw - w) / 2 };
    }
    static bool HasIslandContent(IslandProfile p) => p.Now || p.Next || p.AnyButton
        || (p.Timer && TimeService.Active() != null)
        || (p.Reminders && HasReminders())
        || (p.Notes && NotesService.HasIslandNotes());
    static bool HasReminders() { using var db = new AppDb(); long now = TimeService.Now; return db.Reminders.Any(r => r.Status == "Pending" && r.DueAt >= now); }
    IslandProfile? ProfileById(string id) => IslandProfiles.All().FirstOrDefault(x => x.Id == id);

    // Rebuilds language-dependent island chrome (the active island's action buttons and any
    // open form) whenever the language or the active island's buttons change.
    void SyncLang()
    {
        var all = IslandProfiles.All();
        active = all.FirstOrDefault(x => x.Id == active.Id) ?? all[0];
        var p = active;
        var key = AppSettings.Lang() + "|" + p.Id + "|" + p.BtnTimer + p.BtnReminder + p.BtnFast + p.BtnNote;
        if (key == builtKey) return;
        builtKey = key;
        form.Children.Clear();
        actions.Children.Clear();
        if (p.BtnTimer) actions.Children.Add(Ui.Btn(Ui.Stopwatch, Ar ? "تايمر" : "Timer", TimerForm, Ui.AccentHex));
        if (p.BtnReminder) actions.Children.Add(Ui.GlowBtn(Ui.Bell, Ar ? "تذكير" : "Reminder", ReminderForm));
        if (p.BtnFast) actions.Children.Add(Ui.Btn("\uE945", Ar ? "سريع" : "Fast", FastForm, Ui.AccentHex));
        if (p.BtnNote) actions.Children.Add(Ui.GlowBtn(Ui.PaperIcon(Ui.Hex("#10141A"), 12), Ar ? "ملاحظة" : "Note", NoteForm));
        // With 3-4 buttons a single row makes the labels too narrow and clips them,
        // so those lay out on two rows (2 columns). One/two buttons stay in one row.
        int count = Math.Max(1, actions.Children.Count);
        actions.Columns = count > 2 ? 2 : count;
    }

    void ShowIsland()
    {
        // Only the open island's own handle pill disappears; the other islands' pills stay.
        if (handles.TryGetValue(active.Id, out var h)) h.Place(0, 0, 0, false);
        Width = active.Width; Left = PlaceLeftFor(active, Width); Top = 0; Show();
        PlayEntrance();
    }

    // The normal entrance animation: slide down from the top edge while fading in.
    void PlayEntrance()
    {
        hiding = false; hideGen++;
        slide.Y = -90; root.Opacity = 0;
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase() });
        root.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase() });
    }

    // Disappear animation: slide up + fade out, then hide for real. Instant when animate is false.
    void HideIsland(bool animate = true)
    {
        if (!IsVisible || hiding) return;
        if (!animate)
        {
            hideGen++;
            slide.BeginAnimation(TranslateTransform.YProperty, null); slide.Y = 0;
            root.BeginAnimation(OpacityProperty, null); root.Opacity = 1;
            Hide();
            return;
        }
        hiding = true;
        var gen = ++hideGen;
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-90, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        var done = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        done.Tick += (_, _) =>
        {
            done.Stop();
            if (gen != hideGen) return;
            hiding = false;
            Hide();
            slide.BeginAnimation(TranslateTransform.YProperty, null); slide.Y = 0;
            root.BeginAnimation(OpacityProperty, null); root.Opacity = 1;
        };
        done.Start();
    }

    void CancelHide()
    {
        if (!hiding) return;
        hiding = false; hideGen++;
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120)) { EasingFunction = new CubicEase() });
        root.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)) { EasingFunction = new CubicEase() });
    }


    // used by the "Preview" buttons in settings (optionally for a specific island)
    public void Preview(string? id = null)
    {
        if (!string.IsNullOrEmpty(id)) { var p = ProfileById(id); if (p != null) { active = p; builtKey = ""; } }
        if (IsVisible) { Refresh(); Left = PlaceLeftFor(active, Width); left = DateTime.Now; PlayEntrance(); return; }
        form.Children.Clear(); Refresh(); left = DateTime.Now; hoverId = null; ShowIsland();
    }

    void Poll()
    {
        if (overlayOpen || NoteViewerWindow.AnyOpen)
        {
            if (IsVisible) HideIsland(animate: false);
            foreach (var h in handles.Values) h.Place(0, 0, 0, false);
            return;
        }
        GetCursorPos(out var m);
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        double k = screen.Width / SystemParameters.PrimaryScreenWidth;
        bool busy = SHQueryUserNotificationState(out var st) == 0 && st is 2 or 3 or 4;
        bool popupOn = AppSettings.Get("popupOn", true);
        var now = DateTime.Now;
        var profiles = IslandProfiles.All();
        active = profiles.FirstOrDefault(x => x.Id == active.Id) ?? profiles[0];

        // Keep one handle pill per island, synced with the configured profiles.
        foreach (var id in handles.Keys.Where(id => profiles.All(p => p.Id != id)).ToList()) { handles[id].Close(); handles.Remove(id); }
        foreach (var p in profiles) if (!handles.ContainsKey(p.Id)) handles[p.Id] = new IslandHandle();

        IslandProfile? hovered = null;
        foreach (var p in profiles)
        {
            double w = p.Width, l = PlaceLeftFor(p, w);
            double hw = Math.Clamp(p.HandleSize, 24, 160), hh = Math.Max(6, hw * 0.09), hl = l + (w - hw) / 2;
            // The pills stay on top of every app whenever enabled; only the dropdown is
            // suppressed while the system reports a busy/fullscreen state.
            handles[p.Id].Place(hl, hw, hh, popupOn && p.Handle && (!IsVisible || p.Id != active.Id));
            bool zone = popupOn && !busy && (
                (p.Handle && m.X >= screen.Left + (hl - 10) * k && m.X <= screen.Left + (hl + hw + 10) * k && m.Y <= screen.Top + Math.Max(12, hh + 8) * k)
                || (m.Y <= screen.Top + 1 && m.X >= screen.Left + l * k && m.X <= screen.Left + (l + w) * k));
            if (zone && hovered == null) hovered = p;
        }
        if (hovered?.Id != hoverId) { hoverId = hovered?.Id; hoverSince = now; }

        if (!IsVisible)
        {
            if (hovered == null || busy || GetAsyncKeyState(1) < 0 || !popupOn) return;
            if ((now - hoverSince).TotalSeconds < hovered.ShowAfter) return;
            if (!HasIslandContent(hovered)) return;
            active = hovered; builtKey = "";
            form.Children.Clear(); Refresh(); left = null;
            ShowIsland();
            return;
        }
        GetWindowRect(new System.Windows.Interop.WindowInteropHelper(this).Handle, out var r);
        bool overWin = m.X >= r.L && m.X <= r.R && m.Y >= r.T && m.Y <= r.B;
        // Hovering another island's spot for a moment swaps to that island (one at a time).
        if (!overWin && hovered != null && hovered.Id != active.Id && (now - hoverSince).TotalSeconds >= hovered.ShowAfter && HasIslandContent(hovered))
        {
            // Previous island disappears immediately (no exit animation mid-jump); the new
            // one plays its normal entrance animation at its own position.
            active = hovered; builtKey = "";
            if (handles.TryGetValue(active.Id, out var nh)) nh.Place(0, 0, 0, false);
            form.Children.Clear(); Refresh(); left = null;
            PlayEntrance();
            return;
        }
        bool over = overWin || hovered?.Id == active.Id;
        if ((now - drawn).TotalSeconds >= 20) Refresh();
        var t = TimeService.Active();
        if (t != null && clock != null && bar != null) { clock.Text = Span(TimeService.Left(t)); bar.Value = (double)TimeService.Left(t) / t.DurationSec; }
        if (hiding && (over || (IsActive && Keyboard.FocusedElement is TextBox))) { CancelHide(); left = null; return; }
        if (over || (IsActive && Keyboard.FocusedElement is TextBox)) { left = null; return; }
        left ??= now;
        if ((now - left.Value).TotalSeconds >= active.Delay) { hoverId = null; HideIsland(); }
    }

    static string Span(int s) => $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
    static string Clock(int min) => DateTime.Today.AddMinutes(min).ToString(AppSettings.Get("timeFmt", "12") == "24" ? "HH:mm" : "h:mm tt",
        CultureInfo.GetCultureInfo(AppSettings.Lang() == "ar" ? "ar-EG" : "en-US"));
    string Mins(int m) => m >= 60 ? $"{m / 60} {(Ar ? "س" : "h")} {m % 60} {(Ar ? "د" : "m")}" : $"{m} {(Ar ? "دقيقة" : "min")}";
    string When(long due)
    {
        var dt = DateTimeOffset.FromUnixTimeMilliseconds(due).LocalDateTime;
        var ci = CultureInfo.GetCultureInfo(Ar ? "ar-EG" : "en-US");
        var tf = AppSettings.Get("timeFmt", "12") == "24" ? "HH:mm" : "h:mm tt";
        if (dt.Date == DateTime.Today) return dt.ToString(tf, ci);
        if (dt.Date == DateTime.Today.AddDays(1)) return (Ar ? "بكرة " : "Tomorrow ") + dt.ToString(tf, ci);
        return dt.ToString("d MMM", ci) + " · " + dt.ToString(tf, ci);
    }

    // Plain-text snippet of a note body (raw Markdown, plain text or sanitized HTML).
    static string Snippet(string plain)
    {
        var t = string.Join(" ", plain.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
        return t.Length > 90 ? t[..90].TrimEnd() + "…" : t;
    }
    // Longer notes (more than ~90 characters or 5 lines) get the open-in-new-window icon.
    static bool IsLongNote(string plain) => plain.Length > 90 || plain.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Length > 5;

    void OpenNoteWindow(Note n)
    {
        HideIsland(animate: false);
        foreach (var h in handles.Values) h.Place(0, 0, 0, false);
        NoteViewerWindow.Open(n);
    }
    void OpenRemindersPage()
    {
        HideIsland(animate: false);
        if (Application.Current.MainWindow is MainWindow mw) { mw.ShowMain(); mw.OpenRemindersView(); }
    }

    // shape: round = follows the radius setting, pill = capsule, notch = attached to the screen edge. The island never has a border.
    void ApplyLook()
    {
        double r = Ui.R; string shape = active.Shape; double top = 12;
        root.Background = Ui.Panel; root.BorderThickness = new Thickness(0); root.Padding = new Thickness(16);
        if (shape == "pill") { root.CornerRadius = new CornerRadius(30); root.Padding = new Thickness(22, 16, 22, 16); }
        else if (shape == "notch") { double b = Math.Max(r, 20) + 10; double t2 = Math.Max(r, 8); root.CornerRadius = new CornerRadius(t2, t2, b, b); top = 0; }
        else root.CornerRadius = new CornerRadius(r);
        root.Margin = new Thickness(18, top, 18, 22);
    }

    void Refresh()
    {
        drawn = DateTime.Now; SyncLang();
        ApplyLook(); Width = active.Width; if (IsVisible) Left = PlaceLeftFor(active, Width);
        FlowDirection = Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        using var db = new AppDb();
        var today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); int nm = (int)DateTime.Now.TimeOfDay.TotalMinutes;
        var list = db.Blocks.Where(b => b.Date.CompareTo(today) >= 0 && b.Status != "Cancelled").ToList().OrderBy(b => b.Date).ThenBy(b => b.StartMin).ToList();
        var cur = list.FirstOrDefault(b => b.Date == today && b.Status != "Done" && b.StartMin <= nm && (b.Live ? b.Status == "Doing" : b.EndMin > nm));
        var next = list.FirstOrDefault(b => b.Status != "Done" && (b.Date != today || b.StartMin > nm));
        info.Children.Clear();
        void Section(Block? b, string head, string empty, string detail, double? progress, Action<StackPanel>? extra = null)
        {
            var type = b == null ? null : db.BlockTypes.Find(b.TypeId);
            var color = Ui.Hex(type?.Color ?? "#8A94A3");
            var p = new StackPanel();
            var subName = b == null || b.SubId == 0 ? null : db.BlockSubcategories.Find(b.SubId)?.Name;
            var cat = b == null ? "" : Ui.TypeName(type?.Name ?? "?") + (string.IsNullOrWhiteSpace(subName) ? "" : " · " + subName);
            if (b == null) p.Children.Add(Ui.Text(empty, 18, Ui.Fg, true));
            else
            {
                p.Children.Add(Ui.Text(string.IsNullOrWhiteSpace(b.Title) ? cat : b.Title, 18, Ui.Fg, true));
                if (!string.IsNullOrWhiteSpace(b.Title)) p.Children.Add(Ui.Text(cat, 11, Ui.Dim));
                p.Children.Add(Ui.Text(detail, 12, Ui.Dim));
            }
            if (progress != null) p.Children.Add(Ui.Bar(progress.Value, color));
            extra?.Invoke(p);
            info.Children.Add(Ui.Section(head, color, p, Ar));
        }
        if (active.Now)
        {
            string nowDetail = cur == null ? "" : cur.Live
                ? $"{Clock(cur.StartMin)} – {(Ar ? "دلوقتي" : "now")}  |  {(Ar ? "شغال" : "running")} {Mins(Math.Max(0, nm - cur.StartMin))}"
                : $"{Clock(cur.StartMin)} – {Clock(cur.EndMin)}  |  {(Ar ? "فاضل" : "left")} {Mins(cur.EndMin - nm)}";
            Section(cur, Ar ? "دلوقتي" : "Now", Ar ? "مفيش حاجة دلوقتي" : "Nothing right now", nowDetail,
                cur == null || cur.Live ? null : (double)(nm - cur.StartMin) / Math.Max(1, cur.EndMin - cur.StartMin),
                p =>
                {
                    if (cur == null)
                    {
                        var row = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 0) };
                        row.Children.Add(Ui.Btn(Ui.Play, Ar ? "ابدأ دلوقتي" : "Start now", OpenStartNowPopup, Ui.AccentHex));
                        row.Children.Add(Ui.Btn(Ui.Calendar, Ar ? "بلوك بعدين" : "Add later", LaterBlockForm));
                        p.Children.Add(row);
                    }
                    else if (cur.Live)
                    {
                        var row = new UniformGrid { Columns = 1, Margin = new Thickness(0, 8, 0, 0) };
                        row.Children.Add(Ui.Btn(Ui.Check, Ar ? "خلّصت البلوك" : "Finish block", () => FinishLive(cur)));
                        p.Children.Add(row);
                    }
                });
        }
        if (active.Next)
            Section(next, Ar ? "الجاي" : "Next", Ar ? "مفيش بلوك جاي" : "No upcoming block",
                next == null ? "" : next.Date == today ? $"{Clock(next.StartMin)}  |  {(Ar ? "كمان" : "in")} {Mins(next.StartMin - nm)}" : $"{next.Date}  |  {Clock(next.StartMin)}", null);

        // Notes flagged for the island (at most three), newest first, grouped under
        // one "Notes" section. Clicking a note opens the Notes page.
        notesBox.Children.Clear();
        if (active.Notes)
        {
            var notes = db.Notes.AsNoTracking().Where(x => x.Island).OrderByDescending(x => x.UpdatedAt).Take(NotesService.IslandMax).ToList();
            if (notes.Count > 0)
            {
                var group = new StackPanel();
                for (int i = 0; i < notes.Count; i++)
                {
                    var n = notes[i];
                    var noteHex = NotesService.CleanColor(n.Color);
                    var noteColor = Ui.Hex(noteHex == "" ? Ui.AccentHex : noteHex);
                    var tint = Color.FromArgb(42, noteColor.Color.R, noteColor.Color.G, noteColor.Color.B);
                    var p = new StackPanel();
                    var plain = NoteMarkdown.Plain(n.Body);
                    var titleRow = new Grid();
                    titleRow.ColumnDefinitions.Add(new ColumnDefinition());
                    titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    titleRow.Children.Add(Ui.Text(string.IsNullOrWhiteSpace(n.Title) ? (Ar ? "ملاحظة" : "Note") : n.Title, 16, Ui.Fg, true));
                    if (IsLongNote(plain))
                    {
                        var openIcon = new Button
                        {
                            Content = Ui.Icon("\uE8A7", 12, Ui.Dim), Style = Ui.ButtonStyle, Background = Brushes.Transparent,
                            Padding = new Thickness(5, 2, 5, 2), Margin = new Thickness(6, 0, 0, 0), Cursor = Cursors.Hand,
                            ToolTip = Ar ? "افتح في نافذة جديدة" : "Open in a new window"
                        };
                        openIcon.Click += (_, e) => { e.Handled = true; OpenNoteWindow(n); };
                        Grid.SetColumn(openIcon, 1);
                        titleRow.Children.Add(openIcon);
                    }
                    p.Children.Add(titleRow);
                    var snip = Snippet(plain);
                    if (snip != "") p.Children.Add(Ui.Text(snip, 12, Ui.Dim));
                    var item = new Border
                    {
                        Child = p, Background = new SolidColorBrush(tint), BorderBrush = noteColor,
                        BorderThickness = new Thickness(Ar ? 1 : 5, 1, Ar ? 5 : 1, 1),
                        CornerRadius = new CornerRadius(Math.Max(0, Math.Round(Ui.R * 0.65))),
                        Padding = new Thickness(12, 8, 12, 10), Margin = new Thickness(0, i == 0 ? 0 : 8, 0, 0), Cursor = Cursors.Hand
                    };
                    item.MouseLeftButtonUp += (_, _) => OpenNoteWindow(n);
                    group.Children.Add(item);
                }
                notesBox.Children.Add(Ui.Section(Ar ? "ملاحظات" : "Notes", Ui.Accent, group, Ar));
            }
        }

        // Pending reminders (upcoming first, at most three), grouped under one
        // "Reminders" section. Clicking a reminder opens the Reminders page.
        remindersBox.Children.Clear();
        if (active.Reminders)
        {
            long now = TimeService.Now;
            var pending = db.Reminders.AsNoTracking().Where(x => x.Status == "Pending" && x.DueAt >= now).OrderBy(x => x.DueAt).Take(3).ToList();
            if (pending.Count > 0)
            {
                var group = new StackPanel();
                for (int i = 0; i < pending.Count; i++)
                {
                    if (i > 0) group.Children.Add(new Border { Height = 1, Background = Ui.Edge, Margin = new Thickness(0, 8, 0, 8) });
                    var r = pending[i];
                    var p = new StackPanel();
                    var h = new StackPanel { Orientation = Orientation.Horizontal };
                    var remIcon = Ui.Icon(Ui.Clock, 12, Ui.Dim); remIcon.Margin = new Thickness(0, 0, 7, 0);
                    h.Children.Add(remIcon);
                    h.Children.Add(Ui.Text(When(r.DueAt), 11, Ui.Dim));
                    p.Children.Add(h);
                    p.Children.Add(Ui.Text(string.IsNullOrWhiteSpace(r.Title) ? (Ar ? "تذكير" : "Reminder") : r.Title, 16, Ui.Fg, true));
                    var item = new Border { Child = p, Background = Brushes.Transparent, Cursor = Cursors.Hand };
                    item.MouseLeftButtonUp += (_, _) => OpenRemindersPage();
                    group.Children.Add(item);
                }
                remindersBox.Children.Add(Ui.Section(Ar ? "تذكيرات" : "Reminders", Ui.Hex("#E8AD43"), group, Ar));
            }
        }

        timerBox.Children.Clear(); clock = null; bar = null;
        if (!active.Timer) return;
        var t = TimeService.Active(); if (t == null) return;
        var box = new StackPanel();
        if (t.Title != "") box.Children.Add(Ui.Text(t.Title, 12, Ui.Dim));
        clock = Ui.Text(Span(TimeService.Left(t)), 36, Ui.Fg, true); clock.FlowDirection = FlowDirection.LeftToRight; clock.HorizontalAlignment = HorizontalAlignment.Center; box.Children.Add(clock);
        bar = Ui.Bar((double)TimeService.Left(t) / t.DurationSec, Ui.Accent); box.Children.Add(bar);
        var row = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 0) };
        bool run = t.Status == "Running";
        row.Children.Add(Ui.Btn(run ? Ui.Pause : Ui.Play, run ? (Ar ? "إيقاف مؤقت" : "Pause") : (Ar ? "كمّل" : "Resume"), () => TimeService.Act(t.Id, run ? "Pause" : "Resume"), Ui.AccentHex));
        row.Children.Add(Ui.Btn(Ui.Stop, Ar ? "إنهاء" : "Stop", () => TimeService.Act(t.Id, "Stop")));
        box.Children.Add(row);
        timerBox.Children.Add(Ui.Section(Ar ? "تايمر" : "Timer", Ui.Accent, box, Ar));
    }

    TextBox Field(string label, string value)
    {
        var l = Ui.Text(label, 12, Ui.Dim); l.Margin = new Thickness(3, 8, 3, 4); form.Children.Add(l);
        var box = new TextBox { Text = value, Style = Ui.BoxStyle, Background = Ui.Soft, Foreground = Ui.Fg, CaretBrush = Ui.Fg };
        form.Children.Add(box); return box;
    }
    void TimerForm()
    {
        form.Children.Clear();
        var title = Field(Ar ? "العنوان (اختياري)" : "Title (optional)", "");
        var min = Field(Ar ? "المدة بالدقايق" : "Minutes", "25");
        var chips = new UniformGrid { Columns = 4 };
        foreach (var n in new[] { 5, 15, 25, 45 }) chips.Children.Add(Ui.Btn(Ui.Stopwatch, n.ToString(), () => min.Text = n.ToString()));
        form.Children.Add(chips);
        form.Children.Add(Ui.Btn(Ui.Play, Ar ? "ابدأ" : "Start", () =>
        {
            if (!int.TryParse(min.Text, out var n) || n <= 0 || n > 1440) { min.Focus(); min.SelectAll(); return; }
            form.Children.Clear(); TimeService.Start(title.Text.Trim(), n * 60);
        }, Ui.AccentHex));
    }

    // Custom month grid (replaces the stock WPF Calendar so it follows the app theme and radius)
    FrameworkElement MiniCal(Func<DateTime> get, Action<DateTime> set)
    {
        var box = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        var ci = CultureInfo.GetCultureInfo(Ar ? "ar-EG" : "en-US");
        var shown = new DateTime(get().Year, get().Month, 1);
        int ws = AppSettings.Get("weekStart", 6);
        void Draw()
        {
            box.Children.Clear();
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var prev = Ui.IconBtn(Ar ? "\uE76C" : "\uE76B", () => { shown = shown.AddMonths(-1); Draw(); });
            var next = Ui.IconBtn(Ar ? "\uE76B" : "\uE76C", () => { shown = shown.AddMonths(1); Draw(); });
            var title = Ui.Text(shown.ToString("MMMM yyyy", ci), 13, Ui.Fg, true); title.HorizontalAlignment = HorizontalAlignment.Center; title.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(title, 1); Grid.SetColumn(next, 2);
            head.Children.Add(prev); head.Children.Add(title); head.Children.Add(next);
            box.Children.Add(head);
            var g = new UniformGrid { Columns = 7, Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < 7; i++)
            {
                var n = Ui.Text(ci.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)((ws + i) % 7)), 10, Ui.Dim); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 2, 0, 4);
                g.Children.Add(n);
            }
            int offset = ((int)shown.DayOfWeek - ws + 7) % 7;
            for (int i = 0; i < 42; i++)
            {
                var d = shown.AddDays(i - offset);
                bool sel = d.Date == get().Date, today = d.Date == DateTime.Today, inMonth = d.Month == shown.Month;
                Brush fg = sel ? Ui.On(Ui.AccentC) : today ? Ui.Accent : inMonth ? Ui.Fg : Ui.Dim;
                var cell = new Button { Content = Ui.Text(d.Day.ToString(), 12, fg, sel || today), Style = Ui.ButtonStyle, Background = sel ? Ui.Accent : Brushes.Transparent, Padding = new Thickness(0, 6, 0, 6), Margin = new Thickness(1), IsEnabled = d.Date >= DateTime.Today };
                var day = d.Date; cell.Click += (_, _) => set(day);
                g.Children.Add(cell);
            }
            box.Children.Add(g);
        }
        Draw();
        return box;
    }

    // Custom time spinner (hours / minutes / AM-PM) instead of typing "17:30"
    FrameworkElement TimeBox(int init, Action<int> changed)
    {
        int min = init; bool h24 = AppSettings.Get("timeFmt", "12") == "24";
        var hT = Ui.Text("", 26, Ui.Fg, true); var mT = Ui.Text("", 26, Ui.Fg, true); var apT = Ui.Text("", 14, Ui.Fg, true);
        foreach (var x in new[] { hT, mT, apT }) { x.HorizontalAlignment = HorizontalAlignment.Center; x.TextAlignment = TextAlignment.Center; }
        void Show()
        {
            int h = min / 60;
            hT.Text = h24 ? h.ToString("00") : (h % 12 == 0 ? 12 : h % 12).ToString();
            mT.Text = (min % 60).ToString("00");
            apT.Text = h < 12 ? (Ar ? "ص" : "AM") : (Ar ? "م" : "PM");
            changed(min);
        }
        void StepH(int d) { min = ((min + d * 60) % 1440 + 1440) % 1440; Show(); }
        void StepM(int d) { min = min / 60 * 60 + ((min % 60 + d) % 60 + 60) % 60; Show(); }
        StackPanel Col(TextBlock t, Action up, Action down)
        {
            var c = new StackPanel { Width = 56, Margin = new Thickness(6, 0, 6, 0) };
            c.Children.Add(Ui.IconBtn(Ui.Up, up)); c.Children.Add(t); c.Children.Add(Ui.IconBtn(Ui.Down, down));
            return c;
        }
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        row.Children.Add(Col(hT, () => StepH(1), () => StepH(-1)));
        var colon = Ui.Text(":", 26, Ui.Dim, true); colon.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(colon);
        row.Children.Add(Col(mT, () => StepM(5), () => StepM(-5)));
        if (!h24)
        {
            apT.Foreground = Ui.On(Ui.AccentC);
            var ap = new Button { Content = apT, Style = Ui.ButtonStyle, Background = Ui.Accent, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            ap.Click += (_, _) => StepH(12);
            row.Children.Add(ap);
        }
        Show();
        return Ui.Card(row);
    }

    void ReminderForm()
    {
        form.Children.Clear();
        var title = Field(Ar ? "فكرني بإيه" : "Remind me to", "");
        var due = DateTime.Now.AddMinutes(30); var day = due.Date;
        int mins = Math.Min(1439, (int)Math.Ceiling(due.TimeOfDay.TotalMinutes / 5) * 5);
        var ci = CultureInfo.GetCultureInfo(Ar ? "ar-EG" : "en-US");
        string Label(DateTime d) => (Ar ? "التاريخ: " : "Date: ") + d.ToString("ddd d MMM yyyy", ci);
        var pick = new Button { Content = Ui.Text(Label(day), 13, Ui.Fg), Style = Ui.ButtonStyle, Background = Ui.Soft, Padding = new Thickness(10), Margin = new Thickness(0, 8, 0, 0) };
        var calHost = new Border { Visibility = Visibility.Collapsed };
        pick.Click += (_, _) => calHost.Visibility = calHost.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        calHost.Child = MiniCal(() => day, d => { day = d; pick.Content = Ui.Text(Label(d), 13, Ui.Fg); calHost.Visibility = Visibility.Collapsed; });
        form.Children.Add(pick); form.Children.Add(calHost);
        var tl = Ui.Text(Ar ? "الوقت" : "Time", 12, Ui.Dim); tl.Margin = new Thickness(3, 10, 3, 4); form.Children.Add(tl);
        form.Children.Add(TimeBox(mins, v => mins = v));
        var warn = Ui.Text(Ar ? "الوقت ده عدّى، اختار وقت جاي" : "That time has already passed", 12, Ui.Hex("#E5484D")); warn.Visibility = Visibility.Collapsed; warn.Margin = new Thickness(3, 0, 3, 6);
        form.Children.Add(warn);
        form.Children.Add(Ui.Btn(Ui.Check, Ar ? "ضيف التذكير" : "Add reminder", () =>
        {
            var at = day + TimeSpan.FromMinutes(mins);
            if (at <= DateTime.Now) { warn.Visibility = Visibility.Visible; return; }
            form.Children.Clear(); TimeService.Remind(title.Text.Trim(), new DateTimeOffset(at).ToUnixTimeMilliseconds());
        }, Ui.AccentHex));
    }
    void FastForm()
    {
        form.Children.Clear();
        var title = Field(Ar ? "فكرني بإيه" : "Remind me to", "");
        var min = Field(Ar ? "بعد كام دقيقة" : "In how many minutes", "10");
        var chips = new UniformGrid { Columns = 4 };
        foreach (var n in new[] { 5, 10, 30, 60 }) chips.Children.Add(Ui.Btn("\uE945", n.ToString(), () => min.Text = n.ToString()));
        form.Children.Add(chips);
        form.Children.Add(Ui.Btn(Ui.Check, Ar ? "فكرني" : "Remind me", () =>
        {
            if (!int.TryParse(min.Text, out var n) || n <= 0 || n > 1440) { min.Focus(); min.SelectAll(); return; }
            form.Children.Clear(); TimeService.Remind(title.Text.Trim(), TimeService.Now + n * 60000L, true);
        }, Ui.AccentHex));
    }

    // ---- Quick block creation from the island's empty "Now" section ----
    // Category + subcategory picker shared by the Start now and Add later forms.
    (StackPanel ui, Func<int> typeId, Func<int> subId) BlockPicker() => BlockFormUi.Picker(Ar);

    TextBox Memo(string label)
    {
        var l = Ui.Text(label, 12, Ui.Dim); l.Margin = new Thickness(3, 8, 3, 4); form.Children.Add(l);
        var box = new TextBox
        {
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 54, MaxHeight = 92,
            Style = Ui.BoxStyle, Background = Ui.Soft, Foreground = Ui.Fg, CaretBrush = Ui.Fg,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        form.Children.Add(box); return box;
    }

    void BlocksChanged()
    {
        Refresh();
        if (Application.Current.MainWindow is MainWindow mw) mw.ReloadBlocks();
    }

    void FinishLive(Block b)
    {
        using var db = new AppDb();
        var blk = db.Blocks.Find(b.Id); if (blk == null) return;
        var now = DateTime.Now; int nm = now.Hour * 60 + now.Minute;
        blk.Live = false; blk.Status = "Done";
        blk.EndMin = Math.Min(1440, Math.Max(blk.StartMin + 1, nm));
        db.SaveChanges();
        BlocksChanged();
    }

    async void OpenStartNowPopup()
    {
        if (overlayOpen) return;
        overlayOpen = true;
        form.Children.Clear();
        HideIsland(animate: false);
        foreach (var h in handles.Values) h.Place(0, 0, 0, false);
        bool created = false;
        try
        {
            // Let the island disappear before taking the blurred desktop snapshot.
            await Task.Delay(60);
            var dlg = new StartNowWindow();
            dlg.ShowDialog();
            created = dlg.Created;
        }
        catch (Exception ex) { App.Log(ex); }
        finally
        {
            overlayOpen = false;
            form.Children.Clear();
            if (IsVisible) HideIsland(animate: false);
            builtKey = "";
            Refresh();
            if (created && Application.Current.MainWindow is MainWindow mw) mw.ReloadBlocks();
            left = DateTime.Now;
            ShowIsland();
        }
    }

    void LaterBlockForm()
    {
        form.Children.Clear();
        var pick = BlockPicker();
        form.Children.Add(pick.ui);
        var name = Field(Ar ? "الاسم (اختياري)" : "Name (optional)", "");
        var notes = Memo(Ar ? "ملاحظات (اختياري)" : "Notes (optional)");
        var startAt = DateTime.Now.AddMinutes(30);
        startAt = new DateTime(startAt.Year, startAt.Month, startAt.Day, startAt.Hour, startAt.Minute, 0).AddMinutes((5 - startAt.Minute % 5) % 5);
        var day = startAt.Date; int mins = startAt.Hour * 60 + startAt.Minute;
        var ci = CultureInfo.GetCultureInfo(Ar ? "ar-EG" : "en-US");
        string DayLabel(DateTime d) => (Ar ? "التاريخ: " : "Date: ") + d.ToString("ddd d MMM yyyy", ci);
        var pickDay = new Button { Content = Ui.Text(DayLabel(day), 13, Ui.Fg), Style = Ui.ButtonStyle, Background = Ui.Soft, Padding = new Thickness(10), Margin = new Thickness(0, 8, 0, 0) };
        var calHost = new Border { Visibility = Visibility.Collapsed };
        pickDay.Click += (_, _) => calHost.Visibility = calHost.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        calHost.Child = MiniCal(() => day, d => { day = d; pickDay.Content = Ui.Text(DayLabel(d), 13, Ui.Fg); calHost.Visibility = Visibility.Collapsed; });
        form.Children.Add(pickDay); form.Children.Add(calHost);
        var tl = Ui.Text(Ar ? "وقت البداية" : "Start time", 12, Ui.Dim); tl.Margin = new Thickness(3, 10, 3, 4); form.Children.Add(tl);
        form.Children.Add(TimeBox(mins, v => mins = v));
        var dur = Field(Ar ? "المدة بالدقايق" : "Duration (minutes)", Math.Clamp(AppSettings.Get("blockLen", 120), 15, 1440).ToString());
        var chips = new UniformGrid { Columns = 4 };
        foreach (var n in new[] { 15, 30, 60, 90 }) chips.Children.Add(Ui.Btn(Ui.Stopwatch, n.ToString(), () => dur.Text = n.ToString()));
        form.Children.Add(chips);
        var err = Ui.Text("", 12, Ui.Hex("#E5484D")); err.Margin = new Thickness(3, 2, 3, 4); form.Children.Add(err);
        var row = new UniformGrid { Columns = 2, Margin = new Thickness(0, 4, 0, 0) };
        row.Children.Add(Ui.Btn(Ui.Check, Ar ? "أضف البلوك" : "Add block", () =>
        {
            int typeId = pick.typeId();
            if (typeId == 0) { err.Text = Ar ? "ضيف نوع بلوك الأول" : "Add a block type first"; return; }
            if (!int.TryParse(dur.Text.Trim(), out int n) || n <= 0 || n > 1440) { err.Text = Ar ? "اكتب مدة صحيحة بالدقايق" : "Enter a valid duration in minutes"; return; }
            var at = day.Date.AddMinutes(mins);
            if (at <= DateTime.Now) { err.Text = Ar ? "الوقت ده عدّى، اختار وقت جاي" : "That time has already passed"; return; }
            int end = mins + n;
            if (end > 1440) { err.Text = Ar ? "لازم البلوك يخلص قبل ١٢ بالليل" : "The block must end before midnight"; return; }
            var b = new Block
            {
                TypeId = typeId, Title = name.Text.Trim(), Notes = notes.Text.Trim(),
                Date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                StartMin = mins, EndMin = end, Status = "Planned", Live = false
            };
            using (var db = new AppDb())
            {
                int sub = pick.subId();
                b.SubId = db.BlockSubcategories.Any(s => s.Id == sub && s.TypeId == typeId) ? sub : 0;
                if (db.Blocks.Any(x => x.Date == b.Date && x.Status != "Cancelled" && x.StartMin < b.EndMin && b.StartMin < x.EndMin))
                {
                    err.Text = Ar ? "فيه بلوك تاني في الوقت ده" : "Another block is already there"; return;
                }
                db.Blocks.Add(b); db.SaveChanges();
            }
            form.Children.Clear(); BlocksChanged();
        }, Ui.AccentHex));
        row.Children.Add(Ui.Btn("\uE711", Ar ? "إلغاء" : "Cancel", () => form.Children.Clear()));
        form.Children.Add(row);
    }

    // Swipe up (wheel up / touch) on the island, or the Note action, opens this quick composer.
    // Saved notes appear immediately in the Notes page.
    void NoteForm()
    {
        form.Children.Clear();
        var head = Ui.Text(Ar ? "ملاحظة سريعة" : "Quick note", 15, Ui.Fg, true); head.Margin = new Thickness(3, 2, 3, 2); form.Children.Add(head);
        var title = Field(Ar ? "العنوان (اختياري)" : "Title (optional)", "");
        var label = Ui.Text(Ar ? "الملاحظة" : "Note", 12, Ui.Dim); label.Margin = new Thickness(3, 6, 3, 4); form.Children.Add(label);
        var body = new TextBox
        {
            AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 92, MaxHeight = 140,
            Style = Ui.BoxStyle, Background = Ui.Soft, Foreground = Ui.Fg, CaretBrush = Ui.Fg,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        form.Children.Add(body);
        string pickedColor = NotesService.Palette[0];
        var colorLabel = Ui.Text(Ar ? "اللون" : "Color", 12, Ui.Dim); colorLabel.Margin = new Thickness(3, 8, 3, 4); form.Children.Add(colorLabel);
        var swatches = new UniformGrid { Columns = NotesService.Palette.Length, Margin = new Thickness(3, 0, 3, 4) };
        void DrawSwatches()
        {
            swatches.Children.Clear();
            foreach (var hex in NotesService.Palette)
            {
                var sw = new Border
                {
                    Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Ui.Hex(hex),
                    BorderBrush = hex == pickedColor ? Ui.Fg : Brushes.Transparent, BorderThickness = new Thickness(2),
                    Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = hex
                };
                var picked = hex;
                sw.MouseLeftButtonUp += (_, _) => { pickedColor = picked; DrawSwatches(); };
                swatches.Children.Add(sw);
            }
        }
        DrawSwatches();
        form.Children.Add(swatches);
        var status = Ui.Text("", 12, Ui.Hex("#30A46C")); status.Margin = new Thickness(3, 2, 3, 0); status.Visibility = Visibility.Collapsed;
        form.Children.Add(status);
        form.Children.Add(Ui.Btn(Ui.Check, Ar ? "احفظ الملاحظة" : "Save note", () =>
        {
            var t = title.Text.Trim(); var text = body.Text.Trim();
            if (t == "" && text == "") { body.Focus(); return; }
            if (t == "") t = text.Split('\n')[0].Trim();
            if (t.Length > 80) t = t[..80];
            NotesService.Add(t, text, pickedColor);
            title.Text = ""; body.Text = ""; pickedColor = NotesService.Palette[0]; DrawSwatches();
            status.Text = Ar ? "تم حفظ الملاحظة ✓" : "Note saved ✓";
            status.Visibility = Visibility.Visible;
        }, Ui.AccentHex));
        body.Focus();
    }
}

// A tiny translucent white pill pinned to the top edge: it marks the exact spot the
// island drops from and can be configured (or hidden) from Settings > Top island.
// It is click-through and never takes focus, so it cannot get in the way of other apps.
sealed class IslandHandle : Window
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    static readonly IntPtr HWND_TOPMOST = new(-1);
    const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010;

    readonly Border pill;
    IntPtr hwnd;
    double lastLeft = double.NaN, lastWidth = -1, lastHeight = -1;

    public IslandHandle()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
        Focusable = false; IsHitTestVisible = false; WindowStartupLocation = WindowStartupLocation.Manual;
        Width = 64; Height = 6;
        pill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(168, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Opacity = .45, Color = Colors.Black }
        };
        Content = pill;
        SourceInitialized += (_, _) =>
        {
            hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        };
    }

    // show=false hides it (while the island itself is open); otherwise places and shows it.
    public void Place(double left, double width, double height, bool show)
    {
        if (!show) { if (IsVisible) Hide(); return; }
        if (width <= 0 || height <= 0) return;
        if (double.IsNaN(lastLeft) || Math.Abs(lastLeft - left) > .1) { lastLeft = left; Left = left; }
        Top = 0;
        if (Math.Abs(lastWidth - width) > .1) { lastWidth = width; Width = width; }
        if (Math.Abs(lastHeight - height) > .1) { lastHeight = height; Height = height; pill.CornerRadius = new CornerRadius(height / 2); }
        if (!IsVisible) Show();
        // Re-assert topmost on every poll: a plain Topmost window slips behind any
        // later always-on-top window, the pill must stay above all apps and the desktop.
        if (hwnd != IntPtr.Zero) SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
