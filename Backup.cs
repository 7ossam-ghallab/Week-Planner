using System.IO;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
namespace WeekPlanner;

// Export / import of everything the app stores locally (blocks, types, appointments, timers, reminders, settings)
public static class Backup
{
    static readonly JsonSerializerOptions Opt = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, WriteIndented = true };
    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WeekPlanner");

    public static string Build()
    {
        using var db = new AppDb();
        var data = new
        {
            app = "WeekPlanner", version = 2, exportedAt = DateTime.Now.ToString("o"), settings = AppSettings.Load(),
            types = db.BlockTypes.ToList(), blocks = db.Blocks.ToList(), events = db.QuickEvents.ToList(),
            timers = db.Timers.ToList(), timerLogs = db.TimerLogs.ToList(), reminders = db.Reminders.ToList(), notes = db.Notes.ToList()
        };
        return JsonSerializer.Serialize(data, Opt);
    }

    // Replaces ALL current data with the file's content. A safety copy of the current data is written first.
    public static bool Restore(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("app", out var app) || app.GetString() != "WeekPlanner") return false;
        List<T> L<T>(string name) => root.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Array ? JsonSerializer.Deserialize<List<T>>(e.GetRawText(), Opt) ?? new List<T>() : new List<T>();
        var types = L<BlockType>("types"); var blocks = L<Block>("blocks"); var events = L<QuickEvent>("events");
        var timers = L<TimerItem>("timers"); var logs = L<TimerLog>("timerLogs"); var reminders = L<Reminder>("reminders"); var notes = L<Note>("notes");

        var dir = Path.Combine(DataDir, "backups"); Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"before-import-{DateTime.Now:yyyyMMdd-HHmmss}.json"), Build());

        using var db = new AppDb();
        using var tx = db.Database.BeginTransaction();
        // Fixed list of tables: no user input reaches these statements.
        db.Database.ExecuteSqlRaw("DELETE FROM QuickEvents");
        db.Database.ExecuteSqlRaw("DELETE FROM Blocks");
        db.Database.ExecuteSqlRaw("DELETE FROM BlockTypes");
        db.Database.ExecuteSqlRaw("DELETE FROM TimerLogs");
        db.Database.ExecuteSqlRaw("DELETE FROM Timers");
        db.Database.ExecuteSqlRaw("DELETE FROM Reminders");
        db.Database.ExecuteSqlRaw("DELETE FROM Notes");
        db.ChangeTracker.Clear();
        db.BlockTypes.AddRange(types); db.Blocks.AddRange(blocks); db.QuickEvents.AddRange(events);
        db.Timers.AddRange(timers); db.TimerLogs.AddRange(logs); db.Reminders.AddRange(reminders); db.Notes.AddRange(notes);
        db.SaveChanges(); tx.Commit();
        if (root.TryGetProperty("settings", out var st) && st.ValueKind == JsonValueKind.Object) AppSettings.Save(st);
        return true;
    }
}
