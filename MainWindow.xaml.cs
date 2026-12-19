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
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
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
    public void ReloadBlocks() => Push();

    // Block automation: a Planned block becomes Doing when its time starts. When a Doing
    // block reaches its end time, ask whether to extend it, keep it as finished, or cancel it.
    // "Live" blocks started from the island grow with the current time until finished, and
    // are closed automatically as soon as the next scheduled block starts.
    void Tick()
    {
        using var db = new AppDb();
        var now = DateTime.Now;
        var today = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        int nm = now.Hour * 60 + now.Minute;
        bool changed = false;

        // Close any live block left open from a previous day.
        foreach (var old in db.Blocks.Where(b => b.Live && b.Status == "Doing" && b.Date != today).ToList())
        {
            old.Live = false; old.Status = "Done";
            if (string.CompareOrdinal(old.Date, today) < 0) old.EndMin = 1440;
            changed = true;
        }

        var starting = db.Blocks.Where(b => b.Date == today && b.Status == "Planned" && b.StartMin <= nm && b.EndMin > nm)
            .OrderBy(b => b.StartMin).ToList();
        foreach (var s in starting)
        {
            // A new scheduled block closes the live block being worked on, right where the new one starts.
            foreach (var lb in db.Blocks.Where(b => b.Live && b.Status == "Doing" && b.Date == today && b.Id != s.Id).ToList())
            {
                if (lb.StartMin > s.StartMin) continue;
                lb.Live = false; lb.Status = "Done";
                lb.EndMin = Math.Min(1440, Math.Max(lb.StartMin + 1, Math.Min(s.StartMin, nm)));
                changed = true;
            }
            s.Status = "Doing"; changed = true;
        }

        // Live blocks keep expanding with the clock until they are finished or displaced.
        foreach (var lb in db.Blocks.Where(b => b.Live && b.Status == "Doing" && b.Date == today).ToList())
        {
            int target = Math.Min(1440, Math.Max(lb.StartMin + 1, nm));
            if (lb.EndMin != target) { lb.EndMin = target; changed = true; }
        }
        if (changed) db.SaveChanges();

        // Include yesterday so a block ending at 24:00 still prompts just after midnight.
        var since = now.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var ended = db.Blocks.AsNoTracking().Where(b => b.Date.CompareTo(since) >= 0 && b.Status == "Doing")
            .ToList().Where(b => !b.Live && DateTime.ParseExact(b.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddMinutes(b.EndMin) <= now)
            .OrderBy(b => b.Date).ThenBy(b => b.EndMin).ToList();
        if (changed) Push();
        foreach (var b in ended) AskBlockEnd(b);
    }

    void AskBlockEnd(Block b)
    {
        if (Alerts.IsBlockPromptOpen(b.Id)) return;
        bool ar = AppSettings.Lang() == "ar";
        using var db = new AppDb();
        var tp = db.BlockTypes.Find(b.TypeId);
        var sub = b.SubId == 0 ? null : db.BlockSubcategories.Find(b.SubId)?.Name;
        string title = tp == null ? (ar ? "بلوك" : "Block") : Ui.TypeName(tp.Name) + (string.IsNullOrWhiteSpace(sub) ? "" : " · " + sub);
        var ci = CultureInfo.GetCultureInfo(ar ? "ar-EG" : "en-US");
        var tf = AppSettings.Get("timeFmt", "12") == "24" ? "HH:mm" : "t";
        string When(int m) => DateTime.Today.AddMinutes(m).ToString(tf, ci);
        string detail = $"{When(b.StartMin)} – {When(b.EndMin)}";
        int nowMin = DateTime.Now.Hour * 60 + DateTime.Now.Minute;
        int maxExtend = Math.Max(0, 1440 - Math.Max(b.EndMin, nowMin));
        int id = b.Id;
        Alerts.AskBlockEnd(id, title, detail, maxExtend, ar,
            extend: min =>
            {
                using var d = new AppDb(); var blk = d.Blocks.Find(id); if (blk == null) return;
                int from = Math.Max(blk.EndMin, DateTime.Now.Hour * 60 + DateTime.Now.Minute);
                blk.EndMin = Math.Min(1440, from + min);
                blk.Status = "Doing"; d.SaveChanges(); Push();
            },
            keep: () =>
            {
                using var d = new AppDb(); var blk = d.Blocks.Find(id); if (blk == null) return;
                blk.Status = "Done"; d.SaveChanges(); Push();
            },
            cancel: () =>
            {
                using var d = new AppDb(); var blk = d.Blocks.Find(id); if (blk == null) return;
                blk.Status = "Cancelled"; d.SaveChanges(); Push();
            });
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
            "copyBlock" => CopyBlock(data),
            "updateBlock" => UpdateBlock(data),
            "deleteBlock" => DeleteBlock(data.GetProperty("id").GetInt32()),
            "getSettings" => AppSettings.Load(),
            "getTime" => TimeService.Snapshot(),
            "getNotes" => NotesService.Snapshot(data.TryGetProperty("query", out var nq) ? nq.GetString() : null),
            "addNote" => NotesService.Add(data.TryGetProperty("title", out var nt) ? nt.GetString() ?? "" : "", data.TryGetProperty("body", out var nb) ? nb.GetString() ?? "" : "", data.TryGetProperty("color", out var nc) ? nc.GetString() : null),
            "setNoteIsland" => NotesService.SetIsland(data.GetProperty("id").GetInt32(), data.GetProperty("island").GetBoolean()),
            "openNoteWindow" => OpenNoteWindowFromWeb(data.GetProperty("id").GetInt32()),
            "updateNote" => NotesService.Update(data.GetProperty("id").GetInt32(),
                data.TryGetProperty("title", out var ut) ? ut.GetString() ?? "" : "",
                data.TryGetProperty("body", out var ub) ? ub.GetString() ?? "" : "",
                data.TryGetProperty("pinned", out var up) && (up.ValueKind == JsonValueKind.True || up.ValueKind == JsonValueKind.False) ? up.GetBoolean() : null,
                data.TryGetProperty("color", out var uc) && uc.ValueKind == JsonValueKind.String ? uc.GetString() : null),
            "deleteNote" => NotesService.Delete(data.GetProperty("id").GetInt32()),
            "timerStart" => Done(() => TimeService.Start(data.GetProperty("title").GetString() ?? "", data.GetProperty("minutes").GetInt32() * 60)),
            "timerPause" => Done(() => TimeService.Act(data.GetProperty("id").GetInt32(), "Pause")),
            "timerResume" => Done(() => TimeService.Act(data.GetProperty("id").GetInt32(), "Resume")),
            "timerStop" => Done(() => TimeService.Act(data.GetProperty("id").GetInt32(), "Stop")),
            "timerDelete" => Done(() => TimeService.DeleteTimer(data.GetProperty("id").GetInt32())),
            "timerUpdate" => TimeService.EditTimer(data.GetProperty("id").GetInt32(), data.GetProperty("title").GetString() ?? "", data.GetProperty("minutes").GetInt32()),
            "reminderAdd" => Done(() => TimeService.Remind(data.GetProperty("title").GetString() ?? "", data.GetProperty("dueAt").GetInt64(), data.TryGetProperty("fast", out var f) && f.GetBoolean())),
            "reminderUpdate" => TimeService.EditReminder(data.GetProperty("id").GetInt32(), data.GetProperty("title").GetString() ?? "", data.GetProperty("dueAt").GetInt64()),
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
    static object OpenNoteWindowFromWeb(int id)
    {
        var n = NotesService.Get(id);
        if (n == null) return false;
        NoteViewerWindow.Open(n);
        return true;
    }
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
        long from = new DateTimeOffset(DateTime.ParseExact(start, "yyyy-MM-dd", CultureInfo.InvariantCulture)).ToUnixTimeMilliseconds();
        long to = new DateTimeOffset(DateTime.ParseExact(end, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1)).ToUnixTimeMilliseconds();
        var reminders = db.Reminders.Where(r => r.Status != "Cancelled" && r.DueAt >= from && r.DueAt < to).ToList();
        return new { types = db.BlockTypes.ToList(), subs = db.BlockSubcategories.ToList(), blocks, reminders };
    }

    // Data for the dedicated statistics page (blocks + timer focus inside the range).
    static object GetStats(string start, string end)
    {
        using var db = new AppDb();
        var blocks = db.Blocks.Where(b => b.Date.CompareTo(start) >= 0 && b.Date.CompareTo(end) <= 0).AsNoTracking().ToList();
        long from = new DateTimeOffset(DateTime.ParseExact(start, "yyyy-MM-dd", CultureInfo.InvariantCulture)).ToUnixTimeMilliseconds();
        long to = new DateTimeOffset(DateTime.ParseExact(end, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1)).ToUnixTimeMilliseconds();
        var timers = db.Timers.Where(t => t.CreatedAt >= from && t.CreatedAt < to).AsNoTracking().ToList();
        return new { types = db.BlockTypes.AsNoTracking().ToList(), subs = db.BlockSubcategories.AsNoTracking().ToList(), blocks, timers };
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

    // Shift-drag copy: duplicate a block's type, subcategory and notes at another time/day as a fresh planned block.
    static object CopyBlock(JsonElement d)
    {
        using var db = new AppDb();
        var src = db.Blocks.Find(d.GetProperty("sourceId").GetInt32());
        if (src == null) return false;
        var b = new Block
        {
            TypeId = src.TypeId, SubId = ValidSub(db, src.SubId, src.TypeId), Title = src.Title,
            Date = d.GetProperty("date").GetString()!, StartMin = d.GetProperty("startMin").GetInt32(), EndMin = d.GetProperty("endMin").GetInt32(),
            Notes = src.Notes, Status = "Planned"
        };
        db.Blocks.Add(b); db.SaveChanges();
        return b;
    }

    static object UpdateBlock(JsonElement d)
    {
        using var db = new AppDb();
        var b = db.Blocks.Find(d.GetProperty("id").GetInt32());
        if (b == null) return false;
        string oldStatus = b.Status;
        Alerts.CloseBlockPrompt(b.Id);
        b.Date = d.GetProperty("date").GetString()!;
        b.StartMin = d.GetProperty("startMin").GetInt32();
        b.EndMin = d.GetProperty("endMin").GetInt32();
        if (d.TryGetProperty("typeId", out var ti)) b.TypeId = ti.GetInt32();
        if (d.TryGetProperty("subId", out var sb)) b.SubId = ValidSub(db, sb.GetInt32(), b.TypeId);
        if (d.TryGetProperty("title", out var tt)) b.Title = tt.GetString() ?? "";
        if (d.TryGetProperty("status", out var st)) b.Status = st.GetString() ?? "Planned";
        if (d.TryGetProperty("notes", out var nt)) b.Notes = nt.GetString() ?? "";
        b.Live = d.TryGetProperty("live", out var lv) && lv.ValueKind == JsonValueKind.True;
        db.SaveChanges();
        if (b.Status == "Done" && oldStatus != "Done") Toasts.Show(AppSettings.Lang() == "ar" ? "برافو، خلصت المهمة" : "Nice, task done", Ui.TypeName(db.BlockTypes.Find(b.TypeId)?.Name ?? ""), seconds: 5);
        return true;
    }

    static object DeleteBlock(int id)
    {
        using var db = new AppDb();
        Alerts.CloseBlockPrompt(id);
        var b = db.Blocks.Find(id);
        if (b != null) db.Blocks.Remove(b);
        db.SaveChanges();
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

    // Exact restore of one block (used by undo/redo). state == null deletes the block.
    static object SetBlockState(JsonElement d)
    {
        int id = d.GetProperty("id").GetInt32(); var st = d.GetProperty("state");
        using var db = new AppDb();
        Alerts.CloseBlockPrompt(id);
        var b = db.Blocks.Find(id);
        if (st.ValueKind == JsonValueKind.Null) { if (b != null) { db.Blocks.Remove(b); db.SaveChanges(); } return true; }
        var bj = st.GetProperty("block");
        if (b == null) { b = new Block { Id = id }; db.Blocks.Add(b); }
        b.TypeId = bj.GetProperty("typeId").GetInt32(); b.SubId = ValidSub(db, bj.TryGetProperty("subId", out var sb) ? sb.GetInt32() : 0, b.TypeId); b.Date = bj.GetProperty("date").GetString()!;
        b.Title = bj.TryGetProperty("title", out var bt) ? bt.GetString() ?? "" : "";
        b.StartMin = bj.GetProperty("startMin").GetInt32(); b.EndMin = bj.GetProperty("endMin").GetInt32();
        b.Notes = bj.GetProperty("notes").GetString() ?? ""; b.Status = bj.GetProperty("status").GetString() ?? "Planned";
        b.Live = bj.TryGetProperty("live", out var bl) && bl.ValueKind == JsonValueKind.True;
        db.SaveChanges();
        return true;
    }

    static object TestAlert(string kind)
    {
        bool ar = AppSettings.Lang() == "ar";
        if (kind == "Island") { Island?.Preview(); return true; }
        if (kind == "Done") { Toasts.Show(ar ? "برافو، خلصت" : "Done", ar ? "تجربة التنبيه" : "Test alert"); return true; }
        if (kind == "Fast") { Toasts.Show(ar ? "تذكير سريع" : "Fast reminder", ar ? "تجربة التنبيه" : "Test alert", Ui.AccentHex); return true; }
        if (kind == "TimerAlarm") { Alarms.Preview("timer", ar ? "تجربة منبه التايمر" : "Timer alarm test", ar ? "منبه التايمر" : "Timer alarm", m => TimeService.Start(ar ? "تجربة" : "Test", m * 60)); return true; }
        if (kind == "ReminderAlarm") { Alarms.Preview("reminder", ar ? "تجربة منبه التذكير" : "Reminder alarm test", ar ? "تذكير" : "Reminder", m => TimeService.Remind(ar ? "تجربة" : "Test", TimeService.Now + m * 60000L, true)); return true; }
        return true;
    }
}
