using Helix.Core.State;

namespace Helix.Core.Context;

/// <summary>
/// A coherent ongoing endeavor ("事情 Matter") that isolates context without forcing manual workspaces.
/// </summary>
public sealed class HelixMatter
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Title { get; set; } = "";
    public string Goal { get; set; } = "";
    public string Status { get; set; } = "active"; // active | paused | completed | archived
    public string Summary { get; set; } = "";
    public List<string> Decisions { get; set; } = new();
    public List<string> Constraints { get; set; } = new();
    public List<string> NextSteps { get; set; } = new();
    public List<string> Keywords { get; set; } = new();
    public List<string> RelatedResourceIds { get; set; } = new();
    public string PreferredToolHint { get; set; } = ""; // e.g. "Antigravity"
    public bool FollowUpEnabled { get; set; } = true;
    public DateTimeOffset? LastFollowUpUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Minimal structured perception event with strict TTL and provenance — never stores raw screen dumps or clipboard text.
/// </summary>
public sealed class PerceptionEvent
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Kind { get; set; } = "foreground_app"; // foreground_app | app_switch | dwell | idle_pause
    public string AppName { get; set; } = "";
    public string SanitizedTitle { get; set; } = "";
    public string Source { get; set; } = "pulse_win32";
    public double Confidence { get; set; } = 1.0;
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; } = DateTimeOffset.UtcNow.AddMinutes(5);

    public bool IsExpired(DateTimeOffset nowUtc) => nowUtc > ExpiresAtUtc;
}

/// <summary>
/// Audit record of exact context sources and token usage assembled for a model invocation.
/// Never stores raw clipboard text or sensitive memory dumps.
/// </summary>
public sealed class ContextSnapshot
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string? MatterId { get; set; }
    public string MatterTitle { get; set; } = "";
    public int BudgetTokens { get; set; } = 3200;
    public int UsedTokens { get; set; }
    public int HistoryTurnsIncluded { get; set; }
    public int HistoryTurnsTotal { get; set; }
    public int MemoryHitsCount { get; set; }
    public int PerceptionEventsIncluded { get; set; }
    public bool Truncated { get; set; }
    public List<ContextSourceUsage> Sources { get; set; } = new();
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SenseCapability
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string InformationProvided { get; set; } = "";
    public string PermissionKey { get; set; } = "";
    public bool Available { get; set; }
    public string Accuracy { get; set; } = "high"; // high | medium | low
    public string Cost { get; set; } = "low"; // zero | low | medium | high
    public string PrivacySensitivity { get; set; } = "low"; // low | medium | high
    public int TtlSeconds { get; set; } = 300;
}
