using Helix.Core.Context;
using Helix.Core.Models;

namespace Helix.Core.Sense;

/// <summary>
/// Unified Sense input capability registry.
/// Describes every input tier (Tier 0 Pulse metadata -> Tier 1 Windows UIA structured read -> Tier 2 on-demand single-frame vision),
/// their required permissions, live availability, cost, privacy sensitivity, and TTL.
/// </summary>
public static class SenseCapabilityRegistry
{
    public static List<SenseCapability> EvaluateCapabilities(HelixConfig config, bool hasRecentSnapshot)
    {
        return
        [
            new SenseCapability
            {
                Id = "foreground_app",
                Name = "Tier 0 · 前台应用与工作轨迹",
                InformationProvided = "唤醒前前台应用、连续停留时长、专注度与应用切换轨迹",
                PermissionKey = "PulseEnabled + ShareActivityWithAi",
                Available = config.PulseEnabled && config.ShareActivityWithAi,
                Accuracy = "high",
                Cost = "zero",
                PrivacySensitivity = "low",
                TtlSeconds = 300
            },
            new SenseCapability
            {
                Id = "window_title",
                Name = "Tier 0 · 授权窗口标题",
                InformationProvided = "当前正在查看的文档/网页/工程标题（仅元数据，不含正文）",
                PermissionKey = "PulseEnabled + WindowTitleEnabled + ShareActivityWithAi",
                Available = config.PulseEnabled && config.WindowTitleEnabled && config.ShareActivityWithAi && hasRecentSnapshot,
                Accuracy = "high",
                Cost = "zero",
                PrivacySensitivity = "medium",
                TtlSeconds = 300
            },
            new SenseCapability
            {
                Id = "uia_structured_read",
                Name = "Tier 1 · UI Automation 深度文本与网址感知",
                InformationProvided = "唤醒瞬间按需读取浏览器真实 URL、无剪贴板污染的选中文本与焦点文档可见段落（自动屏蔽密码框）",
                PermissionKey = "PulseEnabled + DeepSenseUiaEnabled + ShareActivityWithAi",
                Available = config.PulseEnabled && config.DeepSenseUiaEnabled && config.ShareActivityWithAi,
                Accuracy = "high",
                Cost = "low",
                PrivacySensitivity = "medium",
                TtlSeconds = 180
            },
            new SenseCapability
            {
                Id = "on_demand_window_vision",
                Name = "Tier 2 · 按需单帧窗口视觉理解",
                InformationProvided = "绝不后台连续截屏；仅在提问指代画面或手动附带时抓拍单帧唤醒前外部窗口",
                PermissionKey = "PulseEnabled + DeepSenseVisionEnabled + ShareActivityWithAi",
                Available = config.PulseEnabled && config.DeepSenseVisionEnabled && config.ShareActivityWithAi,
                Accuracy = "high",
                Cost = "medium",
                PrivacySensitivity = "high",
                TtlSeconds = 120
            },
            new SenseCapability
            {
                Id = "link_resources",
                Name = "Link 已授权资源目录",
                InformationProvided = "已登记应用、网页、文件目录与用途标签",
                PermissionKey = "AutoContextEnabled + ShareResourcesWithAi",
                Available = config.AutoContextEnabled && config.ShareResourcesWithAi,
                Accuracy = "high",
                Cost = "zero",
                PrivacySensitivity = "low",
                TtlSeconds = 3600
            },
            new SenseCapability
            {
                Id = "strand_memory",
                Name = "事情摘要与按需检索记忆",
                InformationProvided = "当前 Matter 摘要、目标、约束与按需检索到的偏好记忆",
                PermissionKey = "KeepMemory",
                Available = config.KeepMemory,
                Accuracy = "high",
                Cost = "low",
                PrivacySensitivity = "medium",
                TtlSeconds = 86400
            }
        ];
    }
}
