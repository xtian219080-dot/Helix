using System.Text;
using Helix.Core.Context;
using Helix.Core.Link;
using Helix.Core.Models;

namespace Helix.Core.Actions;

public sealed record PlannedPrepIntent(
    bool Matched,
    double Confidence,
    HelixMatter? Matter,
    string TargetToolQuery,
    LinkResource? AuthorizedResource,
    ActionRun? Plan,
    string Reason);

/// <summary>
/// Semantic Intent-to-Prep Planner.
/// Recognizes natural work-preparation utterances ("我要开发下一代了", "继续 Helix",
/// "开始做下一代", "把研发提示词放进 Antigravity", etc.) without hardcoding a single trigger phrase,
/// and emits a structured, risk-tagged, verifiable ActionRun plan.
/// </summary>
public static class ActionPlanner
{
    private static readonly string[] PrepActionCues =
    [
        "开发", "继续", "开始", "推进", "准备", "放进", "放到", "发给", "复制到", "进入", "启动", "打开"
    ];

    private static readonly string[] PromptCues =
    [
        "提示词", "prompt", "研发", "下一代", "v0.16", "helix"
    ];

    private static readonly string[] QuestionGuards =
    [
        "?", "？", "为什么", "怎么设计", "如何实现", "是什么", "有哪些", "区别", "解释一下", "讨论"
    ];

    public static PlannedPrepIntent TryPlanIntentToPrep(
        HelixState state,
        string rawInput,
        PulseSnapshot? perception,
        DateTimeOffset nowUtc)
    {
        string text = (rawInput ?? "").Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 80)
            return new PlannedPrepIntent(false, 0, null, "", null, null, "Not a short prep utterance");

        // Do not hijack analytical questions or discussions
        if (QuestionGuards.Any(q => text.ContainsIgnoreCase(q)))
            return new PlannedPrepIntent(false, 0, null, "", null, null, "Question or discussion intent");

        MatterContextAssembler.EnsureDefaultMatters(state);

        // Extract semantic feature signals
        bool hasActionCue = PrepActionCues.Any(c => text.ContainsIgnoreCase(c));
        bool hasPromptCue = PromptCues.Any(c => text.ContainsIgnoreCase(c));
        if (!hasActionCue && !hasPromptCue)
            return new PlannedPrepIntent(false, 0, null, "", null, null, "No prep or continuity cue");

        // Identify candidate Matter semantically
        var matter = FindBestMatterForPrep(state, text, perception, nowUtc, out double matterScore);
        if (matter is null || matterScore < 2.0)
            return new PlannedPrepIntent(false, 0, null, "", null, null, "No high-confidence target Matter");

        // Determine target tool (explicitly mentioned in utterance OR Matter's preferred tool)
        string toolQuery = DetectMentionedTool(state, text, matter);
        if (string.IsNullOrWhiteSpace(toolQuery))
            return new PlannedPrepIntent(false, 0, matter, "", null, null, "No target tool associated with Matter");

        // Strictly resolve tool ONLY from authorized LinkResource catalog (never arbitrary shell!)
        var resMatch = LinkCatalogService.Resolve(state.Resources, toolQuery);
        LinkResource? authorized = resMatch.Status == ResourceMatchStatus.Single
            ? resMatch.Match
            : resMatch.Candidates.FirstOrDefault();

        double confidence = Math.Min(0.98, 0.55 + Math.Min(0.30, matterScore * 0.08) + (hasActionCue ? 0.12 : 0) + (hasPromptCue ? 0.08 : 0));
        if (confidence < 0.72)
            return new PlannedPrepIntent(false, confidence, matter, toolQuery, authorized, null, "Confidence below auto-prep threshold");

        string toolDisplay = authorized?.Title ?? toolQuery;
        var run = BuildStructuredPlan(text, matter, toolDisplay, authorized);

        return new PlannedPrepIntent(
            Matched: true,
            Confidence: Math.Round(confidence, 2),
            Matter: matter,
            TargetToolQuery: toolDisplay,
            AuthorizedResource: authorized,
            Plan: run,
            Reason: $"识别到推进「{matter.Title}」的准备意图（置信度 {confidence:P0}）");
    }

    private static HelixMatter? FindBestMatterForPrep(
        HelixState state,
        string text,
        PulseSnapshot? perception,
        DateTimeOffset nowUtc,
        out double bestScore)
    {
        bestScore = 0;
        HelixMatter? best = null;
        string perceptionHint = perception is not null && perception.IsFresh(nowUtc, 300)
            ? $"{perception.AppName} {perception.WindowTitle}"
            : "";

        foreach (var m in state.Matters.Where(x => x.Status != "archived"))
        {
            double score = 0;
            if (!string.IsNullOrWhiteSpace(m.Title) && text.ContainsIgnoreCase(m.Title))
                score += 6.0;

            foreach (string kw in m.Keywords)
            {
                if (string.IsNullOrWhiteSpace(kw)) continue;
                if (text.ContainsIgnoreCase(kw))
                    score += kw.Length >= 4 ? 2.6 : 2.0;
                else if (!string.IsNullOrWhiteSpace(perceptionHint) && perceptionHint.ContainsIgnoreCase(kw))
                    score += 0.6;
            }

            if (!string.IsNullOrWhiteSpace(m.PreferredToolHint) && text.ContainsIgnoreCase(m.PreferredToolHint))
                score += 3.2;

            // Strong semantic boost for dev-continuation phrases when Matter is a dev project
            bool devContinuation = (text.ContainsIgnoreCase("下一代") || text.ContainsIgnoreCase("研发提示词") || text.ContainsIgnoreCase("继续 helix") || text.ContainsIgnoreCase("继续helix"));
            if (devContinuation && m.Keywords.Any(k => k.ContainsIgnoreCase("helix") || k.ContainsIgnoreCase("下一代")))
                score += 2.5;

            if (score > bestScore)
            {
                bestScore = score;
                best = m;
            }
        }

        return best;
    }

    private static string DetectMentionedTool(HelixState state, string text, HelixMatter matter)
    {
        // 1. Check if any registered authorized resource title/alias is directly mentioned
        foreach (var r in state.Resources)
        {
            if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Length < 2) continue;
            if (text.ContainsIgnoreCase(r.Title))
                return r.Title;
            foreach (var alias in r.Aliases)
            {
                if (!string.IsNullOrWhiteSpace(alias) && alias.Length >= 3 && text.ContainsIgnoreCase(alias))
                    return r.Title;
            }
        }

        // 2. Check common known tool hints
        if (text.ContainsIgnoreCase("antigravity"))
            return "Antigravity";

        // 3. Fall back to the Matter's preferred tool
        return matter.PreferredToolHint;
    }

    private static ActionRun BuildStructuredPlan(
        string intentText,
        HelixMatter matter,
        string toolDisplay,
        LinkResource? authorizedResource)
    {
        var run = new ActionRun
        {
            IntentText = intentText,
            MatterId = matter.Id,
            MatterTitle = matter.Title,
            TargetToolName = toolDisplay,
            TargetResourceId = authorizedResource?.Id,
            Status = "planning",
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        run.Steps.Add(new ActionStep
        {
            Kind = ActionStepKind.IdentifyMatter,
            Label = $"定位事情：{matter.Title}",
            Parameters = new Dictionary<string, string> { ["matterId"] = matter.Id, ["matterTitle"] = matter.Title },
            RiskLevel = ActionRiskLevel.Low,
            TimeoutMs = 1500,
            Retryable = false,
            VerificationMethod = "matter_id_lookup"
        });

        run.Steps.Add(new ActionStep
        {
            Kind = ActionStepKind.AssembleContext,
            Label = "加载受控事情上下文（按 Token 预算）",
            Parameters = new Dictionary<string, string> { ["matterId"] = matter.Id },
            RiskLevel = ActionRiskLevel.Low,
            TimeoutMs = 2000,
            Retryable = true,
            VerificationMethod = "context_snapshot_budget_check"
        });

        run.Steps.Add(new ActionStep
        {
            Kind = ActionStepKind.GenerateBriefPrompt,
            Label = "生成研发交接提示词",
            Parameters = new Dictionary<string, string> { ["matterId"] = matter.Id, ["targetTool"] = toolDisplay },
            RiskLevel = ActionRiskLevel.Low,
            TimeoutMs = 15000,
            Retryable = true,
            VerificationMethod = "non_empty_prompt_length_check"
        });

        run.Steps.Add(new ActionStep
        {
            Kind = ActionStepKind.LaunchAuthorizedApp,
            Label = $"从已授权目录启动 {toolDisplay}",
            Parameters = new Dictionary<string, string>
            {
                ["resourceId"] = authorizedResource?.Id ?? "",
                ["resourceTitle"] = toolDisplay,
                ["authorized"] = authorizedResource is not null ? "true" : "false"
            },
            RiskLevel = ActionRiskLevel.Low,
            TimeoutMs = 8000,
            Retryable = true,
            VerificationMethod = "authorized_catalog_launch"
        });

        run.Steps.Add(new ActionStep
        {
            Kind = ActionStepKind.VerifyAppRunning,
            Label = $"校验 {toolDisplay} 进程与窗口状态",
            Parameters = new Dictionary<string, string> { ["resourceTitle"] = toolDisplay },
            RiskLevel = ActionRiskLevel.Low,
            TimeoutMs = 6000,
            Retryable = true,
            VerificationMethod = "os_process_and_visible_window_check"
        });

        run.Steps.Add(new ActionStep
        {
            Kind = ActionStepKind.WriteClipboard,
            Label = "写入研发提示词到系统剪贴板",
            Parameters = new Dictionary<string, string> { ["target"] = "system_clipboard_text" },
            RiskLevel = ActionRiskLevel.Low,
            TimeoutMs = 3000,
            Retryable = true,
            VerificationMethod = "clipboard_api_write"
        });

        run.Steps.Add(new ActionStep
        {
            Kind = ActionStepKind.VerifyClipboard,
            Label = "读回并校验剪贴板长度与摘要",
            Parameters = new Dictionary<string, string> { ["method"] = "length_and_sha256_match" },
            RiskLevel = ActionRiskLevel.Low,
            TimeoutMs = 3000,
            Retryable = true,
            VerificationMethod = "clipboard_readback_sha256"
        });

        return run;
    }

    /// <summary>
    /// Deterministic structured R&amp;D handoff prompt builder from a Matter's controlled state.
    /// Used directly offline or as structured backbone when generating handoff briefs.
    /// </summary>
    public static string BuildDeterministicHandoffPrompt(HelixMatter matter, string targetTool, IReadOnlyList<StrandMessage> recentMatterTurns)
    {
        var sb = new StringBuilder(1024);
        sb.AppendLine($"# 继续推进：{matter.Title}");
        sb.AppendLine();
        if (!string.IsNullOrWhiteSpace(matter.Goal))
        {
            sb.AppendLine("## 目标");
            sb.AppendLine(matter.Goal);
            sb.AppendLine();
        }
        if (!string.IsNullOrWhiteSpace(matter.Summary))
        {
            sb.AppendLine("## 当前进度摘要");
            sb.AppendLine(matter.Summary);
            sb.AppendLine();
        }
        if (matter.Decisions.Count > 0)
        {
            sb.AppendLine("## 既定架构与产品决定");
            foreach (var d in matter.Decisions) sb.AppendLine($"- {d}");
            sb.AppendLine();
        }
        if (matter.Constraints.Count > 0)
        {
            sb.AppendLine("## 关键约束与红线");
            foreach (var c in matter.Constraints) sb.AppendLine($"- {c}");
            sb.AppendLine();
        }
        if (matter.NextSteps.Count > 0)
        {
            sb.AppendLine("## 下一步行动清单");
            for (int i = 0; i < matter.NextSteps.Count; i++)
                sb.AppendLine($"{i + 1}. {matter.NextSteps[i]}");
            sb.AppendLine();
        }
        if (recentMatterTurns.Count > 0)
        {
            sb.AppendLine("## 最近关键上下文要点");
            foreach (var turn in recentMatterTurns.TakeLastCompat(2))
            {
                string excerpt = turn.Content.Replace('\r', ' ').Replace('\n', ' ').Trim();
                if (excerpt.Length > 140) excerpt = excerpt[..140] + "…";
                sb.AppendLine($"- [{turn.Role}] {excerpt}");
            }
            sb.AppendLine();
        }
        sb.AppendLine($"请在 {targetTool} 中直接基于当前仓库代码继续检查、实现并验证上述下一步，不虚报未验证结果。");
        return sb.ToString();
    }
}
