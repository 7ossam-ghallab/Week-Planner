using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Web.WebView2.Core;
namespace WeekPlanner;

public partial class MainWindow : Window
{
    static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    readonly System.Windows.Forms.NotifyIcon tray = new();
    bool exiting;
    public static TopPopup? Island;
    System.Windows.Forms.ToolStripItem? trayOpen, trayExit;

    public MainWindow()
    {
        InitializeComponent(); AppDb.Init(); SetupTray();
        try { using var s = Application.GetResourceStream(new Uri("pack://application:,,,/calendar.ico"))?.Stream; if (s != null) Icon = System.Windows.Media.Imaging.BitmapFrame.Create(s); } catch { }
        Alerts.Balloon = (title, text) => { if (AppSettings.Get("balloon", true)) tray.ShowBalloonTip(6000, title, text, System.Windows.Forms.ToolTipIcon.Warning); };
        Alerts.Resolve = (id, status) => { using var db = new AppDb(); var q = db.QuickEvents.Find(id); if (q != null) { q.Status = status; db.SaveChanges(); if (status == "Confirmed") Toasts.Show(AppSettings.Lang() == "ar" ? "برافو، حضرت المعاد" : "Nice, appointment attended", q.Title, seconds: 5); } Push(); };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        timer.Tick += (_, _) => Tick(); timer.Start();
        Island = new TopPopup();
        TimeService.Changed += () => Web.CoreWebView2?.PostWebMessageAsJson("{\"push\":\"time\"}");
        NotesService.Changed += () => Web.CoreWebView2?.PostWebMessageAsJson("{\"push\":\"notes\"}");
        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        clock.Tick += (_, _) => TimeService.Check(); clock.Start();
        Loaded += async (_, _) => { if (Environment.GetCommandLineArgs().Contains("--tray")) Hide(); Tick(); await InitWeb(); };
    }

    void SetupTray()
    {
        var ar = AppSettings.Lang() == "ar";
        tray.Icon = System.Drawing.SystemIcons.Application;
        try { using var s = Application.GetResourceStream(new Uri("pack://application:,,,/calendar.ico"))?.Stream; if (s != null) tray.Icon = new System.Drawing.Icon(s); } catch { }
        tray.Text = "Week Planner"; tray.Visible = true;
        tray.DoubleClick += (_, _) => ShowMain();
        var menu = new System.Windows.Forms.ContextMenuStrip();
        trayOpen = menu.Items.Add(ar ? "فتح" : "Open", null, (_, _) => ShowMain());
        trayExit = menu.Items.Add(ar ? "خروج" : "Exit", null, (_, _) => { exiting = true; tray.Dispose(); System.Windows.Application.Current.Shutdown(); });
        tray.ContextMenuStrip = menu;
    }
    // called after a settings change so a language switch also updates the tray menu
    void RefreshTray()
    {
        bool ar = AppSettings.Lang() == "ar";
        if (trayOpen != null) trayOpen.Text = ar ? "فتح" : "Open";
        if (trayExit != null) trayExit.Text = ar ? "خروج" : "Exit";
    }
    public void ShowMain() { Show(); WindowState = WindowState.Normal; Activate(); }
    public async void OpenNotesView()
    {
        // Give the window/WebView a moment to become visible before scripting into the page.
        await Task.Delay(300);
        try { if (Web.CoreWebView2 != null) await Web.CoreWebView2.ExecuteScriptAsync("document.querySelector('#views button[data-v=notes]')?.click();"); }
        catch (Exception ex) { App.Log(ex); }
    }
    public async void OpenRemindersView()
    {
        await Task.Delay(300);
        try { if (Web.CoreWebView2 != null) await Web.CoreWebView2.ExecuteScriptAsync("document.querySelector('#views button[data-v=reminders]')?.click();"); }
        catch (Exception ex) { App.Log(ex); }
    }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // By default closing the window only hides it to the tray. With "Quit completely on
        // close" enabled in Settings, the X button (and Alt+F4) shut the app down for real,
        // so nothing keeps running in the background.
        if (!exiting && !AppSettings.Get("quitOnClose", false)) { e.Cancel = true; Hide(); }
        else { exiting = true; tray.Dispose(); }
        base.OnClosing(e);
    }

    // In dev the wwwroot folder sits beside the exe. In the single-file release exe there is
    // no folder beside it (content is not extracted to a real folder WebView2 can map), so the
    // embedded copy is extracted under the data folder on first run and mapped from there.
    static string WebRoot()
    {
        var dev = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        if (File.Exists(Path.Combine(dev, "index.html"))) return dev;
        var dest = Path.Combine(Backup.DataDir, "wwwroot");
        var asm = typeof(MainWindow).Assembly;
        foreach (var name in asm.GetManifestResourceNames())
        {
            if (!name.StartsWith("wwwroot/", StringComparison.Ordinal)) continue;
            var rel = name["wwwroot/".Length..].Replace('/', Path.DirectorySeparatorChar);
            var path = Path.Combine(dest, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var s = asm.GetManifestResourceStream(name);
            if (s == null) continue;
            using var f = File.Create(path);
            s.CopyTo(f);
        }
        return dest;
    }

    async Task InitWeb()
    {
        bool ar = AppSettings.Lang() == "ar";
        try
        {
            await Web.EnsureCoreWebView2Async();
            Web.CoreWebView2.SetVirtualHostNameToFolderMapping("app.local", WebRoot(), CoreWebView2HostResourceAccessKind.Allow);
            Web.CoreWebView2.WebMessageReceived += OnMessage;
            // links never navigate inside the app: they open in the default browser
            Web.CoreWebView2.NewWindowRequested += (_, a) => { a.Handled = true; OpenUrl(a.Uri); };
            Web.CoreWebView2.NavigationStarting += (_, a) => { if (!a.Uri.StartsWith("https://app.local/", StringComparison.OrdinalIgnoreCase)) { a.Cancel = true; OpenUrl(a.Uri); } };
            Web.CoreWebView2.Navigate("https://app.local/index.html");
        }
        catch (WebView2RuntimeNotFoundException)
        {
            // Self-contained builds bundle .NET but not the WebView2 Evergreen runtime.
            var go = MessageBox.Show(ar
                ? "مكتبة WebView2 مش متثبتة على الجهاز، والبرنامج مش هيشتغل من غيرها.\n\nأفتح صفحة تنزيلها الرسمية دلوقتي؟ (التثبيت بياخد حوالي دقيقة)"
                : "The Microsoft Edge WebView2 Runtime is not installed on this PC, and the app cannot run without it.\n\nOpen the official download page now? (Installation takes about a minute)",
                "WeekPlanner", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (go == MessageBoxResult.Yes) OpenUrl("https://developer.microsoft.com/en-us/microsoft-edge/webview2/#downloadsection");
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            App.Log(ex);
            MessageBox.Show(ar
                ? "حصلت مشكلة في تشغيل واجهة البرنامج. جرّب تقفل البرنامج وتفتحه تاني، ولو المشكلة فضلت ابعت ملف errors.log من مجلد بيانات البرنامج."
                : "The app interface failed to start. Try closing and reopening the app; if it keeps happening, please send the errors.log file from the app's data folder.",
                "WeekPlanner", MessageBoxButton.OK, MessageBoxImage.Warning);
            Application.Current.Shutdown();
        }
    }
    void Push() => Web.CoreWebView2?.PostWebMessageAsJson("{\"push\":\"reload\"}");

    // Pending -> (15 min before) Warned -> (time passed) Missed -> Confirmed | Skipped.
    // Also runs at startup, so events that passed while the app/PC was off turn red.
    void Tick()
    {
        if (!AppSettings.Get("alertsOn", true)) return;
        int lead = AppSettings.Get("leadMin", 15), rep = AppSettings.Get("repeat", 0); bool sound = AppSettings.Get("sound", true);
        using var db = new AppDb(); var now = DateTime.Now; var lang = AppSettings.Lang(); bool changed = false;
        var rows = (from q in db.QuickEvents join b in db.Blocks on q.BlockId equals b.Id
                    where b.Status != "Cancelled" && (q.Status == "Pending" || q.Status == "Warned" || q.Status == "Missed")
                    select new { q, b.Date }).ToList();
        foreach (var r in rows)
        {
            var due = DateTime.ParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddMinutes(r.q.TimeMin);
            if (now >= due) { if (r.q.Status != "Missed") { r.q.Status = "Missed"; changed = true; } Alerts.Show(r.q, "Missed", lang, sound, rep); }
            else if (now >= due.AddMinutes(-lead)) { if (r.q.Status == "Pending") { r.q.Status = "Warned"; changed = true; } Alerts.Show(r.q, "Warned", lang, sound, rep); }
        }
        if (changed) { db.SaveChanges(); Push(); }
    }

    // JS -> C#:  { id, action, data }   C# -> JS:  { id, result }  or  { push }
    void OnMessage(object? s, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var doc = JsonDocument.Parse(e.WebMessageAsJson);
        var id = doc.RootElement.GetProperty("id").GetInt32();
        var data = doc.RootElement.GetProperty("data");
        object? result;
        try { result = doc.RootElement.GetProperty("action").GetString() switch
        {
            "getRange" => GetRange(data.GetProperty("start").GetString()!, data.GetProperty("end").GetString()!),
            "getStats" => GetStats(data.GetProperty("start").GetString()!, data.GetProperty("end").GetString()!),
            "saveType" => SaveType(data),
            "setBlockState" => SetBlockState(data),
            "testAlert" => TestAlert(data.GetProperty("kind").GetString()!),
            "deleteType" => DeleteType(data.GetProperty("id").GetInt32()),
            "saveSubcategory" => SaveSubcategory(data),
            "deleteSubcategory" => DeleteSubcategory(data.GetProperty("id").GetInt32()),
            "addBlock" => AddBlock(data),
            "updateBlock" => UpdateBlock(data),
            "deleteBlock" => DeleteBlock(data.GetProperty("id").GetInt32()),
            "saveEvent" => SaveEvent(data),
            "deleteEvent" => DeleteEvent(data.GetProperty("id").GetInt32()),
            "getSettings" => AppSettings.Load(),
            "getTime" => TimeService.Snapshot(),
            "getNotes" => NotesService.Snapshot(data.TryGetProperty("query", out var nq) ? nq.GetString() : null),
            "addNote" => NotesService.Add(data.TryGetProperty("title", out var nt) ? nt.GetString() ?? "" : "", data.TryGetProperty("body", out var nb) ? nb.GetString() ?? "" : ""),
            "setNoteIsland" => NotesService.SetIsland(data.GetProperty("id").GetInt32(), data.GetProperty("island").GetBoolean()),
            "updateNote" => NotesService.Update(data.GetProperty("id").GetInt32(),
                data.TryGetProperty("title", out var ut) ? ut.GetString() ?? "" : "",
                data.TryGetProperty("body", out var ub) ? ub.GetString() ?? "" : "",
                data.TryGetProperty("pinned", out var up) && (up.ValueKind == JsonValueKind.True || up.ValueKind == JsonValueKind.False) ? up.GetBoolean() : null),
            "deleteNote" => NotesService.Delete(data.GetProperty("id").GetInt32()),
            "timerStart" => Done(() => TimeService.Start(data.GetProperty("title").GetString() ?? "", data.GetProperty("minutes").GetInt32() * 60)),
            "timerPause" => Done(() => TimeService.Act(data.GetProperty("id").GetInt32(), "Pause")),
            "timerResume" => Done(() => TimeService.Act(data.GetProperty("id").GetInt32(), "Resume")),
            "timerStop" => Done(() => TimeService.Act(data.GetProperty("id").GetInt32(), "Stop")),
            "timerDelete" => Done(() => TimeService.DeleteTimer(data.GetProperty("id").GetInt32())),
            "reminderAdd" => Done(() => TimeService.Remind(data.GetProperty("title").GetString() ?? "", data.GetProperty("dueAt").GetInt64(), data.TryGetProperty("fast", out var f) && f.GetBoolean())),
            "reminderDone" => Done(() => TimeService.DoneReminder(data.GetProperty("id").GetInt32())),
            "reminderCancel" => Done(() => TimeService.CancelReminder(data.GetProperty("id").GetInt32())),
            "reminderDelete" => Done(() => TimeService.DeleteReminder(data.GetProperty("id").GetInt32())),
            "saveSettings" => Save(data),
            "previewIsland" => Done(() => Island?.Preview(data.TryGetProperty("id", out var iv) ? iv.GetString() : null)),
            "openUrl" => OpenUrl(data.GetProperty("url").GetString()),
            "openDataFolder" => Done(() => Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Backup.DataDir}\"") { UseShellExecute = true })),
            "exportData" => ExportData(),
            "importData" => ImportData(),
            _ => null
        }; }
        catch (Exception ex) { App.Log(ex); result = false; }
        Web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { id, result }, J));
    }

    static object Done(Action a) { a(); return true; }
    object Save(JsonElement d) { AppSettings.Save(d); RefreshTray(); return true; }

    // only http(s) and mailto links are ever handed to the shell
    static object OpenUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https" or "mailto")) return false;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); return true; }
        catch (Exception ex) { App.Log(ex); return false; }
    }

    object ExportData()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "WeekPlanner backup (*.json)|*.json", DefaultExt = ".json", FileName = $"WeekPlanner-backup-{DateTime.Now:yyyy-MM-dd}.json" };
        if (dlg.ShowDialog(this) != true) return new { ok = false, cancelled = true };
        File.WriteAllText(dlg.FileName, Backup.Build(), new System.Text.UTF8Encoding(false));
        return new { ok = true, cancelled = false };
    }

    object ImportData()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "WeekPlanner backup (*.json)|*.json|All files|*.*" };
        if (dlg.ShowDialog(this) != true) return new { ok = false, cancelled = true };
        try
        {
            if (!Backup.Restore(File.ReadAllText(dlg.FileName))) return new { ok = false, cancelled = false };
            RefreshTray(); Push();
            return new { ok = true, cancelled = false };
        }
        catch (Exception ex) { App.Log(ex); return new { ok = false, cancelled = false }; }
    }

    static object GetRange(string start, string end)
    {
        using var db = new AppDb();
        var blocks = db.Blocks.Where(b => b.Date.CompareTo(start) >= 0 && b.Date.CompareTo(end) <= 0).ToList();
        var ids = blocks.Select(b => b.Id).ToList();
        long from = new DateTimeOffset(DateTime.ParseExact(start, "yyyy-MM-dd", CultureInfo.InvariantCulture)).ToUnixTimeMilliseconds();
        long to = new DateTimeOffset(DateTime.ParseExact(end, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1)).ToUnixTimeMilliseconds();
        var reminders = db.Reminders.Where(r => r.Status != "Cancelled" && r.DueAt >= from && r.DueAt < to).ToList();
        return new { types = db.BlockTypes.ToList(), subs = db.BlockSubcategories.ToList(), blocks, events = db.QuickEvents.Where(q => ids.Contains(q.BlockId)).ToList(), reminders };
    }

    // Data for the dedicated statistics page (blocks, appointments + timer focus inside the range).
    static object GetStats(string start, string end)
    {
        using var db = new AppDb();
        var blocks = db.Blocks.Where(b => b.Date.CompareTo(start) >= 0 && b.Date.CompareTo(end) <= 0).AsNoTracking().ToList();
        var ids = blocks.Select(b => b.Id).ToList();
        var events = db.QuickEvents.Where(q => ids.Contains(q.BlockId)).AsNoTracking().ToList();
        long from = new DateTimeOffset(DateTime.ParseExact(start, "yyyy-MM-dd", CultureInfo.InvariantCulture)).ToUnixTimeMilliseconds();
        long to = new DateTimeOffset(DateTime.ParseExact(end, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1)).ToUnixTimeMilliseconds();
        var timers = db.Timers.Where(t => t.CreatedAt >= from && t.CreatedAt < to).AsNoTracking().ToList();
        return new { types = db.BlockTypes.AsNoTracking().ToList(), subs = db.BlockSubcategories.AsNoTracking().ToList(), blocks, events, timers };
    }

    // A subcategory only counts when it exists and belongs to the block's type; otherwise none.
    static int ValidSub(AppDb db, int subId, int typeId) =>
        subId > 0 && db.BlockSubcategories.Any(s => s.Id == subId && s.TypeId == typeId) ? subId : 0;

    static object AddBlock(JsonElement d)
    {
        using var db = new AppDb();
        int typeId = d.GetProperty("typeId").GetInt32();
        var b = new Block { TypeId = typeId, SubId = ValidSub(db, d.TryGetProperty("subId", out var sb) ? sb.GetInt32() : 0, typeId), Date = d.GetProperty("date").GetString()!,
            StartMin = d.GetProperty("startMin").GetInt32(), EndMin = d.GetProperty("endMin").GetInt32() };
        db.Blocks.Add(b); db.SaveChanges();
        return b;
    }

    static object UpdateBlock(JsonElement d)
    {
        using var db = new AppDb();
        var b = db.Blocks.Find(d.GetProperty("id").GetInt32());
        if (b == null) return false;
        int oldS = b.StartMin, oldLen = b.EndMin - b.StartMin; string oldDate = b.Date, oldStatus = b.Status;
        b.Date = d.GetProperty("date").GetString()!;
        b.StartMin = d.GetProperty("startMin").GetInt32();
        b.EndMin = d.GetProperty("endMin").GetInt32();
        if (d.TryGetProperty("typeId", out var ti)) b.TypeId = ti.GetInt32();
        if (d.TryGetProperty("subId", out var sb)) b.SubId = ValidSub(db, sb.GetInt32(), b.TypeId);
        if (d.TryGetProperty("status", out var st)) b.Status = st.GetString() ?? "Planned";
        if (d.TryGetProperty("notes", out var nt)) b.Notes = nt.GetString() ?? "";
        // Moving a block moves its quick events with it (and re-arms them)
        if ((b.Date != oldDate || b.StartMin != oldS) && b.EndMin - b.StartMin == oldLen)
            foreach (var q in db.QuickEvents.Where(q => q.BlockId == b.Id).ToList()) {
                q.TimeMin += b.StartMin - oldS;
                // attended/skipped stays that way unless the new time is still ahead
                bool ahead = DateTime.ParseExact(b.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddMinutes(q.TimeMin) > DateTime.Now;
                if (ahead || q.Status is not ("Confirmed" or "Skipped")) q.Status = "Pending";
                Alerts.Close(q.Id);
            }
        db.SaveChanges();
        if (b.Status == "Cancelled") foreach (var q in db.QuickEvents.Where(q => q.BlockId == b.Id).ToList()) Alerts.Close(q.Id);
        if (b.Status == "Done" && oldStatus != "Done") Toasts.Show(AppSettings.Lang() == "ar" ? "برافو، خلصت المهمة" : "Nice, task done", Ui.TypeName(db.BlockTypes.Find(b.TypeId)?.Name ?? ""), seconds: 5);
        return true;
    }

    static object DeleteBlock(int id)
    {
        using var db = new AppDb();
        var evs = db.QuickEvents.Where(q => q.BlockId == id).ToList();
        foreach (var q in evs) Alerts.Close(q.Id);
        db.QuickEvents.RemoveRange(evs);
        var b = db.Blocks.Find(id);
        if (b != null) db.Blocks.Remove(b);
        db.SaveChanges();
        return true;
    }

    static object SaveEvent(JsonElement d)
    {
        using var db = new AppDb();
        int id = d.GetProperty("id").GetInt32();
        int bid = d.GetProperty("blockId").GetInt32(), tm = d.GetProperty("timeMin").GetInt32(), du = d.GetProperty("durationMin").GetInt32();
        var date = db.Blocks.Find(bid)?.Date;
        // no two appointments may overlap on the same day
        if (db.QuickEvents.Any(x => x.Id != id && x.TimeMin < tm + du && x.TimeMin + x.DurationMin > tm && db.Blocks.Any(b2 => b2.Id == x.BlockId && b2.Date == date))) return false;
        var q = id == 0 ? new QuickEvent() : db.QuickEvents.Find(id)!;
        if (id == 0) db.QuickEvents.Add(q);
        if (id == 0 || q.TimeMin != tm) q.Status = "Pending";
        q.BlockId = d.GetProperty("blockId").GetInt32();
        q.TimeMin = d.GetProperty("timeMin").GetInt32();
        q.DurationMin = d.GetProperty("durationMin").GetInt32();
        q.Title = d.GetProperty("title").GetString() ?? "";
        db.SaveChanges(); Alerts.Close(q.Id);
        return q;
    }

    static object DeleteEvent(int id)
    {
        using var db = new AppDb();
        var q = db.QuickEvents.Find(id);
        if (q != null) { db.QuickEvents.Remove(q); db.SaveChanges(); }
        Alerts.Close(id);
        return true;
    }

    static object SaveType(JsonElement d)
    {
        using var db = new AppDb();
        int id = d.GetProperty("id").GetInt32();
        var t = id == 0 ? new BlockType() : db.BlockTypes.Find(id)!;
        if (id == 0) db.BlockTypes.Add(t);
        t.Name = d.GetProperty("name").GetString() ?? "";
        t.Color = d.GetProperty("color").GetString() ?? "#888888";
        t.Icon = d.TryGetProperty("icon", out var icon) ? (icon.GetString() ?? "calendar-clock") : (t.Icon ?? "calendar-clock");
        db.SaveChanges();
        return t;
    }

    // A type that still has blocks can't be deleted (returns false)
    static object DeleteType(int id)
    {
        using var db = new AppDb();
        if (db.Blocks.Any(b => b.TypeId == id)) return false;
        var t = db.BlockTypes.Find(id);
        if (t != null) { db.BlockSubcategories.RemoveRange(db.BlockSubcategories.Where(s => s.TypeId == id)); db.BlockTypes.Remove(t); db.SaveChanges(); }
        return true;
    }

    static object SaveSubcategory(JsonElement d)
    {
        int id = d.GetProperty("id").GetInt32(), typeId = d.GetProperty("typeId").GetInt32();
        string name = (d.GetProperty("name").GetString() ?? "").Trim();
        if (name == "") return false;
        using var db = new AppDb();
        if (!db.BlockTypes.Any(t => t.Id == typeId)) return false;
        var s = id == 0 ? new BlockSubcategory { TypeId = typeId } : db.BlockSubcategories.Find(id);
        if (s == null) return false;
        if (id == 0) db.BlockSubcategories.Add(s);
        s.Name = name;
        db.SaveChanges();
        return s;
    }

    // A subcategory that still has blocks can't be deleted (returns false)
    static object DeleteSubcategory(int id)
    {
        using var db = new AppDb();
        if (db.Blocks.Any(b => b.SubId == id)) return false;
        var s = db.BlockSubcategories.Find(id);
        if (s != null) { db.BlockSubcategories.Remove(s); db.SaveChanges(); }
        return true;
    }

    // Exact restore of one block + its appointments (used by undo/redo). state == null deletes the block.
    static object SetBlockState(JsonElement d)
    {
        int id = d.GetProperty("id").GetInt32(); var st = d.GetProperty("state");
        using var db = new AppDb();
        var old = db.QuickEvents.Where(q => q.BlockId == id).ToList();
        foreach (var q in old) Alerts.Close(q.Id);
        db.QuickEvents.RemoveRange(old); db.SaveChanges();
        var b = db.Blocks.Find(id);
        if (st.ValueKind == JsonValueKind.Null) { if (b != null) { db.Blocks.Remove(b); db.SaveChanges(); } return true; }
        var bj = st.GetProperty("block");
        if (b == null) { b = new Block { Id = id }; db.Blocks.Add(b); }
        b.TypeId = bj.GetProperty("typeId").GetInt32(); b.SubId = ValidSub(db, bj.TryGetProperty("subId", out var sb) ? sb.GetInt32() : 0, b.TypeId); b.Date = bj.GetProperty("date").GetString()!;
        b.StartMin = bj.GetProperty("startMin").GetInt32(); b.EndMin = bj.GetProperty("endMin").GetInt32();
        b.Notes = bj.GetProperty("notes").GetString() ?? ""; b.Status = bj.GetProperty("status").GetString() ?? "Planned";
        foreach (var e in st.GetProperty("events").EnumerateArray())
            db.QuickEvents.Add(new QuickEvent { Id = e.GetProperty("id").GetInt32(), BlockId = id, TimeMin = e.GetProperty("timeMin").GetInt32(),
                DurationMin = e.GetProperty("durationMin").GetInt32(), Title = e.GetProperty("title").GetString() ?? "", Status = e.GetProperty("status").GetString() ?? "Pending" });
        db.SaveChanges();
        return true;
    }

    static object TestAlert(string kind)
    {
        var now = DateTime.Now; var lang = AppSettings.Lang(); bool ar = lang == "ar";
        if (kind == "Island") { Island?.Preview(); return true; }
        if (kind == "Done") { Toasts.Show(ar ? "برافو، خلصت" : "Done", ar ? "تجربة التنبيه" : "Test alert"); return true; }
        if (kind == "Fast") { Toasts.Show(ar ? "تذكير سريع" : "Fast reminder", ar ? "تجربة التنبيه" : "Test alert", Ui.AccentHex); return true; }
        if (kind == "TimerAlarm") { Alarms.Preview("timer", ar ? "تجربة منبه التايمر" : "Timer alarm test", ar ? "منبه التايمر" : "Timer alarm", m => TimeService.Start(ar ? "تجربة" : "Test", m * 60)); return true; }
        if (kind == "ReminderAlarm") { Alarms.Preview("reminder", ar ? "تجربة منبه التذكير" : "Reminder alarm test", ar ? "تذكير" : "Reminder", m => TimeService.Remind(ar ? "تجربة" : "Test", TimeService.Now + m * 60000L, true)); return true; }
        var q = new QuickEvent { Id = kind == "Missed" ? -2 : -1, Title = lang == "ar" ? "تجربة التنبيه" : "Test alert", TimeMin = now.Hour * 60 + now.Minute };
        Alerts.Close(q.Id); Alerts.Show(q, kind, lang, AppSettings.Get("sound", true), 0);
        return true;
    }
}
