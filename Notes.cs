using Microsoft.EntityFrameworkCore;
namespace WeekPlanner;

public static class NotesService
{
    public static readonly string[] Palette = { "#5B8DEF", "#8B5CF6", "#EC4899", "#EF4444", "#F59E0B", "#22C55E", "#14B8A6", "#64748B" };
    public static event Action? Changed;
    static long Now => DateTimeOffset.Now.ToUnixTimeMilliseconds();

    // Accept a #RRGGBB colour only; anything else falls back to the app accent.
    public static string CleanColor(string? color)
    {
        color = (color ?? "").Trim();
        if (color.Length != 7 || color[0] != '#') return "";
        foreach (var ch in color.AsSpan(1)) if (!Uri.IsHexDigit(ch)) return "";
        return color.ToUpperInvariant();
    }

    public static Note Add(string title, string body, string? color = null)
    {
        var now = Now;
        var n = new Note { Title = (title ?? "").Trim(), Body = body ?? "", Color = CleanColor(color), CreatedAt = now, UpdatedAt = now };
        using var db = new AppDb();
        db.Notes.Add(n);
        db.SaveChanges();
        Changed?.Invoke();
        return n;
    }

    public static Note? Update(int id, string title, string body, bool? pinned = null, string? color = null)
    {
        using var db = new AppDb();
        var n = db.Notes.Find(id);
        if (n == null) return null;
        n.Title = (title ?? "").Trim();
        n.Body = body ?? "";
        n.UpdatedAt = Now;
        if (pinned != null) n.Pinned = pinned.Value;
        if (color != null) n.Color = CleanColor(color);
        db.SaveChanges();
        Changed?.Invoke();
        return n;
    }

    public static bool Delete(int id)
    {
        using var db = new AppDb();
        var n = db.Notes.Find(id);
        if (n == null) return false;
        db.Notes.Remove(n);
        db.SaveChanges();
        Changed?.Invoke();
        return true;
    }

    // At most this many notes are flagged for the Dynamic Island.
    public const int IslandMax = 3;

    public static bool SetIsland(int id, bool island)
    {
        using var db = new AppDb();
        var n = db.Notes.Find(id);
        if (n == null) return false;
        if (island && !n.Island && db.Notes.Count(x => x.Island) >= IslandMax) return false;
        n.Island = island;
        db.SaveChanges();
        Changed?.Invoke();
        return true;
    }

    public static bool HasIslandNotes()
    {
        using var db = new AppDb();
        return db.Notes.Any(n => n.Island);
    }

    public static List<Note> IslandNotes()
    {
        using var db = new AppDb();
        return db.Notes.AsNoTracking().Where(n => n.Island).OrderByDescending(n => n.UpdatedAt).Take(IslandMax).ToList();
    }

    public static Note? Get(int id)
    {
        using var db = new AppDb();
        return db.Notes.AsNoTracking().FirstOrDefault(n => n.Id == id);
    }

    public static List<Note> Snapshot(string? query = null)
    {
        using var db = new AppDb();
        var items = db.Notes.AsNoTracking().ToList();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            items = items.Where(n => n.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                                  || n.Body.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return items.OrderByDescending(n => n.Pinned).ThenByDescending(n => n.UpdatedAt).ToList();
    }
}
