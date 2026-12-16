using System.Text.Json.Serialization;

namespace Helix.Core.Context;

/// <summary>
/// Tiered Deep Sense snapshot captured on demand right before Helix wakes or when Prime requests deeper context.
/// Tier 0: Foreground app + title (zero cost)
/// Tier 1: Windows UI Automation structured read (browser URL, zero-clipboard-pollution selection, focused document excerpt)
/// Tier 2: Authorized single-frame external window visual capture (only on explicit visual cue or user toggle)
/// </summary>
public sealed class DeepSenseSnapshot
{
    public DateTimeOffset CapturedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public int Tier { get; set; } = 0; // 0 | 1 | 2
    public string AppName { get; set; } = "";
    public string AppPath { get; set; } = "";
    public string WindowTitle { get; set; } = "";
    public string BrowserUrl { get; set; } = "";
    public string SelectedText { get; set; } = "";
    public string FocusedExcerpt { get; set; } = "";
    public bool HasVisualFrame { get; set; }
    public string SourceSummary { get; set; } = "";
    public int TtlSeconds { get; set; } = 180;

    /// <summary>
    /// Kept strictly in memory for the current turn; never written to disk or logs.
    /// </summary>
    [JsonIgnore]
    public string? VisualBase64 { get; set; }

    [JsonIgnore]
    public string? VisualMimeType { get; set; }

    public bool IsFresh(DateTimeOffset nowUtc) =>
        !string.IsNullOrWhiteSpace(AppName) && (nowUtc - CapturedAtUtc).TotalSeconds <= TtlSeconds;

    public bool HasTier1Content =>
        !string.IsNullOrWhiteSpace(BrowserUrl) ||
        !string.IsNullOrWhiteSpace(SelectedText) ||
        !string.IsNullOrWhiteSpace(FocusedExcerpt);

    public string BuildWhisperLabel()
    {
        if (!string.IsNullOrWhiteSpace(SourceSummary)) return SourceSummary;
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(SelectedText)) parts.Add("选中文本");
        if (!string.IsNullOrWhiteSpace(BrowserUrl)) parts.Add("网页地址");
        if (!string.IsNullOrWhiteSpace(FocusedExcerpt)) parts.Add("当前段落");
        if (HasVisualFrame) parts.Add("窗口画面");
        string suffix = parts.Count > 0 ? $"（含 {string.Join(" · ", parts)}）" : "";
        string titlePart = !string.IsNullOrWhiteSpace(WindowTitle)
            ? $" · {(WindowTitle.Length > 18 ? WindowTitle[..18] + "…" : WindowTitle)}"
            : "";
        return $"{AppName}{titlePart}{suffix}";
    }

    public object ToUiPreviewDto() => new
    {
        tier = Tier,
        appName = AppName,
        windowTitle = WindowTitle,
        browserUrl = BrowserUrl,
        hasSelection = !string.IsNullOrWhiteSpace(SelectedText),
        selectionLength = SelectedText.Length,
        hasExcerpt = !string.IsNullOrWhiteSpace(FocusedExcerpt),
        excerptLength = FocusedExcerpt.Length,
        hasVisualFrame = HasVisualFrame,
        whisperLabel = BuildWhisperLabel(),
        capturedAtUtc = CapturedAtUtc
    };
}

/// <summary>
/// Semantic detector for when a user utterance requires Tier 2 on-demand single-frame window vision
/// (only invoked when user explicitly authorized DeepSenseVisionEnabled).
/// </summary>
public static class DeepSenseIntentDetector
{
    private static readonly string[] ExplicitVisualCues =
    [
        "这个图", "这张图", "图里", "图中", "图谱", "图表", "画面", "屏幕上",
        "看看屏幕", "看看窗口", "当前界面", "界面上", "看下这个图", "帮我看看这页", "截图看看"
    ];

    private static readonly string[] DeicticCues =
    [
        "这个", "这段", "这页", "这里", "眼前", "上面这个", "当前这个", "帮我理解这个", "解释一下这个"
    ];

    public static bool ShouldRequestOnDemandVision(string userInput, DeepSenseSnapshot? tier1Snapshot)
    {
        string text = (userInput ?? "").Trim();
        if (string.IsNullOrEmpty(text)) return false;

        if (ExplicitVisualCues.Any(c => text.ContainsIgnoreCase(c)))
            return true;

        // If user points at "this / this page" and Tier 1 UIA couldn't extract text (e.g. scanned PDF / diagram)
        bool hasDeictic = DeicticCues.Any(c => text.ContainsIgnoreCase(c));
        bool tier1HasText = tier1Snapshot is not null &&
            (!string.IsNullOrWhiteSpace(tier1Snapshot.SelectedText) ||
             !string.IsNullOrWhiteSpace(tier1Snapshot.FocusedExcerpt));

        return hasDeictic && !tier1HasText;
    }
}
