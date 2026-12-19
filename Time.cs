using System.Globalization;
using Microsoft.EntityFrameworkCore;
namespace WeekPlanner;

// Times are unix milliseconds. Status: Running | Paused | Stopped | Done
public class TimerItem { public int Id { get; set; } public string Title { get; set; } = ""; public int DurationSec { get; set; } public int RemainingSec { get; set; } public string Status { get; set; } = "Running"; public long CreatedAt { get; set; } public long EndsAt { get; set; } }
public class TimerLog { public int Id { get; set; } public int TimerId { get; set; } public string Action { get; set; } = ""; public long At { get; set; } public int RemainingSec { get; set; } }
// Status: Pending | Done | Cancelled
public class Reminder { public int Id { get; set; } public string Title { get; set; } = ""; public long DueAt { get; set; } public string Status { get; set; } = "Pending"; public string Kind { get; set; } = "Normal"; }

// Single source of truth for the popup and the main window
public static class TimeService
{
    public static event Action? Changed;
    public static long Now => DateTimeOffset.Now.ToUnixTimeMilliseconds();
    public static int Left(TimerItem t) => t.Status == "Running" ? (int)Math.Max(0, Math.Ceiling((t.EndsAt - Now) / 1000.0)) : t.RemainingSec;
    public static TimerItem? Active() { using var db = new AppDb(); return db.Timers.FirstOrDefault(t => t.Status == "Running" || t.Status == "Paused"); }
    static void Log(AppDb db, TimerItem t, string action) => db.TimerLogs.Add(new TimerLog { TimerId = t.Id, Action = action, At = Now, RemainingSec = t.RemainingSec });

    // one active timer at a time: starting a new one stops the old one
    public static void Start(string title, int sec)
    {
        if (sec <= 0) return;
        var old = Active(); if (old != null) Act(old.Id, "Stop");
        using var db = new AppDb();
        var t = new TimerItem { Title = title, DurationSec = sec, RemainingSec = sec, CreatedAt = Now, EndsAt = Now + sec * 1000L };
        db.Timers.Add(t); db.SaveChanges(); Log(db, t, "Start"); db.SaveChanges(); Changed?.Invoke();
    }
    public static void Act(int id, string action)
    {
        using var db = new AppDb(); var t = db.Timers.Find(id);
        if (t == null || t.Status is "Done" or "Stopped") return;
        if (action == "Pause" && t.Status == "Running") { t.RemainingSec = Left(t); t.Status = "Paused"; }
        else if (action == "Resume" && t.Status == "Paused") { t.EndsAt = Now + t.RemainingSec * 1000L; t.Status = "Running"; }
        else if (action == "Stop") { t.RemainingSec = Left(t); t.Status = "Stopped"; }
        else return;
        Log(db, t, action); db.SaveChanges(); Changed?.Invoke();
    }
    // Edit a timer's name and/or duration (minutes). Elapsed time on an active timer is preserved.
    public static bool EditTimer(int id, string title, int minutes)
    {
        if (minutes <= 0 || minutes > 1440) return false;
        using var db = new AppDb(); var t = db.Timers.Find(id);
        if (t == null) return false;
        int newDur = minutes * 60;
        t.Title = title;
        if (newDur != t.DurationSec)
        {
            if (t.Status is "Running" or "Paused")
            {
                int elapsed = Math.Clamp(t.DurationSec - Left(t), 0, Math.Max(0, t.DurationSec));
                int left = Math.Max(0, newDur - elapsed);
                t.DurationSec = newDur; t.RemainingSec = left;
                if (left <= 0) { t.Status = "Done"; t.RemainingSec = 0; }
                else if (t.Status == "Running") t.EndsAt = Now + left * 1000L;
            }
            else if (t.Status == "Stopped") { t.DurationSec = newDur; t.RemainingSec = newDur; }
            else { t.DurationSec = newDur; t.RemainingSec = 0; }
        }
        if (t.Status == "Running") t.RemainingSec = Left(t);
        Log(db, t, "Edit");
        db.SaveChanges(); Changed?.Invoke(); return true;
    }
    // Edit a reminder's name and/or due time. A pending reminder must stay in the future.
    public static bool EditReminder(int id, string title, long dueAt)
    {
        using var db = new AppDb(); var r = db.Reminders.Find(id);
        if (r == null || r.Status == "Cancelled") return false;
        if (r.Status == "Pending" && dueAt <= Now) return false;
        r.Title = title; r.DueAt = dueAt;
        if (r.Status == "Done" && dueAt > Now) r.Status = "Pending";
        db.SaveChanges(); Changed?.Invoke(); return true;
    }
    // Hard delete: removes the timer and its log history (works on a running/paused timer too).
    public static void DeleteTimer(int id)
    {
        using var db = new AppDb(); var t = db.Timers.Find(id); if (t == null) return;
        db.TimerLogs.RemoveRange(db.TimerLogs.Where(l => l.TimerId == id));
        db.Timers.Remove(t); db.SaveChanges(); Changed?.Invoke();
    }
    public static void Remind(string title, long due, bool fast = false)
    {
        if (due <= Now) return;
        using var db = new AppDb(); db.Reminders.Add(new Reminder { Title = title, DueAt = due, Kind = fast ? "Fast" : "Normal" }); db.SaveChanges(); Changed?.Invoke();
    }
    public static void CancelReminder(int id)
    {
        using var db = new AppDb(); var r = db.Reminders.Find(id); if (r == null) return;
        r.Status = "Cancelled"; db.SaveChanges(); Changed?.Invoke();
    }
    // Hard delete: removes the reminder record entirely (pending or done).
    public static void DeleteReminder(int id)
    {
        using var db = new AppDb(); var r = db.Reminders.Find(id); if (r == null) return;
        db.Reminders.Remove(r); db.SaveChanges(); Changed?.Invoke();
    }
    public static void DoneReminder(int id)
    {
        using var db = new AppDb(); var r = db.Reminders.Find(id); if (r == null) return;
        r.Status = "Done"; db.SaveChanges(); Toasts.Show(AppSettings.Lang() == "ar" ? "برافو، خلصتها" : "Nice, done", r.Title, seconds: 5); Changed?.Invoke();
    }
    // Snooze a reminder that already rang: keep it pending and move the alarm forward.
    public static void SnoozeReminder(int id, int minutes)
    {
        if (minutes <= 0) minutes = 5;
        using var db = new AppDb(); var r = db.Reminders.Find(id); if (r == null) return;
        r.DueAt = Now + minutes * 60000L; r.Status = "Pending";
        db.SaveChanges(); Changed?.Invoke();
    }
    // Also catches timers/reminders that ended while the app or PC was off.
    // They open a real alarm window (flashing + looping sound) instead of a passive toast.
    public static void Check()
    {
        using var db = new AppDb(); long now = Now; bool ar = AppSettings.Lang() == "ar";
        var timers = db.Timers.Where(t => t.Status == "Running" && t.EndsAt <= now).ToList();
        var rems = db.Reminders.Where(r => r.Status == "Pending" && r.DueAt <= now).ToList();
        if (timers.Count + rems.Count == 0) return;
        foreach (var t in timers) { t.Status = "Done"; t.RemainingSec = 0; Log(db, t, "Done"); }
        foreach (var r in rems) r.Status = "Done";
        db.SaveChanges();
        foreach (var t in timers)
        {
            var title = t.Title;
            Alarms.Raise($"timer:{t.Id}", "timer", title,
                (ar ? "خلص التايمر · " : "Timer finished · ") + Math.Round(t.DurationSec / 60.0) + (ar ? " دقيقة" : " min"),
                m => Start(title, m * 60));
        }
        var ci = CultureInfo.GetCultureInfo(ar ? "ar-EG" : "en-US");
        foreach (var r in rems)
        {
            int id = r.Id;
            string when = DateTimeOffset.FromUnixTimeMilliseconds(r.DueAt).LocalDateTime.ToString(
                AppSettings.Get("timeFmt", "12") == "24" ? "HH:mm" : "t", ci);
            var tag = r.Kind == "Fast" ? (ar ? "تذكير سريع · " : "Fast reminder · ") : (ar ? "تذكير · " : "Reminder · ");
            Alarms.Raise($"reminder:{r.Id}", "reminder", r.Title, tag + when, m => SnoozeReminder(id, m));
        }
        Changed?.Invoke();
    }
    public static object Snapshot()
    {
        using var db = new AppDb();
        var timers = db.Timers.OrderByDescending(t => t.Id).Take(200).ToList();
        var ids = timers.Select(t => t.Id).ToList();
        return new { timers, logs = db.TimerLogs.Where(l => ids.Contains(l.TimerId)).ToList(), reminders = db.Reminders.Where(r => r.Status != "Cancelled").OrderByDescending(r => r.Status == "Pending").ThenByDescending(r => r.DueAt).Take(100).ToList().OrderBy(r => r.DueAt).ToList() };
    }
}
