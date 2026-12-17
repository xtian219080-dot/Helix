using System.Text.Json.Serialization;
using Helix.Core.Actions;
using Helix.Core.Blocks;
using Helix.Core.Context;
using Helix.Core.Dispatch;
using Helix.Core.Prime;

namespace Helix.Core.Models;

public sealed class HelixState
{
    public string SenseDay {get;set;} = "";
    public int SenseCalls {get;set;}
    public List<AgentChoice> SavedAgents {get;set;}=new();
    public string AgentExe {get;set;}="";
    public string AgentHash {get;set;}="";
    public string AgentMode {get;set;}="";
    public string BrowserExe {get;set;}="";
    public List<string> Policies {get;set;}=new(){"均衡"};
    public List<SynapseTask> SynapseTasks {get;set;} = new();
    public List<AdaptiveSurface> FinishedLists {get;set;} = new();
    public List<string> PulseHistory { get; set; } = new();
    public string Version { get; set; } = "0.19.0";
    public HelixConfig Config { get; set; } = new();
    public List<LinkResource> Resources { get; set; } = new();
    public List<StrandSession> Sessions { get; set; } = new();
    public string? ActiveSessionId { get; set; }
    public List<StrandMessage> Messages { get; set; } = new();
    public List<StrandMemoryNote> MemoryNotes { get; set; } = new();
    public List<AppPairRule> PairRules { get; set; } = new();
    public List<ScenePrepRule> SceneRules { get; set; } = new();
    public List<HelixMatter> Matters { get; set; } = new();
    public string? ActiveMatterId { get; set; }
    public AdaptiveSurface? ActiveFocusSurface { get; set; }
    public List<ContextSnapshot> RecentContextSnapshots { get; set; } = new();
    public List<ActionRun> RecentActionRuns { get; set; } = new();
    public List<HandoffRecord> HandoffRecords { get; set; } = new();
    public UserAdaptationProfile Adaptation { get; set; } = new();
    public List<AutomationExecutionLog> AutomationLogs { get; set; } = new();
    public MigrationSummary? Migration { get; set; }
}

public sealed class HelixConfig
{
    // 常规 General
    public bool AutoStart { get; set; } = false;
    public string WakeHotkey { get; set; } = "Alt+Shift+H";
    public string SelectionHotkey { get; set; } = "Alt+Shift+S";
    public string QuickMaterialHotkey { get; set; } = "Alt+Shift+Q";
    public bool FullscreenHide { get; set; } = true;
    public bool ClickOutsideCollapse { get; set; } = true;

    // 外观 Appearance
    public string GlassPreset { get; set; } = "soft"; // soft | light | solid
    public int TintPreset { get; set; } = 0; // 0..3
    public int HelixSize { get; set; } = 1; // 0..2
    public int HelixSpeed { get; set; } = 1; // 0=still, 1=normal, 2=lively
    public bool AnimationsEnabled { get; set; } = true;
    public double AnchorX { get; set; } = -1; // -1 means auto right-center
    public double AnchorY { get; set; } = -1;

    // 智能 Intelligence (Nexus / Prime)
    public string Endpoint { get; set; } = "";
    public string Model { get; set; } = "";
    public bool RememberKey { get; set; } = true;
    public string CustomGuidance { get; set; } = "";
    public bool AutoContextEnabled { get; set; } = true;
    public int ContextBudgetTokens { get; set; } = 3200;

    // 感知 Perception (Pulse / Deep Sense)
    public bool LearnPulse { get; set; } = true;
    public Dictionary<string,int> PulseSkips { get; set; } = new();
    public Dictionary<string,int> PulsePauses { get; set; } = new();
    public bool WatchCourses { get; set; }
    public bool WatchMedia { get; set; }
    public bool WatchCopies { get; set; }
    public bool WatchSwitches { get; set; }
    public bool PulseEnabled { get; set; } = false;
    public bool WindowTitleEnabled { get; set; } = false;
    public bool DeepSenseUiaEnabled { get; set; } = true; // Tier 1: on-wake UIA URL/selection/excerpt
    public bool DeepSenseVisionEnabled { get; set; } = false; // Tier 2: opt-in on-demand single-frame window capture
    public bool CognitiveHooksEnabled { get; set; } = true; // Low-friction curiosity/study/forgotten-file hooks
    public bool FocusProtection { get; set; } = true;
    public int FocusPauseMs { get; set; } = 2500;
    public bool AiProactiveEnabled { get; set; } = false;
    public int[] OfferWeights { get; set; } = [0, 0, 0]; // 0=pair, 1=reading, 2=rest
    public int DisabledOfferMask { get; set; } = 0;
    public List<string> ExcludedApps { get; set; } =
    [
        "TextInputHost.exe",
        "SearchHost.exe",
        "ShellExperienceHost.exe",
        "StartMenuExperienceHost.exe",
        "LockApp.exe"
    ];

    // 记忆 & 隐私 Memory & Privacy (Strand & Axis)
    public bool KeepMemory { get; set; } = true;
    public bool ShareActivityWithAi { get; set; } = true;
    public bool ShareResourcesWithAi { get; set; } = true;
    public bool DirectOpenLowRisk { get; set; } = true;
    public bool AutoDiscoverAppsOnStart { get; set; } = true;
    public bool AutoIndexLocalDocs { get; set; } = true;
    public List<string> CustomScanFolders { get; set; } = new();
}

public sealed class LinkResource
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    public string Kind { get; set; } = "app"; // app | web | file | folder | capability
    public List<string> Aliases { get; set; } = new();
    public string UsageNote { get; set; } = "";
    public List<string> Tags { get; set; } = new(); // e.g. 医学学习, 编程开发, 动画创作
    public List<string> Strengths { get; set; } = new(); // e.g. 深度讨论, 联网调研, 教材梳理, 代码开发
    public List<string> SuitableStages { get; set; } = new(); // explore | understand | organize | build | search | review
    public bool SupportsContextHandoff { get; set; } = false;
    public bool OwnedOrAvailable { get; set; } = true;
    public bool ShareWithAi { get; set; } = true;
    public bool AutoDiscovered { get; set; } = false;
    public string SourceOrigin { get; set; } = "user"; // user | app_scan | local_doc | bookmark
    public int UsageCount { get; set; } = 0;
    public DateTimeOffset? LastUsedUtc { get; set; }
    public DateTimeOffset? LastModifiedUtc { get; set; }
}

public sealed class InputAttachment
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Kind { get; set; } = "file"; // file | folder | image | screenshot | url | resource | memory | context
    public string Label { get; set; } = "";
    public string PathOrUrl { get; set; } = "";
    public string PreviewText { get; set; } = "";
    public string? Base64ImageData { get; set; }
    public string? MimeType { get; set; }
}

public sealed class StrandSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Title { get; set; } = "新对话";
    public bool TitleCustomized { get; set; } = false;
    public string? MatterId { get; set; }
    public string Preview { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class StrandMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string? SessionId { get; set; }
    public string Role { get; set; } = "user"; // user | assistant
    public string Content { get; set; } = "";
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<InputAttachment> Attachments { get; set; } = new();
    public string? QuotedText { get; set; }
    public string? ContextBadge { get; set; }
    public string? MatterId { get; set; }
    public AdaptiveSurface? Surface { get; set; }
    public bool Interrupted { get; set; } = false;
}

public sealed class StrandMemoryNote
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Category { get; set; } = "preference"; // preference | goal | habit | fact | correction
    public string Content { get; set; } = "";
    public string Source { get; set; } = "user"; // user | migrated | auto
    public string EvidenceKind { get; set; } = "user_explicit"; // observed | user_explicit | inferred
    public double Confidence { get; set; } = 1.0;
    public string? MatterId { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AppPairRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string TriggerPath { get; set; } = "";
    public string TargetPath { get; set; } = "";
    public string TriggerName { get; set; } = "";
    public string TargetName { get; set; } = "";
    public string Mode { get; set; } = "session"; // once | session | persistent
    public bool Paused { get; set; } = false;
    public int LaunchedCount { get; set; } = 0;
    public int SkippedCount { get; set; } = 0;
    public string TriggerReason { get; set; } = "";
    public DateTimeOffset? LastTriggeredUtc { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ScenePrepRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = "";
    public List<string> Triggers { get; set; } = new();
    public List<string> ResourceIds { get; set; } = new();
    public List<string> Tags { get; set; } = new();
}

public sealed class WorkTrailItem
{
    public string AppName { get; set; } = "";
    public string WindowTitle { get; set; } = "";
    public int Seconds { get; set; }
    public DateTimeOffset LastSeenUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class PulseSnapshot
{
    public string AppPath { get; set; } = "";
    public string AppName { get; set; } = "";
    public string PreviousAppPath { get; set; } = "";
    public string PreviousAppName { get; set; } = "";
    public string WindowTitle { get; set; } = "";
    public DateTimeOffset SampledAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public int SteadySeconds { get; set; } = 0;
    public int SwitchCount { get; set; } = 0;
    public int ActiveMinutes { get; set; } = 0;
    public bool Valid { get; set; } = false;
    public List<WorkTrailItem> RecentTrail { get; set; } = new();

    public bool IsFresh(DateTimeOffset now, int maxAgeSeconds = 300) =>
        Valid && !string.IsNullOrWhiteSpace(AppName) && (now - SampledAtUtc).TotalSeconds <= maxAgeSeconds;
}

public sealed class ProactiveOffer
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public int KindIndex { get; set; } // 0=app_pair, 1=reading_note, 2=rest_nudge, 3=ai_custom
    public string Kind { get; set; } = "app_pair";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Reason { get; set; } = "";
    public string PrimaryAction { get; set; } = "好的";
    public string SecondaryAction { get; set; } = "稍后";
    public string TriggerAppPath { get; set; } = "";
    public string TargetAppPath { get; set; } = "";
    public bool IsPreview { get; set; } = false;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class MigrationSummary
{
    public string SourceVersion { get; set; } = "";
    public DateTimeOffset MigratedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public int MigratedSpaces { get; set; }
    public int MigratedResources { get; set; }
    public int MigratedMessages { get; set; }
    public int MigratedMemoryNotes { get; set; }
    public bool MigratedEndpoint { get; set; }
    public bool MigratedPairRule { get; set; }
    public bool MigratedAppearance { get; set; }
}

public sealed class ApiPreset
{
    public string Name { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string SuggestedModel { get; set; } = "";
}

public sealed class AgentChoice {
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Path {get;set;}="";
    public string Hash {get;set;}="";
    public string Mode {get;set;}="";
}
