using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace VioletToolBox.Linux.Rom;

/// <summary>
/// ROM 专区 API 服务（移植自上游 RomDownload.cs 的逻辑层）。
/// 上游后端：https://violettool.top/rom-api
/// 端点：GET /devices /series /versions，POST /download-link
/// </summary>
public static class RomApiService
{
    private const string DefaultBaseUrl = "https://violettool.top/rom-api";
    private static readonly HttpClient Http = new();

    public static string BaseUrl =>
        Environment.GetEnvironmentVariable("VIOLET_ROM_API_BASE") is { Length: > 0 } v
            ? v.Trim().TrimEnd('/')
            : DefaultBaseUrl;

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public sealed record RomLinkOption(string Label, string Url, bool IsPrimary);

    public sealed record RomDownloadLinks(
        List<string> Links,
        List<RomLinkOption> LinkOptions,
        Dictionary<string, string> RequestHeaders,
        string ResolveRoute);

    // ── 品牌全集（上游 RomSelectFullPackageSeriesUrlMap 品牌）──
    public static readonly string[] Brands =
        { "OPPO", "OnePlus", "Realme", "Xiaomi", "Redmi", "魅族", "联想" };

    // ── GET /series?packageType=&brand= ──
    public static async Task<List<string>> FetchSeriesAsync(string packageType, string brand, CancellationToken ct = default)
    {
        var url = $"{BaseUrl}/series?packageType={Esc(packageType)}&brand={Esc(brand)}";
        var json = await Http.GetStringAsync(url, ct);
        var resp = JsonSerializer.Deserialize<ApiList>(json, JsonOpts) ?? new();
        return resp.Items?.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? new();
    }

    // ── GET /devices?packageType=&brand=&series= ──
    public static async Task<List<string>> FetchDevicesAsync(string packageType, string brand, string series, CancellationToken ct = default)
    {
        var url = $"{BaseUrl}/devices?packageType={Esc(packageType)}&brand={Esc(brand)}&series={Esc(series)}";
        var json = await Http.GetStringAsync(url, ct);
        var resp = JsonSerializer.Deserialize<ApiList>(json, JsonOpts) ?? new();
        return resp.Items?.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? new();
    }

    // ── GET /versions?packageType=&brand=&series=&device= ──
    public static async Task<List<string>> FetchVersionsAsync(string packageType, string brand, string series, string device, CancellationToken ct = default)
    {
        var url = $"{BaseUrl}/versions?packageType={Esc(packageType)}&brand={Esc(brand)}&series={Esc(series)}&device={Esc(device)}";
        var json = await Http.GetStringAsync(url, ct);
        var resp = JsonSerializer.Deserialize<ApiVersionList>(json, JsonOpts) ?? new();
        return resp.Items?
            .Select(x => CleanLink(x.Name))
            .Where(IsValidVersion)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new();
    }

    // ── POST /download-link ──
    public static async Task<RomDownloadLinks> FetchDownloadLinksAsync(
        string packageType, string brand, string series, string device, string version, CancellationToken ct = default)
    {
        var request = new { packageType, brand, series, device, version };
        using var content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");
        using var resp = await Http.PostAsync($"{BaseUrl}/download-link", content, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(ExtractError(body) ?? $"HTTP {(int)resp.StatusCode}");
        var links = JsonSerializer.Deserialize<DownloadLinkResponse>(body, JsonOpts) ?? new();
        return new RomDownloadLinks(
            links.Links ?? new(),
            links.LinkOptions ?? new(),
            links.RequestHeaders ?? new(),
            links.ResolveRoute ?? "");
    }

    // ── 链接处理（移植自上游）──
    public static string CleanLink(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var s = value.Trim().Trim('`', '"', '\'', ' ');
        return s.Trim();
    }

    /// <summary>小米/红米：线路标签输出「线路一：url」格式（上游 FormatRomLinkOutput）。</summary>
    public static string FormatLinks(string brand, List<string> links, List<RomLinkOption>? options)
    {
        if (!IsXiaomiBrand(brand)) return string.Join("\n", links);

        var lines = new List<string>();
        for (var i = 0; i < links.Count; i++)
        {
            var link = CleanLink(links[i]);
            if (string.IsNullOrWhiteSpace(link)) continue;
            var label = options?.FirstOrDefault(o => string.Equals(CleanLink(o.Url), link, StringComparison.OrdinalIgnoreCase))?.Label;
            lines.Add($"{(string.IsNullOrWhiteSpace(label) ? "线路二" : label)}：{link}");
        }
        return string.Join("\n", lines);
    }

    public static string GetPrimaryLink(List<string> links, List<RomLinkOption>? options)
    {
        var primary = options?.FirstOrDefault(o => o.IsPrimary && !string.IsNullOrWhiteSpace(o.Url))?.Url;
        primary = CleanLink(primary ?? "");
        if (!string.IsNullOrWhiteSpace(primary) &&
            links.Any(l => string.Equals(CleanLink(l), primary, StringComparison.OrdinalIgnoreCase)))
            return primary;
        return links.Count > 0 ? CleanLink(links[0]) : "";
    }

    private static bool IsXiaomiBrand(string? brand) =>
        string.Equals(brand, "Xiaomi", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(brand, "Redmi", StringComparison.OrdinalIgnoreCase);

    private static bool IsValidVersion(string v) =>
        !string.IsNullOrWhiteSpace(v) && v.Length > 2 && !v.Contains("下载");

    private static string ExtractError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                return m.GetString();
        }
        catch { }
        return null;
    }

    private static string Esc(string v) => Uri.EscapeDataString(v ?? "");

    private sealed class ApiList { public List<string>? Items { get; set; } }
    private sealed class ApiVersionList { public List<RomApiVersionItem>? Items { get; set; } }
    private sealed class RomApiVersionItem { public string? Name { get; set; } }
    private sealed class DownloadLinkResponse
    {
        public List<string>? Links { get; set; }
        public List<RomLinkOption>? LinkOptions { get; set; }
        public Dictionary<string, string>? RequestHeaders { get; set; }
        public string? ResolveRoute { get; set; }
    }
}
