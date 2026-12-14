using System.Globalization;
using System.IO;
using System.Media;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace WeekPlanner;

// A real looping alarm tone (generated once, no audio assets required).
public static class AlarmSound
{
    static readonly object gate = new();
    static SoundPlayer? player;

    public static void StartLoop()
    {
        if (!AppSettings.Get("sound", true)) return;
        lock (gate)
        {
            StopLocked();
            try { player = new SoundPlayer(Wave()); player.Load(); player.PlayLooping(); }
            catch { try { SystemSounds.Exclamation.Play(); } catch { } }
        }
    }

    public static void Stop() { lock (gate) StopLocked(); }

    static void StopLocked()
    {
        try { player?.Stop(); player?.Dispose(); } catch { }
        player = null;
    }

    // Two-tone rising alarm pattern, 3.2 s, looped by PlayLooping.
    static Stream Wave()
    {
        const int rate = 22050;
        double length = 3.2, cycle = 0.8;
        int count = (int)(rate * length);
        var data = new byte[count * 2];
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)rate;
            double phase = t % cycle;
            double value = 0;
            if (phase < 0.55)
            {
                int n = (int)(t / cycle);
                double f = (n % 2 == 0) ? 880 : 1175;
                double fade = Math.Min(1, Math.Min(phase / 0.025, (0.55 - phase) / 0.06));
                value = Math.Sin(2 * Math.PI * f * t) * 0.52 * fade;
                value += Math.Sin(2 * Math.PI * f * 2 * t) * 0.12 * fade;
            }
            short s = (short)Math.Clamp(value * short.MaxValue, short.MinValue, short.MaxValue);
            data[i * 2] = (byte)(s & 0xff);
            data[i * 2 + 1] = (byte)((s >> 8) & 0xff);
        }
        var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.ASCII, true))
        {
            int size = data.Length;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + size);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(size); w.Write(data);
        }
        ms.Position = 0;
        return ms;
    }
}

// Alarm-style modal card: big live clock, flashing accent frame and a looping sound.
sealed class AlarmWindow : Window
{
    readonly DispatcherTimer flash = new() { Interval = TimeSpan.FromMilliseconds(620) };
    readonly Border frame;
    bool hot;

    public AlarmWindow(string kind, string title, string? detail, Action<int>? snooze)
    {
        bool ar = AppSettings.Lang() == "ar";
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize; Topmost = true; ShowInTaskbar = false;
        SizeToContent = SizeToContent.Height; Width = 430; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = kind == "timer" ? (ar ? "منبه التايمر" : "Timer alarm") : (ar ? "منبه التذكير" : "Reminder alarm");

        var body = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        var glyph = Ui.Icon(kind == "timer" ? Ui.Stopwatch : Ui.Bell, 25, Ui.On(Ui.AccentC));
        glyph.HorizontalAlignment = HorizontalAlignment.Center; glyph.VerticalAlignment = VerticalAlignment.Center;
        var icon = new Border
        {
            Width = 54, Height = 54, CornerRadius = new CornerRadius(Ui.R), Background = Ui.Accent,
            Child = new Grid { Children = { glyph } }, VerticalAlignment = VerticalAlignment.Center
        };
        head.Children.Add(icon);
        var words = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(Ui.Text(kind == "timer" ? (ar ? "الوقت خلص" : "Time is up") : (ar ? "تذكير" : "Reminder"), 20, Ui.Fg, true));
        if (!string.IsNullOrWhiteSpace(detail)) words.Children.Add(Ui.Text(detail!, 12, Ui.Dim));
        head.Children.Add(words);
        body.Children.Add(head);

        var clock = Ui.Text(ClockText(), 42, Ui.Accent, true);
        clock.HorizontalAlignment = HorizontalAlignment.Center; clock.Margin = new Thickness(0, 18, 0, 4);
        clock.FlowDirection = FlowDirection.LeftToRight;
        body.Children.Add(clock);
        var live = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        live.Tick += (_, _) => clock.Text = ClockText();
        live.Start();
        string ClockText() => DateTime.Now.ToString(AppSettings.Get("timeFmt", "12") == "24" ? "HH:mm:ss" : "h:mm:ss tt",
            CultureInfo.GetCultureInfo(AppSettings.Lang() == "ar" ? "ar-EG" : "en-US"));

        var name = Ui.Text(string.IsNullOrWhiteSpace(title) ? (kind == "timer" ? (ar ? "تايمر" : "Timer") : (ar ? "تذكير" : "Reminder")) : title, 22, Ui.Fg, true);
        name.HorizontalAlignment = HorizontalAlignment.Center; name.TextAlignment = TextAlignment.Center; name.Margin = new Thickness(0, 8, 0, 4);
        body.Children.Add(name);
        var hint = Ui.Text(ar ? "اضغط إيقاف لإسكات المنبه" : "Press stop to silence the alarm", 12, Ui.Dim);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        body.Children.Add(hint);

        var buttons = new UniformGrid
        {
            Columns = snooze != null ? 2 : 1, Rows = snooze != null ? 2 : 1,
            HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 15, 0, 0)
        };
        if (snooze != null)
        {
            foreach (var m in new[] { 5, 10, 15 })
            {
                int mins = m;
                buttons.Children.Add(Ui.Btn(Ui.Stopwatch, (ar ? "تأجيل " : "Snooze ") + mins, () => { try { snooze(mins); } finally { Close(); } }));
            }
        }
        buttons.Children.Add(Ui.Btn(Ui.Check, ar ? "إيقاف" : "Stop", Close, Ui.AccentHex));
        body.Children.Add(buttons);

        frame = new Border
        {
            Background = Ui.Panel, BorderBrush = Ui.Accent, BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(Ui.R), Padding = new Thickness(26, 24, 26, 26), Margin = new Thickness(20),
            Child = body,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 34, ShadowDepth = 6, Direction = 270, Opacity = 0.5, Color = Ui.AccentC }
        };
        Content = frame;

        // flash the colour only, so the border never resizes the card or shifts its contents
        flash.Tick += (_, _) => { hot = !hot; frame.BorderBrush = hot ? Ui.Accent : Ui.Edge; };
        flash.Start();
        Closed += (_, _) => { flash.Stop(); live.Stop(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }
}

public static class Alarms
{
    static readonly Dictionary<string, AlarmWindow> open = new();

    // key prevents the same timer/reminder from opening twice; snooze creates a new one later.
    public static void Raise(string key, string kind, string title, string? detail, Action<int>? snooze = null)
    {
        if (open.TryGetValue(key, out var existing)) { existing.Activate(); return; }
        var w = new AlarmWindow(kind, title, detail, snooze);
        open[key] = w;
        w.Closed += (_, _) => { open.Remove(key); if (open.Count == 0) AlarmSound.Stop(); };
        AlarmSound.StartLoop();
        w.Show();
        w.Activate();
    }

    public static void Preview(string kind, string title, string? detail, Action<int>? snooze = null)
        => Raise("preview:" + Guid.NewGuid().ToString("N"), kind, title, detail, snooze);
}
