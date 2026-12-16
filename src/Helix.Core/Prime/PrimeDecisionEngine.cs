using System.Text.Json;
using Helix.Core.Link;
using Helix.Core.Models;
using Helix.Core.Sense;

namespace Helix.Core.Prime;

/// <summary>
/// Helix Prime Adaptive Decision Engine (L0–L5).
/// Combines deterministic local filtering, focus-cost gating, permission validation,
/// structured JSON parsing (with safe degradation), and gentle long-term feedback learning.
/// </summary>
public static class PrimeDecisionEngine
{
    private static readonly HashSet<string> ValidDecisions = new(StringComparer.OrdinalIgnoreCase)
    {
        "silent", "request_input", "prepare", "hint", "suggest", "ask", "explain", "execute_authorized"
    };

    private static readonly HashSet<string> ValidCardTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "none", "resource_bundle", "quick_choice", "comparison", "repetition_offer"
    };

    private static readonly HashSet<string> ValidActionTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "open_resource", "open_bundle", "auto_pair_always", "auto_pair_once",
        "expand_chat", "later", "decline", "never", "dismiss"
    };

    /// <summary>
    /// Applies local safety, permission, focus-cost, cooldown, and adaptation gates to any candidate decision.
    /// Guarantees:
    /// - Focused users (high interruption cost) are never interrupted by L3/L4 popups (downgraded to L1 hint or L0 silent).
    /// - Only registered &amp; authorized resources and Sense capabilities survive validation.
    /// - L5 silent execution only runs when explicitly backed by an active authorized rule.
    /// </summary>
    public static PrimeDecision EvaluateAndGate(
        HelixState state,
        PrimeDecision candidate,
        string focusState,
        double currentInterruptionCost,
        DateTimeOffset nowUtc,
        bool hasExplicitAutomationAuthorization = false)
    {
        var profile = state.Adaptation ??= new UserAdaptationProfile();

        // Preview bypasses cooldown/focus suppression while still validating card/action safety
        if (!candidate.IsPreview)
        {
            candidate.InterruptionCost = Math.Max(candidate.InterruptionCost, currentInterruptionCost);

            // 1. Check category mute / cooldown
            if (profile.Categories.TryGetValue(candidate.Category, out var stats))
            {
                if (stats.PermanentlyMuted)
                    return MakeSilent(candidate, "该类建议已被用户设为不再询问");

                if (stats.CooldownUntilUtc.HasValue && nowUtc < stats.CooldownUntilUtc.Value)
                    return MakeSilent(candidate, "处于自适应冷却窗口内");
            }

            // 2. Validate L5 silent execution authorization strictly
            if (candidate.Level == InteractionLevel.L5_SilentExecute && !hasExplicitAutomationAuthorization)
            {
                candidate.Level = InteractionLevel.L3_ActionBubble;
                candidate.Decision = "suggest";
                candidate.OutputType = "action_bubble";
            }

            // 3. Focus protection & Interruption Cost vs Expected Value gating
            bool userFocused = string.Equals(focusState, "focused", StringComparison.OrdinalIgnoreCase);
            double effectiveThreshold = 1.0 - Compat.Clamp(profile.InterruptionTolerance, 0.15, 0.85);
            // effectiveThreshold is ~0.45 by default, higher (stricter) when user declines often

            if (candidate.Level is InteractionLevel.L3_ActionBubble or InteractionLevel.L4_DeepCollab)
            {
                if (userFocused && candidate.InterruptionCost >= 0.72)
                {
                    profile.SuggestionsSilencedByFocusCount++;
                    if (candidate.ExpectedValue >= 0.80)
                    {
                        // Downgrade intrusive bubble to non-intrusive L1 DNA visual hint!
                        candidate.Level = InteractionLevel.L1_VisualHint;
                        candidate.Decision = "hint";
                        candidate.OutputType = "dna_hint";
                        candidate.Reason = string.IsNullOrWhiteSpace(candidate.Reason)
                            ? "检测到你正处于专注状态，已自动降级为 L1 双螺旋微提示"
                            : candidate.Reason + "（专注保护已降级为 L1 微提示）";
                    }
                    else
                    {
                        return MakeSilent(candidate, "专注保护：当前打扰成本过高，保持安静（L0）");
                    }
                }
                else if (candidate.ExpectedValue - candidate.InterruptionCost < (effectiveThreshold - 0.35))
                {
                    profile.SuggestionsSilencedByFocusCount++;
                    return MakeSilent(candidate, "预期价值低于当前打扰成本阈值，保持安静（L0）");
                }
            }
        }

        // 4. Filter RequestedInputs strictly against available SenseCapabilityRegistry
        if (candidate.RequestedInputs.Count > 0)
        {
            var availIds = SenseCapabilityRegistry.EvaluateCapabilities(state.Config, true)
                .Where(c => c.Available)
                .Select(c => c.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            candidate.RequestedInputs = candidate.RequestedInputs.Where(id => availIds.Contains(id)).ToList();
        }

        // 5. Validate Actions strictly against whitelist + authorized LinkResource catalog
        var safeActions = new List<AdaptiveActionItem>();
        foreach (var act in candidate.Actions)
        {
            if (!ValidActionTypes.Contains(act.Type)) continue;
            if (act.Type == "open_resource")
            {
                var authorized = ResolveAuthorizedResource(state, act.ResourceId, act.ResourcePath);
                if (authorized is null) continue;
                act.ResourceId = authorized.Id;
                act.ResourcePath = authorized.Path;
            }
            safeActions.Add(act);
        }
        candidate.Actions = safeActions;

        // 6. Validate DynamicCardSpec strictly
        if (candidate.Card is not null)
        {
            if (!ValidCardTypes.Contains(candidate.Card.CardType))
            {
                candidate.Card = null;
            }
            else if (candidate.Card.CardType == "resource_bundle")
            {
                candidate.Card.Resources = candidate.Card.Resources
                    .Where(item => ResolveAuthorizedResource(state, item.Id, item.Path) is not null)
                    .ToList();
            }
        }

        return candidate;
    }

    /// <summary>
    /// Converts a legacy ProactiveOffer from PulseEngine into a structured L0–L5 PrimeDecision.
    /// </summary>
    public static PrimeDecision FromProactiveOffer(ProactiveOffer offer, HelixState state)
    {
        var decision = new PrimeDecision
        {
            Id = offer.Id,
            Category = offer.Kind,
            KindIndex = offer.KindIndex,
            Observations = [offer.Reason],
            InferredIntent = offer.Kind switch
            {
                "app_pair" => "频繁在两个工具间协同工作",
                "reading_note" => "深度阅读学习资料",
                "rest_nudge" => "长时间连续工作",
                _ => "当前情境可能需要轻量协助"
            },
            Confidence = 0.78,
            Decision = "suggest",
            OutputType = "action_bubble",
            Level = InteractionLevel.L3_ActionBubble,
            InterruptionCost = 0.28,
            ExpectedValue = offer.Kind == "app_pair" ? 0.84 : 0.72,
            Message = offer.Title,
            Detail = offer.Detail,
            Reason = offer.Reason,
            MatterId = state.ActiveMatterId,
            TriggerAppPath = offer.TriggerAppPath,
            TargetAppPath = offer.TargetAppPath,
            IsPreview = offer.IsPreview,
            CreatedAtUtc = offer.CreatedAtUtc
        };

        if (offer.Kind == "app_pair" && !string.IsNullOrWhiteSpace(offer.TriggerAppPath) && !string.IsNullOrWhiteSpace(offer.TargetAppPath))
        {
            decision.OutputType = "dynamic_card";
            decision.Card = new DynamicCardSpec
            {
                CardType = "repetition_offer",
                Prompt = offer.Detail
            };
            decision.Actions =
            [
                new AdaptiveActionItem { Label = "以后自动", Type = "auto_pair_always", TriggerPath = offer.TriggerAppPath, TargetPath = offer.TargetAppPath, Style = "primary" },
                new AdaptiveActionItem { Label = "仅这一次", Type = "auto_pair_once", TriggerPath = offer.TriggerAppPath, TargetPath = offer.TargetAppPath, Style = "secondary" },
                new AdaptiveActionItem { Label = "不用", Type = "decline", Style = "ghost" }
            ];
        }
        else
        {
            decision.Actions =
            [
                new AdaptiveActionItem { Label = offer.PrimaryAction, Type = "expand_chat", Payload = offer.Title, Style = "primary" },
                new AdaptiveActionItem { Label = offer.SecondaryAction, Type = "later", Style = "secondary" },
                new AdaptiveActionItem { Label = "不用了", Type = "decline", Style = "ghost" }
            ];
        }

        return decision;
    }

    /// <summary>
    /// Parses a structured JSON decision from AI output and safely degrades to L0 silent on invalid JSON.
    /// </summary>
    public static PrimeDecision ParseAndValidateDecisionJson(string rawJson, HelixState state, DateTimeOffset nowUtc)
    {
        try
        {
            int start = rawJson.IndexOf('{');
            int end = rawJson.LastIndexOf('}');
            if (start < 0 || end <= start)
                return MakeSilent(new PrimeDecision { Category = "ai_custom" }, "模型未返回有效 JSON，安全降级为 L0");

            using var doc = JsonDocument.Parse(rawJson[start..(end + 1)]);
            var root = doc.RootElement;

            string decName = root.TryGetProperty("decision", out var dEl) ? dEl.GetString() ?? "silent" : "silent";
            if (!ValidDecisions.Contains(decName)) decName = "silent";

            int lvlNum = root.TryGetProperty("interaction_level", out var lEl) && lEl.ValueKind == JsonValueKind.Number
                ? (int)Compat.Clamp(lEl.GetInt32(), 0, 5)
                : (decName == "silent" ? 0 : 3);

            var dec = new PrimeDecision
            {
                Category = "ai_custom",
                KindIndex = 3,
                Decision = decName.ToLowerInvariant(),
                Level = (InteractionLevel)lvlNum,
                OutputType = root.TryGetProperty("output_type", out var oEl) ? oEl.GetString() ?? "action_bubble" : "action_bubble",
                InferredIntent = root.TryGetProperty("inferred_intent", out var iEl) ? iEl.GetString() ?? "" : "",
                Confidence = root.TryGetProperty("confidence", out var cEl) && cEl.ValueKind == JsonValueKind.Number ? Compat.Clamp(cEl.GetDouble(), 0, 1) : 0.5,
                AdditionalInputNeeded = root.TryGetProperty("additional_input_needed", out var aEl) && aEl.ValueKind == JsonValueKind.True,
                InterruptionCost = root.TryGetProperty("interruption_cost", out var icEl) && icEl.ValueKind == JsonValueKind.Number ? Compat.Clamp(icEl.GetDouble(), 0, 1) : 0.4,
                ExpectedValue = root.TryGetProperty("expected_value", out var evEl) && evEl.ValueKind == JsonValueKind.Number ? Compat.Clamp(evEl.GetDouble(), 0, 1) : 0.5,
                Message = root.TryGetProperty("message", out var mEl) ? mEl.GetString() ?? "" : "",
                Detail = root.TryGetProperty("detail", out var dtEl) ? dtEl.GetString() ?? "" : "",
                ExpiresInSeconds = root.TryGetProperty("expires_in", out var exEl) && exEl.ValueKind == JsonValueKind.Number ? (int)Compat.Clamp(exEl.GetInt32(), 10, 120) : 45,
                MatterId = state.ActiveMatterId,
                CreatedAtUtc = nowUtc
            };

            if (root.TryGetProperty("observations", out var obsEl) && obsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in obsEl.EnumerateArray())
                {
                    string s = item.GetString() ?? "";
                    if (!string.IsNullOrWhiteSpace(s)) dec.Observations.Add(s);
                }
            }

            if (root.TryGetProperty("requested_inputs", out var reqEl) && reqEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in reqEl.EnumerateArray())
                {
                    string s = item.GetString() ?? "";
                    if (!string.IsNullOrWhiteSpace(s)) dec.RequestedInputs.Add(s);
                }
            }

            if (root.TryGetProperty("actions", out var actEl) && actEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in actEl.EnumerateArray())
                {
                    string label = item.TryGetProperty("label", out var lb) ? lb.GetString() ?? "" : "";
                    string type = item.TryGetProperty("type", out var tp) ? tp.GetString() ?? "" : "";
                    string resId = item.TryGetProperty("resource_id", out var rid) ? rid.GetString() ?? "" : "";
                    if (!string.IsNullOrWhiteSpace(label) && ValidActionTypes.Contains(type))
                    {
                        dec.Actions.Add(new AdaptiveActionItem
                        {
                            Label = label,
                            Type = type,
                            ResourceId = resId,
                            Style = dec.Actions.Count == 0 ? "primary" : "secondary"
                        });
                    }
                }
            }

            if (dec.Decision == "silent" || dec.Level == InteractionLevel.L0_Silent)
                return MakeSilent(dec, "Prime 决定此刻保持安静");

            return EvaluateAndGate(state, dec, "idle", dec.InterruptionCost, nowUtc);
        }
        catch
        {
            return MakeSilent(new PrimeDecision { Category = "ai_custom" }, "JSON 解析异常，安全降级为 L0");
        }
    }

    /// <summary>
    /// Updates UserAdaptationProfile gently from real user feedback.
    /// Single decline raises cooldown &amp; slightly lowers tolerance (never permanent mute!).
    /// Never increases nagging frequency to chase acceptance rate!
    /// </summary>
    public static void ApplyFeedback(
        UserAdaptationProfile profile,
        string category,
        string choice,
        DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(category)) category = "general";
        if (!profile.Categories.TryGetValue(category, out var stats))
        {
            stats = new CategoryFeedbackStats();
            profile.Categories[category] = stats;
        }

        stats.LastFeedbackUtc = nowUtc;
        profile.UpdatedAtUtc = nowUtc;

        switch (choice)
        {
            case "accept":
            case "reply":
                stats.Accepted++;
                profile.ManualStepsSavedCount++;
                profile.InterruptionTolerance = Compat.Clamp(profile.InterruptionTolerance + 0.02, 0.15, 0.85);
                stats.CooldownUntilUtc = nowUtc.AddMinutes(15);
                break;

            case "auto_always":
                stats.AutoAuthorized++;
                stats.Accepted++;
                profile.ActionsAutomatedCount++;
                profile.ManualStepsSavedCount += 2;
                profile.InterruptionTolerance = Compat.Clamp(profile.InterruptionTolerance + 0.03, 0.15, 0.85);
                stats.CooldownUntilUtc = nowUtc.AddMinutes(30);
                break;

            case "once":
                stats.OnceOnly++;
                profile.ManualStepsSavedCount++;
                // Single accept does NOT create permanent automation!
                stats.CooldownUntilUtc = nowUtc.AddMinutes(25);
                break;

            case "later":
                stats.Later++;
                stats.CooldownUntilUtc = nowUtc.AddMinutes(12);
                break;

            case "decline":
                stats.Declined++;
                // Never treat a single decline as permanent rejection; cool down & become slightly quieter!
                profile.InterruptionTolerance = Compat.Clamp(profile.InterruptionTolerance - 0.04, 0.15, 0.85);
                stats.CooldownUntilUtc = nowUtc.AddMinutes(Math.Min(180, 30 * Math.Max(1, stats.Declined)));
                break;

            case "ignore":
                stats.Ignored++;
                profile.InterruptionTolerance = Compat.Clamp(profile.InterruptionTolerance - 0.02, 0.15, 0.85);
                stats.CooldownUntilUtc = nowUtc.AddMinutes(20);
                break;

            case "never":
                stats.PermanentlyMuted = true;
                stats.CooldownUntilUtc = nowUtc.AddDays(365);
                break;
        }
    }

    public static PrimeDecision CreateDynamicCardPreview(string previewKind, HelixState state)
    {
        if (previewKind == "resource_bundle")
        {
            var topRes = state.Resources.Where(r => r.ShareWithAi).Take(3).Select(r => new CardResourceItem
            {
                Id = r.Id,
                Title = r.Title,
                Path = r.Path,
                Kind = r.Kind,
                Selected = true
            }).ToList();

            if (topRes.Count == 0)
            {
                topRes.Add(new CardResourceItem { Id = "demo-1", Title = "NotebookLM", Path = "https://notebooklm.google.com/", Kind = "web", Selected = true });
                topRes.Add(new CardResourceItem { Id = "demo-2", Title = "PubMed", Path = "https://pubmed.ncbi.nlm.nih.gov/", Kind = "web", Selected = true });
            }

            return new PrimeDecision
            {
                Category = "resource_prep",
                Decision = "prepare",
                OutputType = "dynamic_card",
                Level = InteractionLevel.L3_ActionBubble,
                Message = "要把这次学习常用的资料一起打开吗？",
                Detail = "勾选后直接在气泡中一键启动，无需切进聊天框",
                Reason = "动态资源准备卡片预览（受约束组件协议）",
                IsPreview = true,
                Card = new DynamicCardSpec
                {
                    CardType = "resource_bundle",
                    Prompt = "已匹配当前事情常用资源：",
                    Resources = topRes
                },
                Actions =
                [
                    new AdaptiveActionItem { Label = "一键打开所选", Type = "open_bundle", Style = "primary" },
                    new AdaptiveActionItem { Label = "稍后", Type = "later", Style = "secondary" }
                ]
            };
        }

        if (previewKind == "quick_choice")
        {
            return new PrimeDecision
            {
                Category = "study_check",
                Decision = "ask",
                OutputType = "dynamic_card",
                Level = InteractionLevel.L3_ActionBubble,
                Message = "顺手检验一下刚才看到的神经解剖重点？",
                Detail = "直接点选答案，答完自动收起，不打断阅读",
                Reason = "动态认知辅助选择题预览（受约束组件协议）",
                IsPreview = true,
                Card = new DynamicCardSpec
                {
                    CardType = "quick_choice",
                    Prompt = "皮质脊髓侧束主要在哪个平面发生交叉？",
                    Choices =
                    [
                        new CardChoiceOption { Id = "a", Label = "A. 延髓锥体交叉", Explanation = "正确！约 75%–90% 的皮质脊髓纤维在延髓下段锥体交叉至对侧形成皮质脊髓侧束。", IsCorrect = true },
                        new CardChoiceOption { Id = "b", Label = "B. 中脑大脑脚", Explanation = "纤维在此处尚未交叉，而是经大脑脚底下行。", IsCorrect = false },
                        new CardChoiceOption { Id = "c", Label = "C. 脊髓白质前连合", Explanation = "那是皮质脊髓前束和脊髓丘脑束的交叉部位，不是侧束。", IsCorrect = false }
                    ]
                },
                Actions =
                [
                    new AdaptiveActionItem { Label = "展开细讲", Type = "expand_chat", Payload = "请帮我对比皮质脊髓侧束和前束的走行与交叉位置", Style = "secondary" },
                    new AdaptiveActionItem { Label = "不用了", Type = "dismiss", Style = "ghost" }
                ]
            };
        }

        // Default: repetition_offer preview
        return new PrimeDecision
        {
            Category = "app_pair",
            KindIndex = 0,
            Decision = "suggest",
            OutputType = "dynamic_card",
            Level = InteractionLevel.L3_ActionBubble,
            Message = "以后打开系统解剖学教材时，要顺便打开 NotebookLM 吗？",
            Detail = "连续观察到 3 次相同准备顺序 · 仅获明确授权才建立自动规则",
            Reason = "重复动作识别预览：一次“仅这一次”绝不会被升级为永久自动执行。",
            IsPreview = true,
            Card = new DynamicCardSpec
            {
                CardType = "repetition_offer",
                Prompt = "触发规律：阅读教材 → 45 秒内打开 NotebookLM（3/3 次）"
            },
            Actions =
            [
                new AdaptiveActionItem { Label = "以后自动", Type = "auto_pair_always", Style = "primary" },
                new AdaptiveActionItem { Label = "仅这一次", Type = "auto_pair_once", Style = "secondary" },
                new AdaptiveActionItem { Label = "不用", Type = "decline", Style = "ghost" }
            ]
        };
    }

    private static LinkResource? ResolveAuthorizedResource(HelixState state, string? id, string? path)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            var byId = state.Resources.FirstOrDefault(r => r.Id == id);
            if (byId is not null) return byId;
        }
        if (!string.IsNullOrWhiteSpace(path))
        {
            var byPath = state.Resources.FirstOrDefault(r => r.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
            if (byPath is not null) return byPath;
        }
        return null;
    }

    private static PrimeDecision MakeSilent(PrimeDecision orig, string reason)
    {
        orig.Decision = "silent";
        orig.OutputType = "none";
        orig.Level = InteractionLevel.L0_Silent;
        orig.Reason = reason;
        return orig;
    }
}
