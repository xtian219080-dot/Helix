using Helix.Core.Models;

namespace Helix.Core.Link;

public enum ResourceMatchStatus
{
    NotFound,
    Single,
    Ambiguous
}

public sealed record ResourceMatchResult(
    ResourceMatchStatus Status,
    LinkResource? Match,
    List<LinkResource> Candidates);

/// <summary>
/// Link — Global Resource Manager. Replaces legacy per-workspace resource lists with a unified,
/// deduplicated, alias-aware resource catalog with system-component filtering.
/// </summary>
public static class LinkCatalogService
{
    private static readonly HashSet<string> SystemNoiseExecutables = new(StringComparer.OrdinalIgnoreCase)
    {
        "TextInputHost.exe",
        "SearchHost.exe",
        "SearchApp.exe",
        "ShellExperienceHost.exe",
        "StartMenuExperienceHost.exe",
        "LockApp.exe",
        "ApplicationFrameHost.exe",
        "SystemSettings.exe",
        "PickerHost.exe",
        "CredentialUIBroker.exe",
        "RuntimeBroker.exe",
        "dwm.exe",
        "ctfmon.exe",
        "conhost.exe",
        "dllhost.exe",
        "sihost.exe",
        "taskhostw.exe",
        "SecurityHealthSystray.exe"
    };

    private static readonly Dictionary<string, string[]> BuiltInAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["qq"] = ["qq", "qq.exe", "qqnt", "tencent qq", "腾讯qq"],
        ["wechat"] = ["wechat", "weixin", "微信", "wechat.exe", "weixin.exe"],
        ["chrome"] = ["chrome", "google chrome", "谷歌浏览器", "浏览器"],
        ["msedge"] = ["edge", "msedge", "microsoft edge", "浏览器"],
        ["notepad"] = ["记事本", "notepad", "notepad.exe"],
        ["calc"] = ["计算器", "calc", "calc.exe"],
        ["explorer"] = ["资源管理器", "文件管理器", "文件夹", "explorer", "explorer.exe"],
        ["mspaint"] = ["画图", "mspaint", "mspaint.exe"],
        ["code"] = ["vscode", "vs code", "visual studio code", "code", "code.exe"],
        ["wt"] = ["终端", "terminal", "windows terminal", "wt", "wt.exe"],
        ["github"] = ["github", "git hub"],
        ["chatgpt"] = ["chatgpt", "gpt"],
        ["gemini"] = ["gemini", "google gemini"],
        ["notebooklm"] = ["notebooklm", "notebook lm"],
        ["pubmed"] = ["pubmed", "文献检索"],
        ["blender"] = ["blender", "blender.exe"],
        ["antigravity"] = ["antigravity", "antigravity.exe", "agy", "google antigravity"]
    };

    public static bool IsSystemNoisePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string file = GetBaseName(path);
        return SystemNoiseExecutables.Contains(file);
    }

    public static bool IsWebsite(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        return Uri.TryCreate(path.Trim(), UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
               !string.IsNullOrWhiteSpace(uri.Host);
    }

    public static bool IsLocalWindowsPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length < 3) return false;
        char c = char.ToLowerInvariant(path[0]);
        return c is >= 'a' and <= 'z' && path[1] == ':' && (path[2] == '\\' || path[2] == '/');
    }

    public static string InferKind(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "capability";
        if (IsWebsite(path)) return "web";
        string lower = path.Trim().ToLowerInvariant();
        if (lower.EndsWith(".exe") || lower.EndsWith(".lnk") || lower.EndsWith(".appref-ms"))
            return "app";
        if (lower.EndsWith(".url")) return "web";
        if (Directory.Exists(path)) return "folder";
        return "file";
    }

    public static string GetBaseName(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        int idx = path.LastIndexOfAny(['\\', '/']);
        return idx >= 0 && idx + 1 < path.Length ? path[(idx + 1)..] : path;
    }

    public static string CleanDisplayName(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "未命名";
        if (IsWebsite(path) && Uri.TryCreate(path, UriKind.Absolute, out var uri))
            return uri.Host.ReplaceIgnoreCase("www.", "");

        string name = GetBaseName(path.Trim());
        foreach (string ext in new[] { ".exe", ".lnk", ".url" })
        {
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase) && name.Length > ext.Length)
            {
                name = name[..^ext.Length];
                break;
            }
        }
        return string.IsNullOrWhiteSpace(name) ? path.Trim() : name;
    }

    public static void SeedDefaultResources(HelixState state)
    {
        var defaults = new (string Title, string Path, string Kind, string Note, string[] Tags, string[] Aliases)[]
        {
            ("NotebookLM", "https://notebooklm.google.com/", "web", "医学教材与资料整理助手", ["医学学习", "学习"], ["notebook lm"]),
            ("PubMed", "https://pubmed.ncbi.nlm.nih.gov/", "web", "生物医学文献检索数据库", ["医学学习", "学习"], ["文献"]),
            ("GitHub", "https://github.com/", "web", "代码托管与开源协作", ["编程开发", "开发"], ["git"]),
            ("ChatGPT", "https://chatgpt.com/", "web", "网页版 AI 助手", ["学习", "开发"], ["gpt"]),
            ("Gemini", "https://gemini.google.com/", "web", "Google AI 助手", ["学习", "开发"], []),
            ("记事本", "notepad.exe", "app", "轻量级纯文本记录", ["医学学习", "编程开发"], ["notepad"]),
            ("计算器", "calc.exe", "app", "系统计算器", ["医学学习"], ["calc"]),
            ("资源管理器", "explorer.exe", "app", "浏览本地文件与目录", ["编程开发", "动画创作"], ["文件夹", "explorer"]),
            ("Blender", "https://www.blender.org/", "web", "3D 与动画创作工具", ["动画创作"], [])
        };

        foreach (var d in defaults)
        {
            if (state.Resources.Any(r => r.Path.Equals(d.Path, StringComparison.OrdinalIgnoreCase) ||
                                         r.Title.Equals(d.Title, StringComparison.OrdinalIgnoreCase)))
                continue;
            var res = new LinkResource
            {
                Title = d.Title,
                Path = d.Path,
                Kind = d.Kind,
                UsageNote = d.Note,
                Tags = d.Tags.ToList(),
                Aliases = d.Aliases.ToList(),
                ShareWithAi = true
            };
            Helix.Core.Dispatch.ResourceDispatchEngine.EnrichResourceProfile(res);
            state.Resources.Add(res);
        }

        Helix.Core.Dispatch.ResourceDispatchEngine.EnrichKnownResourceProfiles(state);
        EnsureDefaultSceneRules(state);
    }

    public static void EnsureDefaultSceneRules(HelixState state)
    {
        var templates = new (string Name, string[] Triggers, string Tag)[]
        {
            ("医学学习", ["学习", "医学", "医学学习", "看书", "复习"], "医学学习"),
            ("编程开发", ["开发", "编程", "编程开发", "写代码"], "编程开发"),
            ("动画创作", ["动画", "动画创作", "创作", "画画"], "动画创作")
        };

        foreach (var tpl in templates)
        {
            if (state.SceneRules.Any(s => s.Name.Equals(tpl.Name, StringComparison.OrdinalIgnoreCase)))
                continue;
            var ids = state.Resources
                .Where(r => r.Tags.Any(t => t.Equals(tpl.Tag, StringComparison.OrdinalIgnoreCase)))
                .Select(r => r.Id)
                .ToList();
            if (ids.Count > 0)
            {
                state.SceneRules.Add(new ScenePrepRule
                {
                    Name = tpl.Name,
                    Triggers = tpl.Triggers.ToList(),
                    ResourceIds = ids,
                    Tags = [tpl.Tag]
                });
            }
        }
    }

    public static bool MergeDiscoveredResources(HelixState state, IEnumerable<LinkResource> discovered)
    {
        bool changed = false;
        foreach (var item in discovered)
        {
            if (string.IsNullOrWhiteSpace(item.Path) || IsSystemNoisePath(item.Path)) continue;
            bool exists = state.Resources.Any(r =>
                r.Path.Equals(item.Path, StringComparison.OrdinalIgnoreCase));
            if (exists) continue;
            item.AutoDiscovered = true;
            if (string.IsNullOrWhiteSpace(item.Title)) item.Title = CleanDisplayName(item.Path);
            if (string.IsNullOrWhiteSpace(item.Kind)) item.Kind = InferKind(item.Path);
            Helix.Core.Dispatch.ResourceDispatchEngine.EnrichResourceProfile(item);
            state.Resources.Add(item);
            changed = true;
        }
        return changed;
    }

    public static ResourceMatchResult Resolve(IEnumerable<LinkResource> resources, string query)
    {
        string q = query.Trim();
        if (string.IsNullOrEmpty(q))
            return new ResourceMatchResult(ResourceMatchStatus.NotFound, null, []);

        var list = resources.Where(r => !string.IsNullOrWhiteSpace(r.Path)).ToList();

        // 1. Direct exact / clean-name / alias match
        var exact = list.Where(r => MatchesExactOrAlias(r, q)).ToList();
        var dedupExact = DeduplicateByPath(exact);
        if (dedupExact.Count == 1)
            return new ResourceMatchResult(ResourceMatchStatus.Single, dedupExact[0], dedupExact);
        if (dedupExact.Count > 1)
            return new ResourceMatchResult(ResourceMatchStatus.Ambiguous, null, dedupExact);

        // 2. Partial contains match (title or cleaned exe name)
        var partial = list.Where(r =>
            r.Title.ContainsIgnoreCase(q) ||
            CleanDisplayName(r.Path).ContainsIgnoreCase(q) ||
            r.Aliases.Any(a => a.ContainsIgnoreCase(q))).ToList();
        var dedupPartial = DeduplicateByPath(partial);
        if (dedupPartial.Count == 1)
            return new ResourceMatchResult(ResourceMatchStatus.Single, dedupPartial[0], dedupPartial);
        if (dedupPartial.Count > 1)
            return new ResourceMatchResult(ResourceMatchStatus.Ambiguous, null, dedupPartial);

        // 3. Direct website URL
        if (IsWebsite(q))
        {
            var adHoc = new LinkResource
            {
                Title = CleanDisplayName(q),
                Path = q,
                Kind = "web"
            };
            return new ResourceMatchResult(ResourceMatchStatus.Single, adHoc, [adHoc]);
        }

        return new ResourceMatchResult(ResourceMatchStatus.NotFound, null, []);
    }

    /// <summary>
    /// Searches across ALL discovered PC apps, local documents, bookmarks, and registered web resources,
    /// highlighting forgotten local documents untouched for &gt;= 7 days.
    /// </summary>
    public static List<(LinkResource Resource, bool IsForgotten, int DaysUntouched)> SearchLocalAndForgotten(
        IEnumerable<LinkResource> resources,
        string? keyword,
        DateTimeOffset nowUtc,
        int maxResults = 8)
    {
        string q = (keyword ?? "").Trim();
        var tokens = q.Split([' ', '，', '、', ',', ';', '；'], StringSplitOptions.RemoveEmptyEntries);
        var scored = new List<(LinkResource Res, double Score, bool Forgotten, int Days)>();

        foreach (var r in resources)
        {
            if (!r.OwnedOrAvailable || string.IsNullOrWhiteSpace(r.Path)) continue;
            int days = r.LastModifiedUtc is not null ? Math.Max(0, (int)(nowUtc - r.LastModifiedUtc.Value).TotalDays) : 0;
            bool forgotten = r.Kind == "file" && days >= 7;

            double score = 0;
            if (tokens.Length == 0)
            {
                score = forgotten ? 3.0 : (r.Kind == "file" ? 2.0 : 1.0);
            }
            else
            {
                foreach (string tok in tokens)
                {
                    if (r.Title.ContainsIgnoreCase(tok)) score += 3.5;
                    if (r.Path.ContainsIgnoreCase(tok)) score += 1.5;
                    if (r.UsageNote.ContainsIgnoreCase(tok)) score += 1.5;
                    if (r.Tags.Any(t => t.ContainsIgnoreCase(tok))) score += 2.0;
                    if (r.Strengths.Any(s => s.ContainsIgnoreCase(tok))) score += 2.0;
                    if (r.Aliases.Any(a => a.ContainsIgnoreCase(tok))) score += 2.5;
                }
                if (score > 0 && forgotten) score += 0.6;
            }

            if (score > 0)
                scored.Add((r, score, forgotten, days));
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Res.UsageCount)
            .Take(maxResults)
            .Select(x => (x.Res, x.Forgotten, x.Days))
            .ToList();
    }

    private static bool MatchesExactOrAlias(LinkResource r, string q)
    {
        string baseName = GetBaseName(r.Path);
        string cleanName = CleanDisplayName(r.Path);

        if (r.Title.Equals(q, StringComparison.OrdinalIgnoreCase)) return true;
        if (baseName.Equals(q, StringComparison.OrdinalIgnoreCase)) return true;
        if (cleanName.Equals(q, StringComparison.OrdinalIgnoreCase)) return true;
        if (r.Aliases.Any(a => a.Equals(q, StringComparison.OrdinalIgnoreCase))) return true;

        // Check built-in alias groups (e.g. "QQ" matches "QQ.exe" / "Tencent QQ")
        foreach (var group in BuiltInAliases.Values)
        {
            bool queryInGroup = group.Any(g => g.Equals(q, StringComparison.OrdinalIgnoreCase));
            if (!queryInGroup) continue;
            bool resInGroup = group.Any(g =>
                r.Title.Equals(g, StringComparison.OrdinalIgnoreCase) ||
                baseName.Equals(g, StringComparison.OrdinalIgnoreCase) ||
                cleanName.Equals(g, StringComparison.OrdinalIgnoreCase));
            if (resInGroup) return true;
        }
        return false;
    }

    private static List<LinkResource> DeduplicateByPath(List<LinkResource> items)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<LinkResource>();
        foreach (var item in items)
        {
            if (seen.Add(item.Path)) result.Add(item);
        }
        return result;
    }
}
