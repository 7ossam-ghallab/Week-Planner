using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace WeekPlanner;

public static class AppSettings
{
    static string P => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WeekPlanner", "settings.json");
    static JsonElement? cache;
    static readonly object gate = new();
    // cached: the popup polls settings 10x a second, so don't hit the disk every time
    public static JsonElement Load()
    {
        lock (gate)
        {
            if (cache is JsonElement c) return c;
            JsonElement v;
            try { v = JsonSerializer.Deserialize<JsonElement>(File.Exists(P) ? File.ReadAllText(P) : "{}"); }
            catch { v = JsonSerializer.Deserialize<JsonElement>("{}"); }
            cache = v; return v;
        }
    }
    public static void Save(JsonElement d)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(P)!);
        lock (gate) { File.WriteAllText(P, d.GetRawText()); cache = null; }
        if (d.TryGetProperty("startup", out var s) && (s.ValueKind == JsonValueKind.True || s.ValueKind == JsonValueKind.False)) SetStartup(s.GetBoolean());
    }
    public static T Get<T>(string key, T def)
    {
        var s = Load(); if (!s.TryGetProperty(key, out var v)) return def;
        try { return JsonSerializer.Deserialize<T>(v.GetRawText()) ?? def; } catch { return def; }
    }
    public static string Lang() => Load().TryGetProperty("lang", out var l) ? l.GetString() ?? "ar" : "ar";
    static void SetStartup(bool on)
    {
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)!;
        if (on) k.SetValue("WeekPlanner", $"\"{Environment.ProcessPath}\" --tray");
        else k.DeleteValue("WeekPlanner", false);
    }
}

// Custom frameless alert windows: yellow = warning, red = missed (needs your answer)
public static class Alerts
{
    public static Action<int, string>? Resolve;
    public static Action<string, string>? Balloon;
    static readonly Dictionary<int, DateTime> last = new();
    static readonly Dictionary<int, (string kind, Window w, string lang)> open = new();
    static readonly HashSet<int> dismissed = new();
    static SolidColorBrush Hex(string h) => (SolidColorBrush)new BrushConverter().ConvertFromString(h)!;

    static void Restack()
    {
        var wa = SystemParameters.WorkArea; double y = wa.Bottom - 6;
        foreach (var (_, w, _) in open.Values) { if (!w.IsLoaded) continue; y -= w.ActualHeight + 10; w.Left = wa.Right - w.ActualWidth - 16; w.Top = y; }
    }

    static int seq = -1000;
    public static void Notify(string head, string body, string bg, string fg, int seconds)
    {
        bool ar = AppSettings.Lang() == "ar"; int id = --seq;
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = head, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ui.Fg });
        panel.Children.Add(new TextBlock { Text = body, FontSize = 13, Foreground = Ui.Dim, Margin = new Thickness(0, 6, 0, 14), TextWrapping = TextWrapping.Wrap });
        var b = new Button { Style = Ui.ButtonStyle, Content = ar ? "تمام" : "Got it", Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 2, 0, 0), Background = Ui.Accent, Foreground = Ui.On(Ui.AccentC), HorizontalAlignment = ar ? HorizontalAlignment.Right : HorizontalAlignment.Left };
        var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
            Topmost = true, ShowInTaskbar = false, ShowActivated = false, Width = 360, SizeToContent = SizeToContent.Height,
            FontFamily = new FontFamily("Segoe UI"), FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Content = Ui.NotifyBox(panel, Hex(bg), ar) };
        b.Click += (_, _) => w.Close(); panel.Children.Add(b);
        w.Loaded += (_, _) => Restack(); w.Closed += (_, _) => { open.Remove(id); Restack(); };
        open[id] = ("Note", w, AppSettings.Lang()); w.Show();
        if (seconds > 0) { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) }; t.Tick += (_, _) => { t.Stop(); w.Close(); }; t.Start(); }
    }

    public static void Close(int id)
    {
        dismissed.Remove(id); last.Remove(id);
        if (open.TryGetValue(id, out var c)) { open.Remove(id); c.w.Close(); }
    }

    public static void Show(QuickEvent q, string kind, string lang, bool sound = true, int repeat = 0)
    {
        if (kind == "Warned" && dismissed.Contains(q.Id)) return;
        if (open.TryGetValue(q.Id, out var cur))
        {
            // Same alert already showing in the current language: keep it (repeat flash handled below).
            // A language switch closes it so the rebuilt window speaks the new language.
            if (cur.kind == kind && cur.lang == lang)
            {
                if (repeat > 0 && kind == "Missed" && last.TryGetValue(q.Id, out var lt) && (DateTime.Now - lt).TotalMinutes >= repeat)
                { last[q.Id] = DateTime.Now; cur.w.Topmost = false; cur.w.Topmost = true; if (sound) System.Media.SystemSounds.Exclamation.Play(); }
                return;
            }
            Close(q.Id);
        }
        if (open.Keys.Count(k => k > -1000) >= 3) return;
        bool red = kind == "Missed", ar = lang == "ar";
        var ci = CultureInfo.GetCultureInfo(ar ? "ar-EG" : "en-US");
        var timeText = DateTime.Today.AddMinutes(q.TimeMin).ToString(AppSettings.Get("timeFmt", "12") == "24" ? "HH:mm" : "h:mm tt", ci);
        var status = Hex(red ? "#EF6268" : "#E8AD43");
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = red ? (ar ? "فاتك المعاد" : "You missed this") : (ar ? "المعاد قرّب" : "Coming up soon"), FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ui.Fg });
        panel.Children.Add(new TextBlock { Text = $"{(q.Title == "" ? (ar ? "معاد" : "Event") : q.Title)} · {timeText}", FontSize = 13, Foreground = Ui.Dim, Margin = new Thickness(0, 7, 0, 15), TextWrapping = TextWrapping.Wrap });
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = ar ? HorizontalAlignment.Right : HorizontalAlignment.Left };
        panel.Children.Add(row);
        var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
            Topmost = true, ShowInTaskbar = false, ShowActivated = false, Width = 360, SizeToContent = SizeToContent.Height,
            FontFamily = new FontFamily("Segoe UI"), FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Content = Ui.NotifyBox(panel, status, ar) };
        void Btn(string text, Action a, bool primary = false)
        {
            var b = new Button { Style = Ui.ButtonStyle, Content = text, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(3),
                Background = primary ? status : Ui.Soft, Foreground = primary ? Ui.On(status.Color) : Ui.Fg };
            b.Click += (_, _) => { a(); w.Close(); }; row.Children.Add(b);
        }
        if (red) { Btn(ar ? "حضرت" : "Attended", () => Resolve?.Invoke(q.Id, "Confirmed"), true); Btn(ar ? "فاتني" : "Skip", () => Resolve?.Invoke(q.Id, "Skipped")); }
        else Btn(ar ? "تمام" : "OK", () => dismissed.Add(q.Id), true);
        w.Closed += (_, _) => { if (open.TryGetValue(q.Id, out var c) && c.w == w) open.Remove(q.Id); Restack(); };
        open[q.Id] = (kind, w, lang); last[q.Id] = DateTime.Now; w.Loaded += (_, _) => Restack(); w.Show();
        if (sound) (red ? System.Media.SystemSounds.Exclamation : System.Media.SystemSounds.Asterisk).Play();
        Balloon?.Invoke(q.Title == "" ? (ar ? "معاد" : "Event") : q.Title, red ? (ar ? "فاتك المعاد" : "You missed this") : (ar ? "المعاد قرّب" : "Coming up soon"));
    }

}
