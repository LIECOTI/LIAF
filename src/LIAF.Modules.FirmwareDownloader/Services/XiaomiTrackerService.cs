using LIAF.Modules.FirmwareDownloader.Models;

namespace LIAF.Modules.FirmwareDownloader.Services;

/// <summary>
/// Reads and searches official Xiaomi / Redmi / POCO firmware entries from
/// XiaomiFirmwareUpdater/miui-updates-tracker (GPL-3.0, data/latest.yml).
/// </summary>
public sealed class XiaomiTrackerService
{
    public const string DefaultLatestYamlUrl =
        "https://raw.githubusercontent.com/XiaomiFirmwareUpdater/miui-updates-tracker/master/data/latest.yml";

    private readonly HttpClient _httpClient;
    private readonly string _cachePath;

    public XiaomiTrackerService(HttpClient? httpClient = null, string? cachePath = null)
    {
        _httpClient = httpClient ?? new HttpClient();
        _cachePath = string.IsNullOrWhiteSpace(cachePath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "LIAF",
                "cache",
                "xiaomi_latest.yml")
            : cachePath;
    }

    public string CachePath => _cachePath;

    public async Task<IReadOnlyList<XiaomiFirmwareEntry>> LoadAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(_cachePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (forceRefresh || !File.Exists(_cachePath))
        {
            var etagPath = _cachePath + ".etag";
            using var request = new HttpRequestMessage(HttpMethod.Get, DefaultLatestYamlUrl);
            if (!forceRefresh && File.Exists(etagPath))
            {
                var etag = (await File.ReadAllTextAsync(etagPath, cancellationToken).ConfigureAwait(false)).Trim();
                if (!string.IsNullOrEmpty(etag))
                {
                    request.Headers.TryAddWithoutValidation("If-None-Match", etag);
                }
            }

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                await File.WriteAllTextAsync(_cachePath, content, cancellationToken).ConfigureAwait(false);

                if (response.Headers.ETag is not null)
                {
                    await File.WriteAllTextAsync(etagPath, response.Headers.ETag.ToString(), cancellationToken)
                        .ConfigureAwait(false);
                }

                return ParseLatestYaml(content);
            }

            if (response.StatusCode != System.Net.HttpStatusCode.NotModified && !File.Exists(_cachePath))
            {
                response.EnsureSuccessStatusCode();
            }
        }

        var cached = await File.ReadAllTextAsync(_cachePath, cancellationToken).ConfigureAwait(false);
        return ParseLatestYaml(cached);
    }

    public static IReadOnlyList<XiaomiFirmwareEntry> Search(
        IEnumerable<XiaomiFirmwareEntry> entries,
        string query,
        string? methodFilter = null,
        string? branchFilter = null,
        int maxResults = 100)
    {
        var trimmed = query.Trim();
        return entries
            .Where(e =>
                (string.IsNullOrEmpty(trimmed) ||
                 e.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                 e.Codename.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                 e.Version.Contains(trimmed, StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrWhiteSpace(methodFilter) ||
                 e.Method.Equals(methodFilter, StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrWhiteSpace(branchFilter) ||
                 e.Branch.Equals(branchFilter, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(e => e.Date, StringComparer.Ordinal)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .Take(maxResults)
            .ToList();
    }

    public static IReadOnlyList<XiaomiFirmwareEntry> ParseLatestYaml(string yamlContent)
    {
        var entries = new List<XiaomiFirmwareEntry>();
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void FlushCurrent()
        {
            if (fields.Count == 0)
            {
                return;
            }

            string Get(string key) => fields.TryGetValue(key, out var val) ? val : string.Empty;
            var link = Get("link");
            if (!string.IsNullOrEmpty(link))
            {
                entries.Add(new XiaomiFirmwareEntry(
                    Name: Get("name"),
                    Codename: Get("codename"),
                    Version: Get("version"),
                    Branch: Get("branch"),
                    Method: Get("method"),
                    Android: Get("android"),
                    Date: Get("date"),
                    Size: Get("size"),
                    Md5: Get("md5"),
                    Link: link));
            }

            fields.Clear();
        }

        using var reader = new StringReader(yamlContent);
        while (reader.ReadLine() is { } rawLine)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                FlushCurrent();
                line = line[2..].TrimStart();
            }

            var colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            var key = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim().Trim('\'', '"');
            fields[key] = value;
        }

        FlushCurrent();
        return entries;
    }
}
