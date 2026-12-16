using System.IO;
using System.Text.Json;
using Helix.Core;
using Helix.Core.Link;
using Helix.Core.Models;

namespace Helix.Desktop.Services;

/// <summary>
/// Zero-config Whole-PC Resource Discovery Engine (Helix v0.19).
/// Lightweightly indexes local study/work documents (Desktop, Documents, Downloads, CustomScanFolders)
/// and Chrome/Edge bookmarks (metadata ONLY — title, path/URL, LastModifiedUtc; NEVER reads or uploads file contents).
/// Enables Helix to resurface forgotten resources (&gt;7 days untouched) without manual registration.
/// </summary>
public static class WindowsLocalResourceScanner
{
    private static readonly HashSet<string> UsefulDocExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".doc", ".pptx", ".ppt", ".md", ".txt", ".xlsx", ".csv", ".epub", ".xmind", ".apkg", ".ipynb"
    };

    private static readonly string[] SkipDirNames =
    [
        "node_modules", ".git", "bin", "obj", "AppData", "$RECYCLE.BIN", "Windows", "Program Files"
    ];

    public static List<LinkResource> ScanAll(IEnumerable<string>? customFolders = null, int maxDocs = 160, int maxBookmarks = 80)
    {
        var results = new List<LinkResource>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try { ScanLocalDocuments(results, seenPaths, customFolders, maxDocs); } catch { }
        try { ScanBrowserBookmarks(results, seenPaths, maxBookmarks); } catch { }

        return results;
    }

    private static void ScanLocalDocuments(
        List<LinkResource> results,
        HashSet<string> seenPaths,
        IEnumerable<string>? customFolders,
        int maxDocs)
    {
        var roots = new List<(string Dir, string Label)>();
        AddIfExists(roots, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "桌面文档");
        AddIfExists(roots, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "文档目录");
        string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        AddIfExists(roots, downloads, "下载目录");

        if (customFolders is not null)
        {
            foreach (string folder in customFolders)
                AddIfExists(roots, folder, "自定义目录");
        }

        var collected = new List<(string Path, string Label, DateTimeOffset ModifiedUtc)>();
        foreach (var (dir, label) in roots)
        {
            WalkDirectoryShallow(dir, label, maxDepth: 2, currentDepth: 0, collected, limit: maxDocs * 3);
        }

        foreach (var item in collected
                     .OrderByDescending(x => x.ModifiedUtc)
                     .Take(maxDocs))
        {
            if (!seenPaths.Add(item.Path)) continue;
            string name = Path.GetFileNameWithoutExtension(item.Path);
            string ext = Path.GetExtension(item.Path).TrimStart('.').ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("~$")) continue;

            results.Add(new LinkResource
            {
                Title = name,
                Path = item.Path,
                Kind = "file",
                UsageNote = $"{item.Label} · {ext} 文档",
                AutoDiscovered = true,
                SourceOrigin = "local_doc",
                OwnedOrAvailable = true,
                ShareWithAi = true,
                LastModifiedUtc = item.ModifiedUtc
            });
        }
    }

    private static void WalkDirectoryShallow(
        string dir,
        string label,
        int maxDepth,
        int currentDepth,
        List<(string Path, string Label, DateTimeOffset ModifiedUtc)> acc,
        int limit)
    {
        if (acc.Count >= limit || currentDepth > maxDepth) return;
        try
        {
            foreach (string file in Directory.EnumerateFiles(dir))
            {
                if (acc.Count >= limit) return;
                string ext = Path.GetExtension(file);
                if (!UsefulDocExtensions.Contains(ext)) continue;
                try
                {
                    var fi = new FileInfo(file);
                    if (fi.Length <= 0) continue;
                    acc.Add((file, label, new DateTimeOffset(fi.LastWriteTimeUtc, TimeSpan.Zero)));
                }
                catch { }
            }

            if (currentDepth < maxDepth)
            {
                foreach (string sub in Directory.EnumerateDirectories(dir))
                {
                    if (acc.Count >= limit) return;
                    string subName = Path.GetFileName(sub);
                    if (subName.StartsWith(".") || SkipDirNames.Any(s => s.Equals(subName, StringComparison.OrdinalIgnoreCase)))
                        continue;
                    WalkDirectoryShallow(sub, label, maxDepth, currentDepth + 1, acc, limit);
                }
            }
        }
        catch { }
    }

    private static void ScanBrowserBookmarks(List<LinkResource> results, HashSet<string> seenPaths, int maxBookmarks)
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] bookmarkFiles =
        [
            Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Bookmarks"),
            Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Bookmarks")
        ];

        int count = 0;
        foreach (string bmFile in bookmarkFiles)
        {
            if (count >= maxBookmarks || !File.Exists(bmFile)) continue;
            try
            {
                string json = File.ReadAllText(bmFile);
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("roots", out var rootsEl)) continue;
                foreach (var prop in rootsEl.EnumerateObject())
                {
                    ExtractBookmarkNode(prop.Value, results, seenPaths, ref count, maxBookmarks);
                }
            }
            catch { }
        }
    }

    private static void ExtractBookmarkNode(
        JsonElement node,
        List<LinkResource> results,
        HashSet<string> seenPaths,
        ref int count,
        int maxBookmarks)
    {
        if (count >= maxBookmarks || node.ValueKind != JsonValueKind.Object) return;
        string type = node.TryGetProperty("type", out var tEl) ? tEl.GetString() ?? "" : "";
        if (type == "url")
        {
            string url = node.TryGetProperty("url", out var uEl) ? uEl.GetString()?.Trim() ?? "" : "";
            string name = node.TryGetProperty("name", out var nEl) ? nEl.GetString()?.Trim() ?? "" : "";
            if (!LinkCatalogService.IsWebsite(url)) return;
            // Skip sensitive auth/payment URLs
            if (url.ContainsIgnoreCase("login") || url.ContainsIgnoreCase("oauth") ||
                url.ContainsIgnoreCase("token=") || url.ContainsIgnoreCase("password"))
                return;
            if (!seenPaths.Add(url)) return;

            var res = new LinkResource
            {
                Title = string.IsNullOrWhiteSpace(name) ? LinkCatalogService.CleanDisplayName(url) : (name.Length > 42 ? name[..42] + "…" : name),
                Path = url,
                Kind = "web",
                UsageNote = "浏览器收藏书签",
                AutoDiscovered = true,
                SourceOrigin = "bookmark",
                OwnedOrAvailable = true,
                ShareWithAi = true
            };
            Helix.Core.Dispatch.ResourceDispatchEngine.EnrichResourceProfile(res);
            results.Add(res);
            count++;
            return;
        }

        if (node.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                if (count >= maxBookmarks) return;
                ExtractBookmarkNode(child, results, seenPaths, ref count, maxBookmarks);
            }
        }
    }

    private static void AddIfExists(List<(string Dir, string Label)> list, string? dir, string label)
    {
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir) &&
            !list.Any(x => x.Dir.Equals(dir, StringComparison.OrdinalIgnoreCase)))
        {
            list.Add((dir!, label));
        }
    }
}
