using Helix.Core.Link;
using Helix.Core.Models;

namespace Helix.Core.Reach;

public enum IntentActionKind
{
    SendToNexus,
    DirectOpenResource,
    DisambiguateResource,
    ResourceNotFound,
    ConfirmHighRiskOpen,
    PrepareScene,
    ContinueRecentActivity
}

public sealed record IntentDecision(
    IntentActionKind Kind,
    string Query = "",
    LinkResource? Resource = null,
    List<LinkResource>? Candidates = null,
    ScenePrepRule? Scene = null,
    string Reason = "");

/// <summary>
/// Reach + Axis — Intent router and unified execution permission tiers.
/// Eliminates redundant confirmation popups for known/low-risk actions ("打开 QQ", "打开 GitHub")
/// while keeping inline Helix safeguards for unknown executables, ambiguity, or destructive actions.
/// </summary>
public static class IntentRouter
{
    private static readonly string[] DestructiveKeywords = ["删除", "清空磁盘", "格式化", "付款", "转账", "群发"];

    public static IntentDecision Route(HelixState state, string rawInput, bool hasAttachments = false)
    {
        string text = rawInput.Trim();
        if (string.IsNullOrEmpty(text) || hasAttachments)
            return new IntentDecision(IntentActionKind.SendToNexus, text);

        // 1. Direct "打开 / 启动 ..." intent
        if (TryExtractOpenQuery(text, out string target))
        {
            if (string.IsNullOrWhiteSpace(target))
                return new IntentDecision(IntentActionKind.SendToNexus, text);

            var match = LinkCatalogService.Resolve(state.Resources, target);
            if (match.Status == ResourceMatchStatus.Single && match.Match is not null)
            {
                // Low-risk known/registered resource or valid URL: execute directly with ZERO confirmation!
                if (state.Config.DirectOpenLowRisk || LinkCatalogService.IsWebsite(match.Match.Path))
                    return new IntentDecision(IntentActionKind.DirectOpenResource, target, match.Match);

                return new IntentDecision(
                    IntentActionKind.ConfirmHighRiskOpen,
                    target,
                    match.Match,
                    Reason: "你已关闭低风险直达，确认打开此资源？");
            }

            if (match.Status == ResourceMatchStatus.Ambiguous)
                return new IntentDecision(
                    IntentActionKind.DisambiguateResource,
                    target,
                    Candidates: match.Candidates,
                    Reason: $"找到 {match.Candidates.Count} 个同名或相近资源，请选择：");

            // Direct unknown local Windows path -> inline confirm (not blind exec, not Win32 popup!)
            if (LinkCatalogService.IsLocalWindowsPath(target))
            {
                var adHoc = new LinkResource
                {
                    Title = LinkCatalogService.CleanDisplayName(target),
                    Path = target,
                    Kind = LinkCatalogService.InferKind(target)
                };
                return new IntentDecision(
                    IntentActionKind.ConfirmHighRiskOpen,
                    target,
                    adHoc,
                    Reason: "首次运行未登记的本地路径，请确认来源可信：");
            }

            return new IntentDecision(
                IntentActionKind.ResourceNotFound,
                target,
                Reason: $"未在资源库找到「{target}」，可扫描本机应用、手动添加或直接交给 Helix。");
        }

        // 2. "继续昨天的事情 / 继续上次" -> dynamic continuity
        if (IsContinueRecentIntent(text))
            return new IntentDecision(IntentActionKind.ContinueRecentActivity, text);

        // 3. Dynamic scene preparation ("我想学习", "开始编程开发", "帮我准备动画")
        var scene = MatchScenePrep(state, text);
        if (scene is not null)
        {
            var items = ResolveSceneResources(state, scene);
            if (items.Count > 0)
            {
                return new IntentDecision(
                    IntentActionKind.PrepareScene,
                    text,
                    Candidates: items,
                    Scene: scene,
                    Reason: $"为「{scene.Name}」准备好 {items.Count} 项常用资源");
            }
        }

        // 4. Everything else flows seamlessly to Nexus AI (no rigid keyword walls!)
        return new IntentDecision(IntentActionKind.SendToNexus, text);
    }

    public static bool IsHighRiskPrompt(string text) =>
        DestructiveKeywords.Any(k => text.ContainsIgnoreCase(k));

    public static bool TryExtractOpenQuery(string text, out string target)
    {
        target = "";
        string s = text.Trim();
        if (s.ContainsChar('？') || s.ContainsChar('?') ||
            s.ContainsIgnoreCase("怎么") || s.ContainsIgnoreCase("如何") || s.ContainsIgnoreCase("为什么") ||
            s.ContainsIgnoreCase("不要打开") || s.ContainsIgnoreCase("别打开"))
            return false;

        // Iteratively strip natural conversational lead-ins ("对，你应该打开gemini" -> "打开gemini")
        string[] leadIns =
        [
            "对，", "对,", "对 ", "是的，", "是的,", "嗯，", "嗯,", "行，", "行,", "好，", "好,", "好的，", "好的,",
            "那就", "那你", "那", "你应该", "你就", "你", "请帮我", "帮我直接", "帮我顺手", "帮我", "请",
            "我想", "我要", "给我", "直接", "顺手", "现在", "立刻", "马上"
        ];
        bool stripped = true;
        while (stripped)
        {
            stripped = false;
            foreach (string prefix in leadIns)
            {
                if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    s = s[prefix.Length..].TrimStart();
                    stripped = true;
                    break;
                }
            }
        }

        foreach (string verb in new[] { "打开", "启动", "运行", "open " })
        {
            if (s.StartsWith(verb, StringComparison.OrdinalIgnoreCase))
            {
                string rest = s[verb.Length..].TrimStart(' ', '：', ':', '「', '"', '一', '下');
                if (rest.StartsWith("一下", StringComparison.Ordinal)) rest = rest[2..].TrimStart();
                rest = rest.TrimEnd(' ', '」', '"', '。', '!', '！', '吧', '呀', '啊', '呢');
                if (rest.EndsWith("一下", StringComparison.Ordinal) && rest.Length > 2)
                    rest = rest[..^2].TrimEnd();

                if (rest.Length > 0 && rest.Length <= 80)
                {
                    target = rest;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsContinueRecentIntent(string text)
    {
        string[] phrases = ["继续昨天的事情", "继续昨天", "继续上次", "恢复上次", "接上回"];
        return phrases.Any(p => text.ContainsIgnoreCase(p));
    }

    private static ScenePrepRule? MatchScenePrep(HelixState state, string text)
    {
        // Only trigger scene prep for short direct preparation utterances (not long study questions!)
        if (text.Length > 18 || text.ContainsChar('？') || text.ContainsChar('?')) return null;

        bool hasPrepCue =
            text.StartsWith("我想", StringComparison.Ordinal) ||
            text.StartsWith("我要", StringComparison.Ordinal) ||
            text.StartsWith("开始", StringComparison.Ordinal) ||
            text.StartsWith("准备", StringComparison.Ordinal) ||
            text.StartsWith("帮我准备", StringComparison.Ordinal) ||
            text.StartsWith("继续", StringComparison.Ordinal);

        if (!hasPrepCue) return null;

        // Avoid hijacking specific study questions like "我想学习医学导论的框架" -> let Nexus handle
        if (text.ContainsIgnoreCase("什么") || text.ContainsIgnoreCase("怎么") || text.ContainsIgnoreCase("规划") || text.ContainsIgnoreCase("介绍") || text.ContainsIgnoreCase("导论"))
            return null;

        foreach (var rule in state.SceneRules)
        {
            if (text.ContainsIgnoreCase(rule.Name))
                return rule;
            if (rule.Triggers.Any(t => !string.IsNullOrWhiteSpace(t) && text.ContainsIgnoreCase(t)))
                return rule;
        }
        return null;
    }

    public static List<LinkResource> ResolveSceneResources(HelixState state, ScenePrepRule scene)
    {
        var result = new List<LinkResource>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var id in scene.ResourceIds)
        {
            var r = state.Resources.FirstOrDefault(x => x.Id == id);
            if (r is not null && seen.Add(r.Path)) result.Add(r);
        }
        foreach (var tag in scene.Tags)
        {
            foreach (var r in state.Resources.Where(x => x.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase)))
            {
                if (seen.Add(r.Path)) result.Add(r);
            }
        }
        return result.Take(6).ToList();
    }
}
