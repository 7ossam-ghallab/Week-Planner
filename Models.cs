using System.IO;
using Microsoft.EntityFrameworkCore;
namespace WeekPlanner;

public class BlockType { public int Id { get; set; } public string Name { get; set; } = ""; public string Color { get; set; } = "#888888"; public string Icon { get; set; } = "calendar-clock"; }

// A subcategory belongs to one block type (e.g. "English" under "Study"); a block may carry one.
public class BlockSubcategory { public int Id { get; set; } public int TypeId { get; set; } public string Name { get; set; } = ""; }

// Date = "yyyy-MM-dd", StartMin/EndMin = minutes from midnight. SubId = 0 means no subcategory.
// Live = an open-ended block started from the island; while Doing its EndMin follows the current time.
public class Block { public int Id { get; set; } public int TypeId { get; set; } public int SubId { get; set; } public string Title { get; set; } = ""; public string Date { get; set; } = ""; public int StartMin { get; set; } public int EndMin { get; set; } public string Notes { get; set; } = ""; public string Status { get; set; } = "Planned"; public bool Live { get; set; } }

// Quick notes (the notes page + the island's swipe-up composer). Body may be plain text or sanitized HTML.
public class Note { public int Id { get; set; } public string Title { get; set; } = ""; public string Body { get; set; } = ""; public string Color { get; set; } = ""; public long CreatedAt { get; set; } public long UpdatedAt { get; set; } public bool Pinned { get; set; } public bool Island { get; set; } }

public class AppDb : DbContext
{
    public DbSet<BlockType> BlockTypes => Set<BlockType>();
    public DbSet<BlockSubcategory> BlockSubcategories => Set<BlockSubcategory>();
    public DbSet<Block> Blocks => Set<Block>();
    public DbSet<TimerItem> Timers => Set<TimerItem>();
    public DbSet<TimerLog> TimerLogs => Set<TimerLog>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<Note> Notes => Set<Note>();
    protected override void OnConfiguring(DbContextOptionsBuilder o)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WeekPlanner");
        Directory.CreateDirectory(dir);
        o.UseSqlite($"Data Source={Path.Combine(dir, "data.db")}");
    }
    public static void Init()
    {
        using var db = new AppDb();
        db.Database.EnsureCreated();
        // Appointments were removed; drop the old table so no stale records remain.
        db.Database.ExecuteSqlRaw("DROP TABLE IF EXISTS QuickEvents");
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Blocks ADD COLUMN Status TEXT NOT NULL DEFAULT 'Planned'"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Blocks ADD COLUMN Title TEXT NOT NULL DEFAULT ''"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Blocks ADD COLUMN Live INTEGER NOT NULL DEFAULT 0"); } catch { }
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Timers (Id INTEGER PRIMARY KEY AUTOINCREMENT, Title TEXT NOT NULL, DurationSec INTEGER NOT NULL, RemainingSec INTEGER NOT NULL, Status TEXT NOT NULL, CreatedAt INTEGER NOT NULL, EndsAt INTEGER NOT NULL)");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS TimerLogs (Id INTEGER PRIMARY KEY AUTOINCREMENT, TimerId INTEGER NOT NULL, Action TEXT NOT NULL, At INTEGER NOT NULL, RemainingSec INTEGER NOT NULL)");
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Reminders (Id INTEGER PRIMARY KEY AUTOINCREMENT, Title TEXT NOT NULL, DueAt INTEGER NOT NULL, Status TEXT NOT NULL)");
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Reminders ADD COLUMN Kind TEXT NOT NULL DEFAULT 'Normal'"); } catch { }
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Notes (Id INTEGER PRIMARY KEY AUTOINCREMENT, Title TEXT NOT NULL, Body TEXT NOT NULL, Color TEXT NOT NULL DEFAULT '', CreatedAt INTEGER NOT NULL, UpdatedAt INTEGER NOT NULL, Pinned INTEGER NOT NULL DEFAULT 0, Island INTEGER NOT NULL DEFAULT 0)");
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Notes ADD COLUMN Island INTEGER NOT NULL DEFAULT 0"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Notes ADD COLUMN Color TEXT NOT NULL DEFAULT ''"); } catch { }
        try { db.Database.ExecuteSqlRaw("ALTER TABLE BlockTypes ADD COLUMN Icon TEXT NOT NULL DEFAULT 'calendar-clock'"); } catch { }
        db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS BlockSubcategories (Id INTEGER PRIMARY KEY AUTOINCREMENT, TypeId INTEGER NOT NULL, Name TEXT NOT NULL)");
        try { db.Database.ExecuteSqlRaw("ALTER TABLE Blocks ADD COLUMN SubId INTEGER NOT NULL DEFAULT 0"); } catch { }
        db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS IX_Notes_UpdatedAt ON Notes (UpdatedAt)");
        if (db.BlockTypes.Any()) return;
        db.BlockTypes.AddRange(
            new BlockType { Name = "دراسة", Color = "#5B8DEF" },
            new BlockType { Name = "شغل", Color = "#E8A33D" },
            new BlockType { Name = "رياضة", Color = "#4CC38A" },
            new BlockType { Name = "راحة", Color = "#B07CE8" });
        db.SaveChanges();
    }
}
