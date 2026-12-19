using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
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

// Native notification cards and the block-end prompt window.
public static class Alerts
{
    public static Action<string, string>? Balloon;
    static readonly Dictionary<int, Window> open = new();
    static readonly Dictionary<int, Window> blockPrompts = new();
    static SolidColorBrush Hex(string h) => (SolidColorBrush)new BrushConverter().ConvertFromString(h)!;

    static void Restack()
    {
        var wa = SystemParameters.WorkArea; double y = wa.Bottom - 6;
        foreach (var w in open.Values) { if (!w.IsLoaded) continue; y -= w.ActualHeight + 10; w.Left = wa.Right - w.ActualWidth - 16; w.Top = y; }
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
        open[id] = w; w.Show();
        if (seconds > 0) { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) }; t.Tick += (_, _) => { t.Stop(); w.Close(); }; t.Start(); }
    }

    public static bool IsBlockPromptOpen(int id) => blockPrompts.ContainsKey(id);
    public static void CloseBlockPrompt(int id)
    {
        if (!blockPrompts.TryGetValue(id, out var w)) return;
        blockPrompts.Remove(id);
        try { w.Close(); } catch { }
    }

    // Asks what to do when a block's time is up: extend the end time, keep it as finished, or cancel it.
    public static void AskBlockEnd(int blockId, string title, string detail, int maxExtend, bool ar, Action<int> extend, Action keep, Action cancel)
    {
        if (blockPrompts.ContainsKey(blockId)) return;
        var amber = Hex("#E8AD43");
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(Ui.Text(ar ? "خلص وقت البلوك" : "Block time is up", 16, Ui.Fg, true));
        var name = Ui.Text(title, 14, Ui.Fg, true); name.Margin = new Thickness(0, 7, 0, 2); panel.Children.Add(name);
        panel.Children.Add(Ui.Text(detail, 12, Ui.Dim));
        var label = Ui.Text(ar ? "تمدّه بكام دقيقة؟" : "Extend by (minutes)", 12, Ui.Dim); label.Margin = new Thickness(0, 14, 0, 4); panel.Children.Add(label);
        var minBox = new TextBox
        {
            Text = "15", Width = 90, HorizontalAlignment = ar ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Background = Ui.Soft, Foreground = Ui.Fg, CaretBrush = Ui.Fg, BorderBrush = Ui.Edge, BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 6, 8, 6), FontSize = 14
        };
        panel.Children.Add(minBox);
        var error = Ui.Text("", 11, Hex("#E5484D")); error.Margin = new Thickness(0, 5, 0, 0); panel.Children.Add(error);

        Window? w = null; bool done = false;
        void Finish(Action a)
        {
            if (done) return;
            done = true;
            blockPrompts.Remove(blockId);
            w?.Close();
            a();
        }
        Action doExtend = () =>
        {
            if (!int.TryParse(minBox.Text.Trim(), out var minutes) || minutes <= 0)
            {
                error.Text = ar ? "اكتب عدد دقايق صحيح" : "Enter a valid number of minutes";
                minBox.Focus(); minBox.SelectAll(); return;
            }
            if (minutes > maxExtend)
            {
                error.Text = (ar ? "الحد الأقصى " : "Maximum ") + maxExtend + (ar ? " دقيقة" : " minutes");
                minBox.Focus(); minBox.SelectAll(); return;
            }
            Finish(() => extend(minutes));
        };
        var buttons = new UniformGrid { Columns = 3, Margin = new Thickness(0, 14, 0, 0) };
        var extendBtn = Ui.Btn(Ui.Play, ar ? "مدّ الوقت" : "Extend", doExtend, "#E8AD43");
        var keepBtn = Ui.Btn(Ui.Check, ar ? "سيبه زي ما هو" : "Keep as is", () => Finish(keep));
        var cancelBtn = Ui.Btn(Ui.Stop, ar ? "ألغيه" : "Cancel it", () => Finish(cancel));
        buttons.Children.Add(extendBtn); buttons.Children.Add(keepBtn); buttons.Children.Add(cancelBtn);
        panel.Children.Add(buttons);
        if (maxExtend <= 0)
        {
            extendBtn.IsEnabled = false;
            error.Foreground = Ui.Dim;
            error.Text = ar ? "مفيش مساحة لتمديد الوقت النهاردة" : "No room to extend today";
        }
        minBox.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (extendBtn.IsEnabled) doExtend();
        };

        w = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
            Topmost = true, ShowInTaskbar = false, ShowActivated = true, Width = 500, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            FontFamily = new FontFamily("Segoe UI"), FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            Content = Ui.NotifyBox(panel, amber, ar)
        };
        w.Closed += (_, _) => { blockPrompts.Remove(blockId); };
        blockPrompts[blockId] = w;
        w.Loaded += (_, _) => { minBox.Focus(); minBox.SelectAll(); };
        w.Show(); w.Activate();
    }
}
