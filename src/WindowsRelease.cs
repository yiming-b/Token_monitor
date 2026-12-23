using System.Net.Http;
using System.Runtime.InteropServices;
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

    internal async Task<string> DownloadAsync(CancellationToken token, string? folder = null)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5), MaxResponseContentBufferSize = 160_000_000 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"TokenMonitor/{Current}");
        using var response = await client.GetAsync(Installer, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.RequestMessage?.RequestUri?.Scheme != "https") throw new InvalidDataException("HTTPS required.");
        return await StageAsync(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false), token, folder).ConfigureAwait(false);
    }

    internal async Task<string> StageAsync(byte[] bytes, CancellationToken token, string? folder = null)
    {
        if (bytes.Length == 0 || Digest != "sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)))
            throw new InvalidDataException("Installer checksum mismatch.");
        folder ??= Downloads();
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, $".TokenMonitor-{Guid.NewGuid():N}.part");
        try
        {
            await File.WriteAllBytesAsync(temp, bytes, token).ConfigureAwait(false);
            // Preserve the Windows Internet-zone check when opening a verified MSI.
            await File.WriteAllTextAsync(temp + ":Zone.Identifier",
                $"[ZoneTransfer]\r\nZoneId=3\r\nHostUrl={Installer}\r\n", token).ConfigureAwait(false);
            for (int index = 0; index < 1000; index++)
            {
                token.ThrowIfCancellationRequested();
                var suffix = index == 0 ? "" : $" ({index})";
                var file = Path.Combine(folder, $"TokenMonitor-{Number}-windows-x64{suffix}.msi");
                try { File.Move(temp, file); return file; }
                catch (IOException) when (File.Exists(file)) { }
            }
            throw new IOException("Too many copies of the installer in Downloads.");
        }
        finally { File.Delete(temp); }
    }

    // Use the user's configured Downloads folder, including redirected folders.
    internal static string Downloads()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        Marshal.ThrowExceptionForHR(SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var path));
        try { return Marshal.PtrToStringUni(path) ?? throw new IOException("Downloads is unavailable."); }
        finally { Marshal.FreeCoTaskMem(path); }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
}
