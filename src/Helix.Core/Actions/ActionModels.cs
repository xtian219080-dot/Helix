using System.Text.Json.Serialization;

namespace Helix.Core.Actions;

public enum ActionRiskLevel
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum ActionStepKind
{
    IdentifyMatter,
    AssembleContext,
    GenerateBriefPrompt,
    LaunchAuthorizedApp,
    VerifyAppRunning,
    WriteClipboard,
    VerifyClipboard
}

public enum ActionStepStatus
{
    Pending,
    Running,
    Verifying,
    Succeeded,
    Unverified,
    Failed,
    Skipped,
    Cancelled
}

public sealed class ActionStep
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public ActionStepKind Kind { get; set; }
    public string KindName => Kind.ToString();
    public string Label { get; set; } = "";
    public Dictionary<string, string> Parameters { get; set; } = new();
    public ActionRiskLevel RiskLevel { get; set; } = ActionRiskLevel.Low;
    public ActionStepStatus Status { get; set; } = ActionStepStatus.Pending;
    public string StatusName => Status.ToString().ToLowerInvariant();
    public int TimeoutMs { get; set; } = 6000;
    public bool Retryable { get; set; } = true;
    public int AttemptCount { get; set; }
    public string VerificationMethod { get; set; } = "";
    public string VerificationDetail { get; set; } = "";
    public string ErrorMessage { get; set; } = "";
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? FinishedAtUtc { get; set; }
}

public sealed class ActionRun
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string IntentText { get; set; } = "";
    public string? MatterId { get; set; }
    public string MatterTitle { get; set; } = "";
    public string TargetToolName { get; set; } = "";
    public string? TargetResourceId { get; set; }
    public List<ActionStep> Steps { get; set; } = new();
    public string Status { get; set; } = "planning"; // planning | running | verifying | succeeded | partial | failed | cancelled
    public string FeedbackMessage { get; set; } = "";
    public string ErrorSummary { get; set; } = "";
    public int GeneratedContentLength { get; set; }
    public string GeneratedContentSha256Prefix { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAtUtc { get; set; }

    /// <summary>
    /// Held in memory ONLY for retry when clipboard verification fails.
    /// Excluded from JSON serialization so clipboard body NEVER hits disk or logs!
    /// </summary>
    [JsonIgnore]
    public string? PreservedClipboardContent { get; set; }
}

public sealed record AppLaunchResult(bool Invoked, bool AlreadyRunning, int? ProcessId, string Detail, string? Error = null);

public sealed record AppVerifyResult(bool Verified, bool Unverified, uint Pid, string WindowTitle, string Detail);

public sealed record ClipboardWriteResult(bool Written, string? Error = null);

public sealed record ClipboardReadBackResult(bool Supported, bool HasText, int Length, string Sha256Hex, string Detail);

public interface IActionEnvironment
{
    Task<AppLaunchResult> LaunchAuthorizedResourceAsync(Helix.Core.Models.LinkResource resource, CancellationToken ct);
    Task<AppVerifyResult> VerifyAppRunningAsync(Helix.Core.Models.LinkResource resource, int timeoutMs, CancellationToken ct);
    Task<ClipboardWriteResult> WriteClipboardTextAsync(string text, CancellationToken ct);
    Task<ClipboardReadBackResult> ReadBackClipboardHashAsync(CancellationToken ct);
}
