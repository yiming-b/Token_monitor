using System.Net.Http;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TokenMonitor;

record WindowsRelease(Version Number, string Installer, string? Digest)
{
    public const string Page = "https://github.com/yiming-b/Token_monitor/releases";
    const string Endpoint = "https://api.github.com/repos/yiming-b/Token_monitor/releases?per_page=100";
    static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 4_000_000 };
    public static Version Current { get; } = new(typeof(WindowsRelease).Assembly.GetName().Version!.ToString(3));

    public static async Task<WindowsRelease> LatestAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint);
        request.Headers.UserAgent.ParseAdd($"TokenMonitor/{Current}");
        using var response = await Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return Latest(await response.Content.ReadAsByteArrayAsync());
    }

    internal static WindowsRelease Latest(byte[] json)
    {
        // Releases can be platform-specific. Compare actual stable MSI versions,
        // and construct the download URL only from the project and version.
        using var document = JsonDocument.Parse(json);
        WindowsRelease? best = null;
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) continue;
            var tag = release.GetProperty("tag_name").GetString();
            if (tag == null || !Regex.IsMatch(tag, @"\Av[0-9]{1,8}\.[0-9]{1,8}\.[0-9]{1,8}\z") ||
                !Version.TryParse(tag[1..], out var number) || (best != null && best.Number >= number)) continue;
            var file = $"TokenMonitor-{number}-windows-x64.msi";
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
                if (asset.GetProperty("name").GetString() == file && asset.GetProperty("state").GetString() == "uploaded")
                    best = new(number, $"{Page}/download/{tag}/{file}",
                        asset.TryGetProperty("digest", out var hash) ? hash.GetString() : null);
        }
        return best ?? throw new InvalidDataException("No Windows release found.");
    }

    internal async Task<string> DownloadAsync(CancellationToken token)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5), MaxResponseContentBufferSize = 160_000_000 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"TokenMonitor/{Current}");
        using var response = await client.GetAsync(Installer, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.RequestMessage?.RequestUri?.Scheme != "https") throw new InvalidDataException("HTTPS required.");
        return await StageAsync(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false), token).ConfigureAwait(false);
    }

    internal async Task<string> StageAsync(byte[] bytes, CancellationToken token)
    {
        if (bytes.Length == 0 || Digest != "sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)))
            throw new InvalidDataException("Installer checksum mismatch.");
        var directory = Directory.CreateTempSubdirectory("TokenMonitor-");
        var file = Path.Combine(directory.FullName, $"TokenMonitor-{Number}-windows-x64.msi");
        try
        {
            await File.WriteAllBytesAsync(file, bytes, token).ConfigureAwait(false);
            // Keep Windows' Internet-zone prompt when opening the downloaded file.
            await File.WriteAllTextAsync(file + ":Zone.Identifier",
                $"[ZoneTransfer]\r\nZoneId=3\r\nHostUrl={Installer}\r\n", token).ConfigureAwait(false);
            return file;
        }
        catch { Cleanup(file); throw; }
    }

    internal static void Cleanup(string file)
    {
        File.Delete(file);
        Directory.Delete(Path.GetDirectoryName(file)!);
    }

    // The app must release its executable before MSI replaces it. This small
    // supervisor survives shutdown. No path or release text becomes script code.
    internal const string Supervisor = """
        $ErrorActionPreference = 'Stop'
        $package = $env:TM_PACKAGE
        $app = $env:TM_APP
        $ready = [Threading.EventWaitHandle]::OpenExisting($env:TM_READY)
        $parent = Get-Process -Id ([int]$env:TM_PARENT)
        $parent.Handle | Out-Null
        $ready.Set() | Out-Null
        $stopped = $parent.WaitForExit(30000)
        try {
            if (!$stopped) { throw 'The running app did not close.' }
            if ((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash -ne $env:TM_HASH) {
                throw 'Package changed after verification.'
            }
            $installer = Start-Process -FilePath $package -Verb Open -PassThru
            $installer.WaitForExit()
            if ($installer.ExitCode -notin @(0, 1602, 1641, 3010)) { throw 'Installation did not succeed.' }
        } catch {
            Add-Type -AssemblyName System.Windows.Forms
            [Windows.Forms.MessageBox]::Show('Could not open the verified installer. Please try GitHub Releases.', 'Token Monitor')
        } finally {
            foreach ($attempt in 1..12) {
                try {
                    Remove-Item -LiteralPath $package -Force
                    [IO.Directory]::Delete([IO.Path]::GetDirectoryName($package))
                    break
                } catch { Start-Sleep -Milliseconds 250 }
            }
            if ($stopped -and $app -and (Test-Path -LiteralPath $app -PathType Leaf)) {
                foreach ($key in 'TM_PACKAGE','TM_HASH','TM_READY','TM_APP','TM_PARENT','PSModulePath') {
                    [Environment]::SetEnvironmentVariable($key, $null)
                }
                Start-Process -FilePath $app -WorkingDirectory ([IO.Path]::GetDirectoryName($app))
            }
        }
        """;

    internal ProcessStartInfo SupervisorStart(string package, string ready)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Environment.SystemDirectory
        };
        foreach (var arg in new[] { "-NoProfile", "-NonInteractive", "-Command", Supervisor }) info.ArgumentList.Add(arg);
        // A parent launched from PowerShell 7 may pass an incompatible module path.
        info.Environment["PSModulePath"] = Path.Combine(Path.GetDirectoryName(info.FileName)!, "Modules");
        info.Environment["TM_PACKAGE"] = package;
        info.Environment["TM_HASH"] = Digest!["sha256:".Length..];
        info.Environment["TM_PARENT"] = Environment.ProcessId.ToString();
        info.Environment["TM_READY"] = ready;
        info.Environment["TM_APP"] = Environment.ProcessPath;
        return info;
    }

    internal async Task HandOffAsync(string package)
    {
        string signal = @"Local\TokenMonitor-" + Guid.NewGuid().ToString("N");
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, signal);
        using var process = Process.Start(SupervisorStart(package, signal)) ?? throw new IOException("Could not start updater.");
        if (!await Task.Run(() => ready.WaitOne(TimeSpan.FromSeconds(10))))
            throw new IOException("The installer helper did not start.");
    }
}
