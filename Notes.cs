using Microsoft.EntityFrameworkCore;
namespace WeekPlanner;

public static class NotesService
{
    public static event Action? Changed;
    static long Now => DateTimeOffset.Now.ToUnixTimeMilliseconds();

    public static Note Add(string title, string body)
    {
        var now = Now;
        var n = new Note { Title = (title ?? "").Trim(), Body = body ?? "", CreatedAt = now, UpdatedAt = now };
        using var db = new AppDb();
        db.Notes.Add(n);
        db.SaveChanges();
        Changed?.Invoke();
        return n;
    }

    public static Note? Update(int id, string title, string body, bool? pinned = null)
    {
        using var db = new AppDb();
        var n = db.Notes.Find(id);
        if (n == null) return null;
        n.Title = (title ?? "").Trim();
        n.Body = body ?? "";
        n.UpdatedAt = Now;
        if (pinned != null) n.Pinned = pinned.Value;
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
