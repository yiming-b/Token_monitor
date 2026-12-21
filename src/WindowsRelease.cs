using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TokenMonitor;

record WindowsRelease(Version Number, string Installer)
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
            if (release.GetProperty("assets").EnumerateArray().Any(a =>
                    a.GetProperty("name").GetString() == file && a.GetProperty("state").GetString() == "uploaded"))
                best = new(number, $"{Page}/download/{tag}/{file}");
        }
        return best ?? throw new InvalidDataException("No Windows release found.");
    }
}
