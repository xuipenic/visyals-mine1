
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace MineVisuals.Services;

public sealed record ModrinthHit(
    string Title,
    string Description,
    string ProjectId,
    string Slug,
    string Icon,
    string Downloads,
    string VersionType);

public static class ModrinthService
{
    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(25)
    };

    static ModrinthService()
    {
        Client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "MINE-VISUALS/1.0 (desktop app)");
    }

    public static async Task<List<ModrinthHit>> SearchAsync(
        string query,
        string type)
    {
        var facets = type == "shader"
            ? "[[\"project_type:shader\"]]"
            : "[[\"project_type:resourcepack\"]]";

        var url =
            "https://api.modrinth.com/v2/search?query=" +
            Uri.EscapeDataString(query) +
            "&facets=" +
            Uri.EscapeDataString(facets) +
            "&limit=30";

        using var response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var list = new List<ModrinthHit>();

        foreach (var h in doc.RootElement
                     .GetProperty("hits")
                     .EnumerateArray())
        {
            string Get(string key) =>
                h.TryGetProperty(key, out var v)
                    ? v.ToString()
                    : "";

            list.Add(new ModrinthHit(
                Get("title"),
                Get("description"),
                Get("project_id"),
                Get("slug"),
                Get("icon_url"),
                Get("downloads"),
                Get("project_type")));
        }

        return list;
    }

    public static async Task<string?> DownloadLatestAsync(
        string projectId,
        string gameVersion,
        string loader)
    {
        var url =
            $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(projectId)}/version";

        using var response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        foreach (var version in doc.RootElement.EnumerateArray())
        {
            if (version.TryGetProperty("game_versions", out var gv) &&
                !gv.EnumerateArray().Any(x => x.GetString() == gameVersion))
                continue;

            if (version.TryGetProperty("loaders", out var ls) &&
                !ls.EnumerateArray().Any(x => x.GetString() == loader))
                continue;

            var files = version.GetProperty("files");

            var chosen = files.EnumerateArray()
                .FirstOrDefault(x =>
                    x.TryGetProperty("primary", out var p) &&
                    p.GetBoolean());

            if (chosen.ValueKind == JsonValueKind.Undefined)
                chosen = files[0];

            var downloadUrl = chosen.GetProperty("url").GetString();
            var name = chosen.GetProperty("filename").GetString()
                       ?? "download.zip";

            if (string.IsNullOrWhiteSpace(downloadUrl))
                continue;

            var bytes = await Client.GetByteArrayAsync(downloadUrl);

            var temp = Path.Combine(
                Path.GetTempPath(),
                Guid.NewGuid().ToString("N") + "_" + Path.GetFileName(name));

            await File.WriteAllBytesAsync(temp, bytes);

            return temp;
        }

        return null;
    }
}
