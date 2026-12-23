// Embedded Windows Installer action. Runs as the installing user before file
// validation. The old executable can still be locked even when its panel is hidden.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

internal static class CloseInstalledMonitor
{
    static int Main()
    {
        var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                  "TokenMonitor", "TokenMonitor.exe");
        var session = Process.GetCurrentProcess().SessionId;
        foreach (var process in Process.GetProcessesByName("TokenMonitor"))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId != session ||
                        !string.Equals(process.MainModule.FileName, target, StringComparison.OrdinalIgnoreCase)) continue;
                    EventWaitHandle signal;
                    if (EventWaitHandle.TryOpenExisting(@"Local\TokenMonitor.InstallExit." + process.Id, out signal))
                    {
                        using (signal) signal.Set();
                        if (process.WaitForExit(4000)) continue;
                    }
                    else
                    {
                        // Older versions have no installer exit event.
                        process.CloseMainWindow();
                        if (process.WaitForExit(750)) continue;
                    }
                    if (!process.HasExited) process.Kill();
                    if (!process.WaitForExit(4000)) return 1;
                }
                catch (InvalidOperationException) { if (!process.HasExited) return 1; }
                catch (System.ComponentModel.Win32Exception)
                {
                    // Do not terminate a process whose executable path we cannot verify.
                    // Windows Installer still checks for locked files.
                }
            }
        }
        return 0;
    }
}
