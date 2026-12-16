using System.Text.Json.Serialization;

namespace Helix.Core.Dispatch;

/// <summary>
/// Tracks an outbound handoff from Helix to an external authorized resource (e.g. Gemini, NotebookLM, Antigravity)
/// and any takeaway the user brings back into the active Matter.
/// Never stores raw clipboard dumps — only short intent summary and user-approved distilled takeaway.
/// </summary>
public sealed class HandoffRecord
{
    public string Id { get; set; } = "ho-" + Guid.NewGuid().ToString("N")[..8];
    public string MatterId { get; set; } = "";
    public string MatterTitle { get; set; } = "";
    public string ResourceId { get; set; } = "";
    public string ResourceTitle { get; set; } = "";
    public string ResourcePath { get; set; } = "";
    public string Stage { get; set; } = "understand"; // explore | understand | organize | build | search | review
    public string IntentSummary { get; set; } = "";
    public DateTimeOffset DispatchedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReturnedAtUtc { get; set; }
    public int DurationSeconds { get; set; }
    public string Status { get; set; } = "dispatched"; // dispatched | distilled | dismissed
    public string DistilledTakeaway { get; set; } = "";
    public bool ClipboardVerified { get; set; }
    public string OutboundDigest { get; set; } = "";
    public string PromptSha256Prefix { get; set; } = "";
}

/// <summary>
/// A concrete recommendation to hand off a task to an authorized external resource the user already owns,
/// carrying a structured context prompt instead of forcing Helix to solve everything locally.
/// </summary>
public sealed class HandoffRecommendation
{
    public string ResourceId { get; set; } = "";
    public string ResourceTitle { get; set; } = "";
    public string ResourcePath { get; set; } = "";
    public string ResourceKind { get; set; } = "web";
    public List<string> Strengths { get; set; } = new();
    public string Stage { get; set; } = "understand";
    public string StageLabel { get; set; } = "深入讨论";
    public string Reason { get; set; } = "";
    public string ContextSummary { get; set; } = "";
    public string NextStepHint { get; set; } = "";
    public double Score { get; set; }
    public bool ExplicitToolMention { get; set; }

    /// <summary>
    /// Built on demand in memory for clipboard handoff; never serialized to logs or persistent state.
    /// </summary>
    [JsonIgnore]
    public string GeneratedPrompt { get; set; } = "";
}

public sealed class ResourceDispatchPlan
{
    public bool ShouldSuggestHandoff { get; set; }
    public bool AutoExecuteRecommended { get; set; }
    public string Stage { get; set; } = "quick";
    public string Headline { get; set; } = "";
    public string OriginalQuery { get; set; } = "";
    public string MatterId { get; set; } = "";
    public string MatterTitle { get; set; } = "";
    public List<HandoffRecommendation> Recommendations { get; set; } = new();
}

public sealed class DistillReturnResult
{
    public bool Ok { get; set; }
    public string SummaryLine { get; set; } = "";
    public string MatterTitle { get; set; } = "";
    public string NextStepGuidance { get; set; } = "";
    public HandoffRecommendation? NextRecommendation { get; set; }
}
