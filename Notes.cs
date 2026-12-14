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
