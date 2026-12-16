using System.Text;
using Helix.Core.Context;
using Helix.Core.Link;
using Helix.Core.Models;

namespace Helix.Core.Dispatch;

/// <summary>
/// Resource Coordinator &amp; Universal Context Handoff Engine (Helix v0.18).
/// Positions Helix as a rational resource coordinator rather than an all-solving chat silo:
/// 1. Maintains capability profiles (Strengths, SuitableStages) for tools the user ACTUALLY owns.
/// 2. Distinguishes light questions (Helix answers fast) vs. deep/specialist work (recommends &amp; hands off to Gemini, NotebookLM, ChatGPT, Antigravity, PubMed, etc.).
/// 3. Packages bounded Matter + Deep Sense context into a ready-to-paste Handoff Prompt.
/// 4. Tracks outbound dispatches, prompts gentle return check-ins, distills takeaways back into the active Matter, and guides the next resource step.
/// </summary>
public static class ResourceDispatchEngine
{
    private sealed record KnownToolProfile(
        string[] MatchKeys,
        string[] Strengths,
        string[] Stages,
        bool SupportsHandoff,
        string DefaultNote);

    private static readonly KnownToolProfile[] KnownProfiles =
    [
        new(["gemini", "gemini.google.com"],
            ["深度讨论", "联网调研", "长文理解", "多角度思辨"],
            ["understand", "explore", "review"],
            true,
            "Google Gemini — 适合深度概念讨论、复杂分析与联网查证"),
        new(["notebooklm", "notebooklm.google.com"],
            ["教材梳理", "多文档问答", "复习卡片", "资料溯源"],
            ["organize", "review", "understand"],
            true,
            "NotebookLM — 适合围绕整本教材和课程资料整理脉络与复习"),
        new(["chatgpt", "chatgpt.com", "chat.openai.com"],
            ["方案讨论", "创意头脑风暴", "写作润色", "结构化梳理"],
            ["explore", "understand", "organize"],
            true,
            "ChatGPT — 适合方案发散、头脑风暴与结构化写作润色"),
        new(["claude", "claude.ai"],
            ["长文深析", "架构设计", "高质量写作", "代码审阅"],
            ["understand", "explore", "build"],
            true,
            "Claude — 适合深度分析、长文档架构梳理与精细写作"),
        new(["antigravity", "agy"],
            ["代码实现", "项目重构", "多步工程交付", "自动化测试"],
            ["build"],
            true,
            "Antigravity — 适合将定稿方案直接落地为代码、测试与构建"),
        new(["codex"],
            ["代码生成", "工程调试", "重构实现"],
            ["build"],
            true,
            "Codex — 适合聚焦代码编写、调试与重构任务"),
        new(["vscode", "code.exe", "visual studio code"],
            ["本地代码编辑", "调试运行"],
            ["build"],
            false,
            "VS Code — 本地代码编辑器"),
        new(["pubmed", "pubmed.ncbi.nlm.nih.gov"],
            ["生物医学文献检索", "权威临床循证"],
            ["search", "understand"],
            true,
            "PubMed — 生物医学与临床文献权威数据库"),
        new(["deepseek", "chat.deepseek.com"],
            ["深度推理", "数学与逻辑推演", "代码分析"],
            ["understand", "build", "explore"],
            true,
            "DeepSeek — 适合复杂逻辑推演与深度思考"),
        new(["kimi", "kimi.moonshot.cn"],
            ["超长文档速读", "网页论文总结"],
            ["organize", "understand"],
            true,
            "Kimi — 适合超长 PDF/网页文档提炼与总结")
    ];

    private static readonly string[] DeepDiscussionCues =
    [
        "深入讨论", "深度讨论", "深入聊聊", "深聊", "好好聊", "展开讲", "展开分析", "深度分析",
        "全面分析", "系统梳理", "对比分析", "多角度", "辩证", "帮我研究", "调研一下", "深度思考",
        "探讨一下", "深入理解", "彻底搞懂", "讨论一下方案", "头脑风暴", "帮我构思", "润色一下"
    ];

    private static readonly string[] OrganizeReviewCues =
    [
        "整理教材", "整理笔记", "汇总资料", "整理成卡片", "复习提纲", "系统复习", "梳理知识框架",
        "做成笔记", "结合教材", "归纳总结", "复习计划", "期末复习", "整理这份"
    ];

    private static readonly string[] LiteratureSearchCues =
    [
        "查文献", "找文献", "最新论文", "临床研究", "循证", "pubmed", "检索论文", "参考文献"
    ];

    private static readonly string[] BuildCodeCues =
    [
        "写个模块", "重构代码", "实现这个功能", "改一下源码", "修复这个 bug", "写代码实现", "开发功能"
    ];

    private static readonly string[] ExplicitHandoffVerbs =
    [
        "讨论", "聊聊", "问问", "去问", "交给", "转交", "带到", "放进", "发给", "用", "找"
    ];

    /// <summary>
    /// Enriches well-known tools in the user's resource catalog with default Strengths &amp; SuitableStages
    /// without ever overwriting user-customized strengths.
    /// </summary>
    public static void EnrichKnownResourceProfiles(HelixState state)
    {
        foreach (var r in state.Resources)
            EnrichResourceProfile(r);
    }

    public static void EnrichResourceProfile(LinkResource resource)
    {
        if (resource is null) return;
        foreach (var prof in KnownProfiles)
        {
            bool match = prof.MatchKeys.Any(k =>
                resource.Title.ContainsIgnoreCase(k) ||
                resource.Path.ContainsIgnoreCase(k) ||
                resource.Aliases.Any(a => a.ContainsIgnoreCase(k)));
            if (!match) continue;

            if (resource.Strengths.Count == 0)
                resource.Strengths = prof.Strengths.ToList();
            if (resource.SuitableStages.Count == 0)
                resource.SuitableStages = prof.Stages.ToList();
            if (!resource.SupportsContextHandoff && prof.SupportsHandoff)
                resource.SupportsContextHandoff = true;
            if (string.IsNullOrWhiteSpace(resource.UsageNote))
                resource.UsageNote = prof.DefaultNote;
            return;
        }
    }

    /// <summary>
    /// Evaluates whether the user's utterance should be recommended for handoff to a stronger external
    /// resource the user actually owns, OR handled directly inside Helix (light questions).
    /// </summary>
    public static ResourceDispatchPlan EvaluateDispatch(
        HelixState state,
        HelixMatter? matter,
        string userInput,
        DeepSenseSnapshot? deepSense,
        PulseSnapshot? pulse,
        bool excludeAmbientSense = false)
    {
        EnrichKnownResourceProfiles(state);
        string text = (userInput ?? "").Trim();
        var plan = new ResourceDispatchPlan
        {
            OriginalQuery = text,
            MatterId = matter?.Id ?? "",
            MatterTitle = matter?.Title ?? ""
        };
        if (string.IsNullOrWhiteSpace(text)) return plan;

        // Only consider resources the user actually owns/has enabled and allows Helix to coordinate
        var eligible = state.Resources
            .Where(r => r.OwnedOrAvailable && r.ShareWithAi && !string.IsNullOrWhiteSpace(r.Path))
            .ToList();
        if (eligible.Count == 0) return plan;

        // 1. Check if user explicitly named an authorized handoff-capable tool in a collaborative intent
        //    e.g., "用 Gemini 讨论一下这个", "把这段带到 NotebookLM 整理", "问问 ChatGPT 怎么润色"
        var explicitMatches = new List<(LinkResource Res, double Score)>();
        bool hasCollabVerb = ExplicitHandoffVerbs.Any(v => text.ContainsIgnoreCase(v));
        if (hasCollabVerb)
        {
            foreach (var r in eligible.Where(x => x.SupportsContextHandoff))
            {
                bool named = text.ContainsIgnoreCase(r.Title) ||
                             r.Aliases.Any(a => a.Length >= 3 && text.ContainsIgnoreCase(a));
                if (named)
                {
                    explicitMatches.Add((r, 10.0 + Math.Min(2.0, r.UsageCount * 0.2)));
                }
            }
        }

        if (explicitMatches.Count > 0)
        {
            var top = explicitMatches.OrderByDescending(x => x.Score).Take(2).ToList();
            string stage = InferStage(text, deepSense, out string stageLabel);
            plan.ShouldSuggestHandoff = true;
            plan.AutoExecuteRecommended = false; // Confirm or 1-click so user always sees carried context cleanly
            plan.Stage = stage;
            plan.Headline = $"已为你整理好当前背景，可直接带上下文转交给 {top[0].Res.Title}";
            foreach (var (res, score) in top)
            {
                plan.Recommendations.Add(BuildRecommendation(
                    state, matter, res, text, stage, stageLabel, deepSense, pulse, excludeAmbientSense, score, explicitMention: true));
            }
            return plan;
        }

        // 2. Semantic stage detection for heavy / specialist work (never hijacks short quick questions!)
        bool isLiterature = LiteratureSearchCues.Any(c => text.ContainsIgnoreCase(c));
        bool isOrganize = OrganizeReviewCues.Any(c => text.ContainsIgnoreCase(c));
        bool isDeepDiscuss = DeepDiscussionCues.Any(c => text.ContainsIgnoreCase(c));
        bool isBuildCode = BuildCodeCues.Any(c => text.ContainsIgnoreCase(c));

        // Also treat long reflective queries (>= 38 chars) with analytical cues as deep discussion candidates
        bool isLongReflective = text.Length >= 38 &&
            (text.ContainsIgnoreCase("怎么看") || text.ContainsIgnoreCase("区别") ||
             text.ContainsIgnoreCase("机制") || text.ContainsIgnoreCase("架构") ||
             text.ContainsIgnoreCase("方案") || text.ContainsIgnoreCase("利弊") ||
             text.ContainsIgnoreCase("讨论") || text.ContainsIgnoreCase("整理"));

        if (!isLiterature && !isOrganize && !isDeepDiscuss && !isBuildCode && !isLongReflective)
        {
            // Light / quick query → let Helix answer concisely right here!
            return plan;
        }

        string detectedStage = isLiterature ? "search"
            : isOrganize ? "organize"
            : isBuildCode ? "build"
            : "understand";
        string detectedLabel = StageToLabel(detectedStage);

        var scored = new List<(LinkResource Res, double Score)>();
        foreach (var r in eligible.Where(x => x.SupportsContextHandoff))
        {
            double s = ScoreResourceForStage(r, detectedStage, text, matter);
            if (s >= 3.0)
                scored.Add((r, s));
        }

        if (scored.Count == 0) return plan;

        var picks = scored.OrderByDescending(x => x.Score).Take(2).ToList();
        plan.ShouldSuggestHandoff = true;
        plan.Stage = detectedStage;
        plan.Headline = $"这件事更适合交给你的专属工具来深度处理（Helix 已备好上下文）";
        foreach (var (res, sc) in picks)
        {
            plan.Recommendations.Add(BuildRecommendation(
                state, matter, res, text, detectedStage, detectedLabel, deepSense, pulse, excludeAmbientSense, sc, explicitMention: false));
        }
        return plan;
    }

    /// <summary>
    /// Generates a crisp, self-contained Handoff Prompt combining Matter progress, authorized Deep Sense,
    /// recent distilled takeaways, and the user's specific request — ready for Ctrl+V in Gemini / NotebookLM / etc.
    /// </summary>
    public static string BuildHandoffPrompt(
        HelixState state,
        HelixMatter? matter,
        LinkResource target,
        string userInput,
        DeepSenseSnapshot? deepSense,
        PulseSnapshot? pulse,
        bool excludeAmbientSense = false)
    {
        var sb = new StringBuilder(1024);
        sb.AppendLine($"【来自 Helix 的上下文接力 → {target.Title}】");
        sb.AppendLine();

        if (matter is not null)
        {
            sb.AppendLine($"当前事情：{matter.Title}");
            if (!string.IsNullOrWhiteSpace(matter.Goal))
                sb.AppendLine($"目标：{matter.Goal}");
            if (!string.IsNullOrWhiteSpace(matter.Summary))
                sb.AppendLine($"阶段背景：{Truncate(matter.Summary, 240)}");
            if (matter.Decisions.Count > 0)
                sb.AppendLine($"已有决定：{string.Join("；", matter.Decisions.TakeLastCompat(2))}");
        }

        // Attach the most recent distilled takeaway from an earlier external tool in the same Matter
        var lastDistilled = state.HandoffRecords
            .Where(h => h.Status == "distilled" && !string.IsNullOrWhiteSpace(h.DistilledTakeaway) &&
                        (matter is null || h.MatterId == matter.Id))
            .OrderByDescending(h => h.ReturnedAtUtc ?? h.DispatchedAtUtc)
            .FirstOrDefault();
        if (lastDistilled is not null)
        {
            sb.AppendLine($"上一环节结论（来自 {lastDistilled.ResourceTitle}）：{Truncate(lastDistilled.DistilledTakeaway, 220)}");
        }

        if (!excludeAmbientSense && state.Config.PulseEnabled && state.Config.ShareActivityWithAi)
        {
            var nowUtc = DateTimeOffset.UtcNow;
            if (deepSense is not null && deepSense.IsFresh(nowUtc))
            {
                sb.AppendLine();
                sb.AppendLine("当前正在查看的材料：");
                sb.AppendLine($"- 应用：{deepSense.AppName}{(string.IsNullOrWhiteSpace(deepSense.WindowTitle) ? "" : " · " + deepSense.WindowTitle)}");
                if (!string.IsNullOrWhiteSpace(deepSense.BrowserUrl))
                    sb.AppendLine($"- 网址：{deepSense.BrowserUrl}");
                if (!string.IsNullOrWhiteSpace(deepSense.SelectedText))
                {
                    sb.AppendLine("- 选中片段：");
                    sb.AppendLine(Truncate(deepSense.SelectedText, 600));
                }
                else if (!string.IsNullOrWhiteSpace(deepSense.FocusedExcerpt))
                {
                    sb.AppendLine("- 当前可见段落：");
                    sb.AppendLine(Truncate(deepSense.FocusedExcerpt, 500));
                }
            }
            else if (pulse is not null && pulse.IsFresh(nowUtc, 300))
            {
                sb.AppendLine();
                sb.AppendLine($"当前环境：{pulse.AppName}{(state.Config.WindowTitleEnabled && !string.IsNullOrWhiteSpace(pulse.WindowTitle) ? " · " + pulse.WindowTitle : "")}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("我现在想和你重点解决的问题：");
        sb.AppendLine(userInput.Trim());

        if (target.Strengths.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"请发挥你擅长的「{string.Join(" / ", target.Strengths.Take(2))}」能力，先给清晰框架，再结合我的材料深入展开。");
        }

        return sb.ToString().Trim();
    }

    /// <summary>
    /// Detects if there is a recent outbound HandoffRecord waiting for a gentle Return-to-Matter check-in.
    /// Never assumes or fabricates what happened inside the external tool.
    /// </summary>
    public static HandoffRecord? DetectPendingReturn(
        HelixState state,
        PulseSnapshot? currentPulse,
        DateTimeOffset nowUtc,
        int minElapsedSeconds = 10,
        int maxAgeMinutes = 90)
    {
        var candidate = state.HandoffRecords
            .Where(h => h.Status == "dispatched")
            .OrderByDescending(h => h.DispatchedAtUtc)
            .FirstOrDefault();
        if (candidate is null) return null;

        double elapsedSec = (nowUtc - candidate.DispatchedAtUtc).TotalSeconds;
        if (elapsedSec < minElapsedSeconds) return null;
        if (elapsedSec > maxAgeMinutes * 60)
        {
            candidate.Status = "dismissed";
            return null;
        }

        candidate.DurationSeconds = Math.Max(candidate.DurationSeconds, (int)elapsedSec);
        return candidate;
    }

    /// <summary>
    /// Distills the user's returned takeaway (from clipboard, UIA selection, or 1-line note) into the linked Matter,
    /// marks the HandoffRecord as distilled, and recommends the rational NEXT resource in the workflow!
    /// </summary>
    public static DistillReturnResult DistillReturnAndSuggestNext(
        HelixState state,
        HandoffRecord record,
        string takeawayText,
        DateTimeOffset nowUtc)
    {
        EnrichKnownResourceProfiles(state);
        string raw = (takeawayText ?? "").Trim();
        string digest = Helix.Core.Actions.ActionExecutor.ComputeSha256Hex(raw);
        if (record.Status != "dispatched")
            return new DistillReturnResult { SummaryLine = "这次接力已经处理过了。" };
        if (raw.ContainsIgnoreCase("来自 Helix 的上下文接力") ||
            digest.Equals(record.OutboundDigest, StringComparison.OrdinalIgnoreCase) ||
            (record.PromptSha256Prefix?.Length == 12 && digest.StartsWith(record.PromptSha256Prefix, StringComparison.OrdinalIgnoreCase)))
            return new DistillReturnResult { SummaryLine = "这是发出的接力提示词，请复制对方回复或手记一句。" };
        record.ResourceTitle = System.Text.RegularExpressions.Regex.Replace(record.ResourceTitle, @"(?i)\.exe$", "");
        string cleaned = CleanTakeaway(raw);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return new DistillReturnResult
            {
                Ok = false,
                SummaryLine = "没有检测到可归档的结论内容，请输入一句要点或先复制外部讨论结论。"
            };
        }

        record.DistilledTakeaway = cleaned;
        record.ReturnedAtUtc = nowUtc;
        record.DurationSeconds = Math.Max(record.DurationSeconds, (int)Math.Max(1, (nowUtc - record.DispatchedAtUtc).TotalSeconds));
        record.Status = "distilled";

        var matter = !string.IsNullOrWhiteSpace(record.MatterId)
            ? state.Matters.FirstOrDefault(m => m.Id == record.MatterId)
            : MatterContextAssembler.GetActiveMatter(state);
        if (matter is null)
        {
            MatterContextAssembler.EnsureDefaultMatters(state);
            matter = state.Matters.FirstOrDefault();
        }

        string topic = $"{record.MatterTitle} {record.IntentSummary}";
        bool coding = new[] { "开发", "编译", "源码", "代码", "调试", "重构", "bug", "github" }.Any(k => topic.ContainsIgnoreCase(k));
        string nextStage = coding ? "build" : ComputeNextStage(record.Stage);
        var nextRec = PickNextResourceForStage(state, matter, nextStage, record.ResourceId, cleaned);

        string nextStepText = nextRec is not null
            ? $"用 {nextRec.ResourceTitle} 进行「{nextRec.StageLabel}」（承接 {record.ResourceTitle} 结论）"
            : nextStage == "review"
                ? "在 Helix 中做 2–3 道自测巩固，确认已真正掌握"
                : "推进当前事情的下一步落地";

        if (matter is not null)
        {
            MatterContextAssembler.RecordMilestone(
                matter,
                decision: $"[{record.ResourceTitle} 讨论沉淀] {Truncate(cleaned, 120)}",
                nextStep: nextStepText);
        }

        string guidance = nextRec is not null
            ? $"已将 {record.ResourceTitle} 结论沉淀到「{matter?.Title ?? "当前事情"}」。下一步建议转交 **{nextRec.ResourceTitle}**（擅长 {string.Join(" / ", nextRec.Strengths.Take(2))}）继续「{nextRec.StageLabel}」。"
            : $"已将 {record.ResourceTitle} 结论沉淀到「{matter?.Title ?? "当前事情"}」。可以在 Helix 里直接提问自测或推进下一步。";

        return new DistillReturnResult
        {
            Ok = true,
            SummaryLine = Truncate(cleaned, 120),
            MatterTitle = matter?.Title ?? "",
            NextStepGuidance = guidance,
            NextRecommendation = nextRec
        };
    }

    public static void DismissHandoff(HelixState state, string handoffId)
    {
        var rec = state.HandoffRecords.FirstOrDefault(h => h.Id == handoffId);
        if (rec is not null && rec.Status == "dispatched")
            rec.Status = "dismissed";
    }

    private static HandoffRecommendation BuildRecommendation(
        HelixState state,
        HelixMatter? matter,
        LinkResource res,
        string userInput,
        string stage,
        string stageLabel,
        DeepSenseSnapshot? deepSense,
        PulseSnapshot? pulse,
        bool excludeAmbientSense,
        double score,
        bool explicitMention)
    {
        string strengthsStr = res.Strengths.Count > 0 ? string.Join(" · ", res.Strengths.Take(3)) : res.UsageNote;
        string reason = explicitMention
            ? $"已为你备好上下文提示词，一键复制到剪贴板并打开 {res.Title}"
            : $"{res.Title} 更擅长「{strengthsStr}」，比在小浮窗硬聊效果更好、且直接复用你已有资源";

        var ctxParts = new List<string>();
        if (matter is not null) ctxParts.Add($"事情：{matter.Title}");
        if (!excludeAmbientSense && deepSense is not null && deepSense.IsFresh(DateTimeOffset.UtcNow))
        {
            if (!string.IsNullOrWhiteSpace(deepSense.SelectedText)) ctxParts.Add($"选中文本({deepSense.SelectedText.Length}字)");
            if (!string.IsNullOrWhiteSpace(deepSense.BrowserUrl)) ctxParts.Add("当前网页");
            if (!string.IsNullOrWhiteSpace(deepSense.FocusedExcerpt) && string.IsNullOrWhiteSpace(deepSense.SelectedText))
                ctxParts.Add($"当前段落({deepSense.FocusedExcerpt.Length}字)");
        }
        ctxParts.Add("你的当前问题");

        string prompt = BuildHandoffPrompt(state, matter, res, userInput, deepSense, pulse, excludeAmbientSense);

        return new HandoffRecommendation
        {
            ResourceId = res.Id,
            ResourceTitle = res.Title,
            ResourcePath = res.Path,
            ResourceKind = res.Kind,
            Strengths = res.Strengths.ToList(),
            Stage = stage,
            StageLabel = stageLabel,
            Reason = reason,
            ContextSummary = string.Join(" + ", ctxParts),
            NextStepHint = BuildNextStepHint(stage),
            Score = score,
            ExplicitToolMention = explicitMention,
            GeneratedPrompt = prompt
        };
    }

    private static double ScoreResourceForStage(LinkResource r, string stage, string query, HelixMatter? matter)
    {
        double score = 0;
        if (r.SuitableStages.Any(s => s.Equals(stage, StringComparison.OrdinalIgnoreCase)))
            score += 4.0;

        // Primary specialty bonuses for natural routing (distinct tool strengths, no arbitrary tie!)
        if (stage == "understand")
        {
            if (r.Title.ContainsIgnoreCase("Gemini")) score += 2.1;
            else if (r.Title.ContainsIgnoreCase("Claude")) score += 1.9;
            else if (r.Title.ContainsIgnoreCase("ChatGPT")) score += 1.6;
        }
        if (stage == "explore")
        {
            if (r.Title.ContainsIgnoreCase("ChatGPT")) score += 2.1;
            else if (r.Title.ContainsIgnoreCase("Gemini")) score += 1.8;
        }
        if (stage == "organize" && r.Title.ContainsIgnoreCase("NotebookLM"))
            score += 2.2;
        if (stage == "search" && r.Title.ContainsIgnoreCase("PubMed"))
            score += 2.5;
        if (stage == "build" && (r.Title.ContainsIgnoreCase("Antigravity") || r.Title.ContainsIgnoreCase("Codex")))
            score += 2.2;

        if (matter is not null && !string.IsNullOrWhiteSpace(matter.PreferredToolHint) &&
            r.Title.ContainsIgnoreCase(matter.PreferredToolHint))
            score += 1.2;

        foreach (var tag in r.Tags)
        {
            if (!string.IsNullOrWhiteSpace(tag) && query.ContainsIgnoreCase(tag))
                score += 1.0;
        }
        foreach (var st in r.Strengths)
        {
            if (!string.IsNullOrWhiteSpace(st) && query.ContainsIgnoreCase(st))
                score += 1.5;
        }

        score += Math.Min(0.8, r.UsageCount * 0.1);
        return score;
    }

    private static HandoffRecommendation? PickNextResourceForStage(
        HelixState state,
        HelixMatter? matter,
        string nextStage,
        string excludeResourceId,
        string takeaway)
    {
        var eligible = state.Resources
            .Where(r => r.OwnedOrAvailable && r.ShareWithAi && r.SupportsContextHandoff && r.Id != excludeResourceId)
            .Where(r => nextStage != "build" || new[] { "Codex", "Antigravity", "Cursor", "VS Code", "Visual Studio" }.Any(k => r.Title.ContainsIgnoreCase(k)))
            .Select(r => (Res: r, Score: ScoreResourceForStage(r, nextStage, takeaway, matter)))
            .Where(x => x.Score >= 3.5)
            .OrderByDescending(x => x.Score)
            .FirstOrDefault();

        if (eligible.Res is null) return null;

        string stageLabel = StageToLabel(nextStage);
        string followUpQuery = nextStage switch
        {
            "organize" => $"请结合刚才的讨论结论，帮我系统梳理知识框架和复习要点：{Truncate(takeaway, 160)}",
            "build" => $"请基于刚才确定的结论开始落地实现：{Truncate(takeaway, 160)}",
            "review" => $"请基于刚才整理的内容帮我提炼高频考点或自测题：{Truncate(takeaway, 160)}",
            _ => $"请基于上一阶段的结论继续深入推进：{Truncate(takeaway, 160)}"
        };

        return BuildRecommendation(
            state, matter, eligible.Res, followUpQuery, nextStage, stageLabel,
            deepSense: null, pulse: null, excludeAmbientSense: true, eligible.Score, explicitMention: false);
    }

    private static string InferStage(string text, DeepSenseSnapshot? deepSense, out string label)
    {
        string stage = LiteratureSearchCues.Any(c => text.ContainsIgnoreCase(c)) ? "search"
            : OrganizeReviewCues.Any(c => text.ContainsIgnoreCase(c)) ? "organize"
            : BuildCodeCues.Any(c => text.ContainsIgnoreCase(c)) ? "build"
            : "understand";
        label = StageToLabel(stage);
        return stage;
    }

    private static string ComputeNextStage(string completedStage) => completedStage switch
    {
        "search" => "understand",
        "explore" => "organize",
        "understand" => "organize",
        "organize" => "build",
        "build" => "review",
        _ => "review"
    };

    private static string StageToLabel(string stage) => stage switch
    {
        "search" => "权威文献检索",
        "explore" => "方案发散探讨",
        "understand" => "深度理解讨论",
        "organize" => "资料归纳与沉淀",
        "build" => "动手落地实现",
        "review" => "复习自测巩固",
        _ => "协作推进"
    };

    private static string BuildNextStepHint(string stage) => stage switch
    {
        "search" => "查完文献后，带回核心结论沉淀进当前事情，再深入理解",
        "understand" => "讨论完顺手复制关键结论回来，Helix 会帮你存入当前事情并衔接下一步整理",
        "organize" => "整理完框架后，回到 Helix 做自测巩固或进入下一阶段执行",
        "build" => "实现完成后，回来记录阶段里程碑即可",
        _ => "完成后带回一句结论，Helix 帮你持续衔接下一步"
    };

    private static string CleanTakeaway(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        string cleaned = raw.Replace('\r', ' ').Replace('\n', ' ').Trim();
        while (cleaned.Contains("  ")) cleaned = cleaned.Replace("  ", " ");
        return cleaned.Length > 260 ? cleaned[..260] + "…" : cleaned;
    }

    private static string Truncate(string s, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        string t = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return t.Length > maxLen ? t[..maxLen] + "…" : t;
    }
}
