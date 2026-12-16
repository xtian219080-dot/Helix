using Helix.Core.Link;
using Helix.Core.Models;
using Helix.Core.Prime;

namespace Helix.Core.Blocks;

/// <summary>
/// Cognitive Hook &amp; Co-Guidance Engine (Helix v0.19).
/// Lowers 0 -> 1 activation friction by gently offering 3-second curiosity hooks, forgotten-file resurfacers,
/// or bite-sized first steps inside L3 Bubbles — and supports 1-click promotion to Gate Focus Surface plus
/// bidirectional steering (human steers AI depth/angle/role).
/// </summary>
public static class CognitiveHookEngine
{
    /// <summary>
    /// Builds a real, grounded proactive hook using the user's actual local forgotten files,
    /// active study/work context, or owned resources. Never fabricates files the user doesn't have.
    /// </summary>
    public static PrimeDecision BuildCognitiveHookDecision(
        HelixState state,
        string hookKind,
        DateTimeOffset nowUtc,
        bool isPreview = false)
    {
        return hookKind switch
        {
            "forgotten_resource_hook" => BuildForgottenResourceHook(state, nowUtc, isPreview),
            "study_plan_hook" => BuildStudyChecklistHook(state, nowUtc, isPreview),
            _ => BuildCuriosityMicroHook(state, nowUtc, isPreview)
        };
    }

    private static PrimeDecision BuildCuriosityMicroHook(HelixState state, DateTimeOffset nowUtc, bool isPreview)
    {
        var gemini = state.Resources.FirstOrDefault(r => r.OwnedOrAvailable && r.Title.ContainsIgnoreCase("Gemini"));
        var surface = new AdaptiveSurface
        {
            Title = "15 秒细胞生物学微钩子",
            Subtitle = "不想啃整章的话，先顺手猜这 1 题进入状态",
            Mode = "bubble",
            Category = "study_hook",
            Blocks =
            [
                new AdaptiveBlock
                {
                    Kind = "choice",
                    Heading = "为什么线粒体拥有自己的环状 DNA，但 99% 的线粒体蛋白仍由细胞核基因编码？",
                    Options =
                    [
                        new ChoiceBlockOption
                        {
                            Id = "a",
                            Label = "A. 演化中大量基因转移至细胞核，只保留少数极疏水的核心呼吸链亚基在本地合成",
                            Feedback = "答对了！内共生演化中基因向核转移更利于统一调控与修复；少数极度疏水亚基留在本地合成，避免了跨膜转运难题。",
                            IsCorrect = true
                        },
                        new ChoiceBlockOption
                        {
                            Id = "b",
                            Label = "B. 线粒体 DNA 无法进行转录，只能作为结构支架存在",
                            Feedback = "线粒体有自己完整的转录与核糖体翻译系统，只是基因组极简（人类 mtDNA 仅编码 13 种核心多肽）。",
                            IsCorrect = false
                        },
                        new ChoiceBlockOption
                        {
                            Id = "c",
                            Label = "C. 细胞核禁止细胞器自主合成任何蛋白质",
                            Feedback = "实际上线粒体和叶绿体都是半自主细胞器，会本地合成少量关键核心蛋白。",
                            IsCorrect = false
                        }
                    ]
                }
            ],
            SteeringChips =
            [
                new SteeringChip { Label = "挖深分子机制", Direction = "deeper", Prompt = "顺着线粒体蛋白跨膜转运（TOM/TIM 复合体）再挖深一层机制" },
                new SteeringChip { Label = "举个临床线粒体病例子", Direction = "clinical", Prompt = "结合临床线粒体脑肌病（如 MELAS）把刚才这个知识点串起来" },
                new SteeringChip { Label = "我来复述，你挑刺", Direction = "user_lead", Prompt = "我用自己的话复述一下线粒体半自主性，你帮我挑漏洞" }
            ]
        };

        var actions = new List<AdaptiveActionItem>
        {
            new() { Label = "展开聚焦继续学", Type = "promote_focus", Style = "primary" }
        };
        if (gemini is not null)
        {
            actions.Add(new AdaptiveActionItem
            {
                Label = "带去 Gemini 深聊",
                Type = "handoff_resource",
                ResourceId = gemini.Id,
                ResourcePath = gemini.Path,
                Payload = "我想顺着「线粒体半自主性与蛋白跨膜转运（TOM/TIM）」深入学习细胞生物学这一节",
                Style = "secondary"
            });
        }
        actions.Add(new AdaptiveActionItem { Label = "先算了", Type = "later", Style = "ghost" });

        return new PrimeDecision
        {
            Category = "study_hook",
            KindIndex = 1,
            Decision = "ask",
            OutputType = "adaptive_surface",
            Level = InteractionLevel.L3_ActionBubble,
            Confidence = 0.86,
            ExpectedValue = 0.82,
            InterruptionCost = 0.18,
            Message = "花 15 秒用 1 道微问题热身进入细胞生物学？",
            Detail = "点一下选项就地看解析，不想展开随时可收起",
            Reason = isPreview ? "认知钩子预览（降低 0→1 启动阻力）" : "检测到空闲停顿，轻声抛出一枚低阻力学习钩子",
            Surface = surface,
            Actions = actions,
            IsPreview = isPreview,
            CreatedAtUtc = nowUtc
        };
    }

    private static PrimeDecision BuildForgottenResourceHook(HelixState state, DateTimeOffset nowUtc, bool isPreview)
    {
        var forgotten = state.Resources
            .Where(r => r.Kind == "file" && r.LastModifiedUtc is not null && (nowUtc - r.LastModifiedUtc.Value).TotalDays >= 7)
            .OrderByDescending(r => r.LastModifiedUtc)
            .Take(3)
            .ToList();

        var blockItems = forgotten.Select(f =>
        {
            int days = Math.Max(7, (int)(nowUtc - f.LastModifiedUtc!.Value).TotalDays);
            return new ResourceBlockItem
            {
                Id = f.Id,
                Title = f.Title,
                PathOrUrl = f.Path,
                Kind = "file",
                Badge = $"已沉淀 {days} 天",
                Reason = f.UsageNote,
                IsForgotten = true,
                PrimaryAction = new BlockAction { Label = "打开", Type = "open_resource", Target = f.Path, Style = "primary" }
            };
        }).ToList();

        if (blockItems.Count == 0)
        {
            // Honest fallback when no local forgotten files scanned yet: suggest real public study resources
            blockItems.Add(new ResourceBlockItem
            {
                Title = "NCBI Bookshelf · Molecular Biology of the Cell",
                PathOrUrl = "https://www.ncbi.nlm.nih.gov/books/NBK21054/",
                Kind = "new_discovery",
                Badge = "为你定制新资源",
                Reason = "全球公认细胞生物学经典教材（Alberts）免费权威在线检索版",
                IsNewDiscovery = true,
                PrimaryAction = new BlockAction { Label = "打开查阅", Type = "open_url", Target = "https://www.ncbi.nlm.nih.gov/books/NBK21054/", Style = "primary" }
            });
            blockItems.Add(new ResourceBlockItem
            {
                Title = "PubMed",
                PathOrUrl = "https://pubmed.ncbi.nlm.nih.gov/",
                Kind = "web",
                Badge = "权威循证",
                Reason = "查证最新细胞与临床医学研究文献",
                PrimaryAction = new BlockAction { Label = "打开", Type = "open_url", Target = "https://pubmed.ncbi.nlm.nih.gov/", Style = "secondary" }
            });
        }

        var surface = new AdaptiveSurface
        {
            Title = forgotten.Count > 0 ? "翻出你电脑里可能遗忘的资料" : "为你量身定制的医学延伸资源",
            Subtitle = forgotten.Count > 0 ? "无需手动整理，Helix 帮你从本地目录顺手捞出" : "本地未扫描到旧文档，为你补充免费权威参考",
            Mode = "bubble",
            Category = "resources",
            Blocks =
            [
                new AdaptiveBlock
                {
                    Kind = "resources",
                    Heading = forgotten.Count > 0 ? "本地沉睡资料" : "推荐延伸资源",
                    Resources = blockItems
                }
            ],
            SteeringChips =
            [
                new SteeringChip { Label = "再帮我找找电脑里的 PDF", Direction = "deeper", Prompt = "帮我搜一下我电脑里有哪些医学或学习相关的 PDF、PPT 和笔记" },
                new SteeringChip { Label = "换一批新资源推荐", Direction = "clinical", Prompt = "结合我大一临床医学生的身份，为我量身推荐 3 个免费好用的学习或图谱资源" }
            ]
        };

        return new PrimeDecision
        {
            Category = "resource_prep",
            KindIndex = 1,
            Decision = "suggest",
            OutputType = "adaptive_surface",
            Level = InteractionLevel.L3_ActionBubble,
            Confidence = 0.84,
            ExpectedValue = 0.80,
            InterruptionCost = 0.20,
            Message = surface.Title,
            Detail = surface.Subtitle,
            Reason = isPreview ? "遗忘资料唤醒与新资源发现预览" : "本地发现与当前阶段相关的沉睡文档",
            Surface = surface,
            Actions =
            [
                new AdaptiveActionItem { Label = "固定为聚焦卡片", Type = "promote_focus", Style = "primary" },
                new AdaptiveActionItem { Label = "稍后", Type = "later", Style = "ghost" }
            ],
            IsPreview = isPreview,
            CreatedAtUtc = nowUtc
        };
    }

    private static PrimeDecision BuildStudyChecklistHook(HelixState state, DateTimeOffset nowUtc, bool isPreview)
    {
        var gemini = state.Resources.FirstOrDefault(r => r.OwnedOrAvailable && r.Title.ContainsIgnoreCase("Gemini"));
        var nlm = state.Resources.FirstOrDefault(r => r.OwnedOrAvailable && r.Title.ContainsIgnoreCase("NotebookLM"));

        var surface = new AdaptiveSurface
        {
            Title = "今晚 25 分钟细胞生物学轻启动方案",
            Subtitle = "不挂长聊天，按步打勾推进就行",
            Mode = "focus",
            Category = "plan",
            Blocks =
            [
                new AdaptiveBlock
                {
                    Kind = "checklist",
                    Heading = "最小阻力推进清单",
                    Items =
                    [
                        new ChecklistBlockItem
                        {
                            Id = "c1",
                            Text = "先花 5 分钟扫一遍本节核心概念框架（跳过细枝末节）",
                            Note = "降低启动压力，只抓大结构",
                            Action = nlm is not null
                                ? new BlockAction { Label = "打开 NotebookLM", Type = "handoff_resource", Target = nlm.Id, Payload = "帮我把细胞生物学这一节提炼成 5 分钟能看完的核心框架", Style = "secondary" }
                                : null
                        },
                        new ChecklistBlockItem
                        {
                            Id = "c2",
                            Text = "挑 1 个最卡壳的分子机制，去 Gemini 深聊 10 分钟彻底搞懂",
                            Note = "把难题外派给最擅长的强工具",
                            Action = gemini is not null
                                ? new BlockAction { Label = "带背景去 Gemini", Type = "handoff_resource", Target = gemini.Id, Payload = "我想深入搞懂细胞生物学这一节最容易混淆的核心机制，请用机制+临床类比带我拆透", Style = "primary" }
                                : null
                        },
                        new ChecklistBlockItem
                        {
                            Id = "c3",
                            Text = "最后花 3 分钟回到 Helix 做 2 道快测或用自己的话复述一遍",
                            Note = "确认真内化，不假装学会",
                            Action = new BlockAction { Label = "开始 2 题快测", Type = "send_prompt", Payload = "给我出 2 道细胞生物学关键机制自测题，我答完你点评", Style = "secondary" }
                        }
                    ]
                }
            ],
            SteeringChips =
            [
                new SteeringChip { Label = "太重了 · 压缩成 10 分钟版", Direction = "simpler", Prompt = "我现在精力有限，把这个学习清单压缩成 10 分钟极简版 TodoList 卡片" },
                new SteeringChip { Label = "加上 PubMed 查证一步", Direction = "deeper", Prompt = "在这个方案里增加一步结合 PubMed 临床文献查证的环节并更新 TodoList 卡片" },
                new SteeringChip { Label = "换成我指定的章节", Direction = "user_lead", Prompt = "我想换一个具体章节来做方案，先问我今天要学哪一节" }
            ]
        };

        return new PrimeDecision
        {
            Category = "study_hook",
            KindIndex = 1,
            Decision = "prepare",
            OutputType = "adaptive_surface",
            Level = InteractionLevel.L3_ActionBubble,
            Confidence = 0.88,
            ExpectedValue = 0.85,
            InterruptionCost = 0.22,
            Message = "不想一口气啃整章？给你准备了一张 3 步轻启动清单",
            Detail = "展开后直接变成专属可勾选 TodoList 卡片，不用挂着长对话",
            Reason = isPreview ? "TodoList 聚焦卡片与主动钩子联动预览" : "降低任务启动阻力",
            Surface = surface,
            Actions =
            [
                new AdaptiveActionItem { Label = "展开为 TodoList 卡片", Type = "promote_focus", Style = "primary" },
                new AdaptiveActionItem { Label = "稍后再说", Type = "later", Style = "ghost" }
            ],
            IsPreview = isPreview,
            CreatedAtUtc = nowUtc
        };
    }

    public static void RecordSteeringFeedback(UserAdaptationProfile adaptation, string direction)
    {
        if (string.IsNullOrWhiteSpace(direction)) return;
        string key = direction.Trim().ToLowerInvariant();
        if (adaptation.SteeringCounts.TryGetValue(key, out int cur))
            adaptation.SteeringCounts[key] = cur + 1;
        else
            adaptation.SteeringCounts[key] = 1;

        if (key == "simpler") adaptation.PreferredOutputStyle = "concise";
        else if (key == "deeper") adaptation.PreferredOutputStyle = "balanced";
    }
}
