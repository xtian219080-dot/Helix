using System.Text.Json;
using Helix.Core.Storage;

namespace Helix.Core.Blocks;

public sealed record ParsedAssistantOutput(
    string CleanText,
    List<AgentToolCall> ToolCalls,
    AdaptiveSurface? Surface);

/// <summary>
/// Safely parses structured tool calls and adaptive UI surfaces emitted by ANY OpenAI-compatible model
/// (supports both native OpenAI tool_calls AND fallback fenced ```helix-action / ```helix-surface blocks
/// for models/proxies that strip function-calling parameters).
/// Never exposes raw JSON markup to the user and degrades cleanly to plain text on malformed JSON.
/// </summary>
public static class AdaptiveBlockParser
{
    public static ParsedAssistantOutput ParseAssistantText(string rawText, IReadOnlyList<AgentToolCall>? nativeToolCalls = null)
    {
        var calls = new List<AgentToolCall>();
        if (nativeToolCalls is { Count: > 0 })
            calls.AddRange(nativeToolCalls);

        if (string.IsNullOrWhiteSpace(rawText))
            return new ParsedAssistantOutput("", calls, null);

        string working = rawText;
        AdaptiveSurface? surface = null;

        // 1. Extract optional ```helix-action ... ``` blocks (fallback for providers without native tool_calls)
        working = ExtractFencedBlocks(working, "helix-action", json =>
        {
            TryParseActionJson(json, calls);
        });

        // 2. Extract optional ```helix-surface ... ``` blocks (7 composable UI primitives)
        working = ExtractFencedBlocks(working, "helix-surface", json =>
        {
            var parsed = TryParseSurfaceJson(json);
            if (parsed is not null)
                surface = parsed;
        });

        // Collapse excessive blank lines left after removing structured blocks
        string clean = working.Trim();
        while (clean.Contains("\n\n\n"))
            clean = clean.Replace("\n\n\n", "\n\n");

        return new ParsedAssistantOutput(clean, calls, surface);
    }

    public static AdaptiveSurface? TryParseSurfaceJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var surface = JsonSerializer.Deserialize<AdaptiveSurface>(json, HelixStore.JsonOptions);
            if (surface is null || surface.Blocks.Count == 0) return null;
            SanitizeSurface(surface);
            return surface;
        }
        catch
        {
            return null;
        }
    }

    private static void TryParseActionJson(string json, List<AgentToolCall> target)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in root.EnumerateArray())
                    AppendSingleAction(el, target);
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                AppendSingleAction(root, target);
            }
        }
        catch
        {
            // Safe degradation: ignore malformed action JSON
        }
    }

    private static void AppendSingleAction(JsonElement el, List<AgentToolCall> target)
    {
        if (el.ValueKind != JsonValueKind.Object) return;
        string name = "";
        if (el.TryGetProperty("tool", out var t1) && t1.ValueKind == JsonValueKind.String) name = t1.GetString() ?? "";
        else if (el.TryGetProperty("name", out var t2) && t2.ValueKind == JsonValueKind.String) name = t2.GetString() ?? "";
        else if (el.TryGetProperty("action", out var t3) && t3.ValueKind == JsonValueKind.String) name = t3.GetString() ?? "";
        if (string.IsNullOrWhiteSpace(name)) return;

        string argsJson = el.TryGetProperty("arguments", out var argsEl)
            ? argsEl.GetRawText()
            : el.GetRawText();

        target.Add(new AgentToolCall
        {
            Name = name.Trim(),
            ArgumentsJson = argsJson
        });
    }

    private static string ExtractFencedBlocks(string input, string fenceLang, Action<string> onJson)
    {
        string openTag = "```" + fenceLang;
        int searchFrom = 0;
        var sb = new System.Text.StringBuilder(input.Length);

        while (searchFrom < input.Length)
        {
            int start = input.IndexOf(openTag, searchFrom, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
            {
                sb.Append(input, searchFrom, input.Length - searchFrom);
                break;
            }

            sb.Append(input, searchFrom, start - searchFrom);
            int lineEnd = input.IndexOf('\n', start + openTag.Length);
            if (lineEnd < 0)
            {
                // Incomplete fence during streaming or malformed tail — drop raw marker safely
                break;
            }

            int close = input.IndexOf("```", lineEnd + 1, StringComparison.Ordinal);
            if (close < 0)
            {
                string maybeJson = input[(lineEnd + 1)..].Trim();
                onJson(maybeJson);
                break;
            }

            string body = input[(lineEnd + 1)..close].Trim();
            onJson(body);
            searchFrom = close + 3;
        }

        return sb.ToString();
    }

    private static void SanitizeSurface(AdaptiveSurface surface)
    {
        if (string.IsNullOrWhiteSpace(surface.Id))
            surface.Id = "sf-" + Guid.NewGuid().ToString("N")[..8];
        if (surface.Blocks.Count > 6)
            surface.Blocks = surface.Blocks.Take(6).ToList();

        foreach (var b in surface.Blocks)
        {
            if (string.IsNullOrWhiteSpace(b.Id))
                b.Id = Guid.NewGuid().ToString("N")[..8];
            b.Kind = (b.Kind ?? "summary").Trim().ToLowerInvariant();
            if (b.Kind is not ("summary" or "checklist" or "resources" or "compare" or "choice" or "keypoints" or "status"))
                b.Kind = "summary";

            foreach (var item in b.Items)
            {
                if (string.IsNullOrWhiteSpace(item.Id))
                    item.Id = Guid.NewGuid().ToString("N")[..6];
                item.Action = SanitizeAction(item.Action);
            }
            foreach (var res in b.Resources)
            {
                res.PrimaryAction = SanitizeAction(res.PrimaryAction);
                res.SecondaryAction = SanitizeAction(res.SecondaryAction);
            }
            b.Actions = b.Actions.Select(SanitizeAction).Where(a => a is not null).Cast<BlockAction>().ToList();
        }

        if (surface.SteeringChips.Count == 0 && surface.Mode == "focus")
        {
            surface.SteeringChips = BuildDefaultSteeringChips(surface.Title);
        }
    }

    private static BlockAction? SanitizeAction(BlockAction? action)
    {
        if (action is null) return null;
        action.Type = (action.Type ?? "send_prompt").Trim().ToLowerInvariant();
        // Whitelist ONLY safe controlled action types (never arbitrary shell/exec)
        if (action.Type is not ("open_resource" or "handoff_resource" or "open_url" or "steer" or "send_prompt" or "promote_focus" or "dismiss"))
            return null;

        // Strictly drop unsafe URL schemes (e.g. javascript:, file://, cmd:) for open_url
        if (action.Type == "open_url" && !Helix.Core.Link.LinkCatalogService.IsWebsite(action.Target))
            return null;

        return action;
    }

    public static List<SteeringChip> BuildDefaultSteeringChips(string topic) =>
    [
        new SteeringChip { Label = "挖深一点", Direction = "deeper", Prompt = $"围绕「{topic}」再往深处挖一层底层机制或关键原理" },
        new SteeringChip { Label = "1 分钟极简版", Direction = "simpler", Prompt = $"我现在有点累，把「{topic}」浓缩成 1 分钟就能扫完的极简版" },
        new SteeringChip { Label = "我来讲，你挑刺", Direction = "user_lead", Prompt = $"换我来主导：我先用自己的话复述「{topic}」，你听完帮我挑漏洞并补充" }
    ];
}
