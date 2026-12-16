using Helix.Core.Context;
using Helix.Core.Models;

namespace Helix.Core.Sense;

/// <summary>
/// Unified Sense input capability registry.
/// Allows Prime to know what input channels exist, which ones are currently authorized,
/// their cost/privacy profile, and their freshness window — preferring low-cost local signals first.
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
                Name = "前台应用感知",
                InformationProvided = "当前与唤醒前前台应用名称、连续停留时长、应用切换轨迹",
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
                Name = "授权窗口标题",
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
                Id = "link_resources",
                Name = "已授权资源目录",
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
                Name = "事情摘要与结构化记忆",
                InformationProvided = "当前 Matter 摘要、目标、约束与按需检索到的偏好记忆",
                PermissionKey = "KeepMemory",
                Available = config.KeepMemory,
                Accuracy = "high",
                Cost = "low",
                PrivacySensitivity = "medium",
                TtlSeconds = 86400
            },
            new SenseCapability
            {
                Id = "explicit_selection",
                Name = "主动选文与拖入材料",
                InformationProvided = "用户通过快捷键/拖放/＋显式提供的文本、文件与截图",
                PermissionKey = "ExplicitUserTrigger",
                Available = true,
                Accuracy = "high",
                Cost = "low",
                PrivacySensitivity = "medium",
                TtlSeconds = 600
            }
        ];
    }
}
