using System.Windows;

namespace TokenMonitor;

public partial class App : Application
{
    EventWaitHandle? open;
    RegisteredWaitHandle? listener;
    Tray? tray;
    internal bool ResourcesOnly { get; init; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (ResourcesOnly) return;
        if (e.Args is ["--claude-status", var directory])
        {
            try { ClaudeStatus.Capture(directory, Console.In, Console.Out); Shutdown(0); }
            catch { Shutdown(1); } // Never log status-line input.
            return;
        }

        open = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\TokenMonitor.ShowPanel", out var first);
        if (!first)
        {
            open.Set();
            Shutdown();
            return;
        }

        Settings settings;
        try { settings = Settings.Load(Settings.FileName); }
        catch (Exception)
        {
            MessageBox.Show($"Could not read settings. Repair or move this file and try again.\n\n{Settings.FileName}",
                "Token Monitor", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown(1);
            return;
        }
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var panel = new MonitorWindow(settings, Settings.FileName);
        MainWindow = panel;
        tray = new Tray(panel, Shutdown);
        listener = ThreadPool.RegisterWaitForSingleObject(open, (_, _) =>
            Dispatcher.BeginInvoke(() => tray?.Show()), null, Timeout.Infinite, false);
        panel.StartTracking();
        if (settings.CheckOnStartup) _ = panel.CheckUpdates(startup: true);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        listener?.Unregister(null);
        tray?.Dispose();
        open?.Dispose();
        base.OnExit(e);
    }
}
