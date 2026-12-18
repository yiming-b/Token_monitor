using System.Windows;

namespace TokenMonitor;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--claude-status", var directory])
        {
            try { ClaudeStatus.Capture(directory, Console.In, Console.Out); Shutdown(0); }
            catch { Shutdown(1); } // Never log status-line input.
            return;
        }

        using var current = System.Diagnostics.Process.GetCurrentProcess();
        var running = System.Diagnostics.Process.GetProcessesByName(current.ProcessName)
            .FirstOrDefault(p => p.Id != current.Id && p.SessionId == current.SessionId &&
                p.MainWindowHandle != IntPtr.Zero);
        if (running != null)
        {
            ShowWindowAsync(running.MainWindowHandle, 9);
            SetForegroundWindow(running.MainWindowHandle);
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
        MainWindow = new MonitorWindow(settings);
        MainWindow.Show();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr handle, int command);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr handle);
}
