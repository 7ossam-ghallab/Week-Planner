using System.IO;
using System.Windows;
namespace WeekPlanner;
public partial class App : System.Windows.Application
{
    Mutex? one;
    public static void Log(Exception ex)
    {
        try { File.AppendAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WeekPlanner", "errors.log"), $"{DateTime.Now:u} {ex}\n"); } catch { }
    }
    protected override void OnStartup(StartupEventArgs e)
    {
        one = new Mutex(true, "WeekPlanner.Single", out bool first);
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, "WeekPlanner.Show");
        if (!first) { show.Set(); Environment.Exit(0); }
        new Thread(() => { while (show.WaitOne()) Dispatcher.Invoke(() => (MainWindow as WeekPlanner.MainWindow)?.ShowMain()); }) { IsBackground = true }.Start();
        DispatcherUnhandledException += (_, a) => { Log(a.Exception); a.Handled = true; };
        base.OnStartup(e);
    }
}
