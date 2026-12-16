namespace Helix.Core.Prime;

public enum InteractionLevel
{
    L0_Silent = 0,
    L1_VisualHint = 1,
    L2_Whisper = 2,
    L3_ActionBubble = 3,
    L4_DeepCollab = 4,
    L5_SilentExecute = 5
}

public sealed class AdaptiveActionItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Label { get; set; } = "";
    public string Type { get; set; } = "dismiss"; // open_resource | open_bundle | auto_pair_always | auto_pair_once | expand_chat | later | decline | never | dismiss
    public string ResourceId { get; set; } = "";
    public string ResourcePath { get; set; } = "";
    public string TriggerPath { get; set; } = "";
    public string TargetPath { get; set; } = "";
    public string Payload { get; set; } = "";
    public string Style { get; set; } = "secondary"; // primary | secondary | ghost
}

public sealed class CardResourceItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Path { get; set; } = "";
    public string Kind { get; set; } = "app";
    public bool Selected { get; set; } = true;
}

public sealed class CardChoiceOption
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Explanation { get; set; } = "";
    public bool IsCorrect { get; set; }
}

public sealed class CardComparisonSide
{
    public string Title { get; set; } = "";
    public List<string> Pros { get; set; } = new();
    public List<string> Cons { get; set; } = new();
}

/// <summary>
/// Constrained dynamic UI component schema rendered directly inside the floating bubble
/// so users can finish lightweight tasks (open resource bundles, check understanding, compare options,
/// or authorize repetition rules) without jumping into full chat.
/// </summary>
public sealed class DynamicCardSpec
{
    public string CardType { get; set; } = "none"; // none | resource_bundle | quick_choice | comparison | repetition_offer
    public string Prompt { get; set; } = "";
    public List<CardResourceItem> Resources { get; set; } = new();
    public List<CardChoiceOption> Choices { get; set; } = new();
    public CardComparisonSide? LeftOption { get; set; }
    public CardComparisonSide? RightOption { get; set; }
}

/// <summary>
/// Validated structured decision emitted by Helix Prime (local engine or AI-assisted).
/// </summary>
public sealed class PrimeDecision
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Category { get; set; } = "general"; // app_pair | reading_note | rest_nudge | resource_prep | study_check | ai_custom
    public int KindIndex { get; set; } = 0;
    public List<string> Observations { get; set; } = new();
    public string InferredIntent { get; set; } = "";
    public double Confidence { get; set; }
    public bool AdditionalInputNeeded { get; set; }
    public List<string> RequestedInputs { get; set; } = new();
    public string Decision { get; set; } = "silent"; // silent | request_input | prepare | hint | suggest | ask | explain | execute_authorized
    public string OutputType { get; set; } = "none"; // none | dna_hint | whisper | action_bubble | dynamic_card | chat | silent_exec
    public InteractionLevel Level { get; set; } = InteractionLevel.L0_Silent;
    public double InterruptionCost { get; set; } = 0.5;
    public double ExpectedValue { get; set; } = 0.0;
    public string Message { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Reason { get; set; } = "";
    public string? MatterId { get; set; }
    public List<AdaptiveActionItem> Actions { get; set; } = new();
    public DynamicCardSpec? Card { get; set; }
    public Helix.Core.Blocks.AdaptiveSurface? Surface { get; set; }
    public int ExpiresInSeconds { get; set; } = 45;
    public bool IsPreview { get; set; }
    public string TriggerAppPath { get; set; } = "";
    public string TargetAppPath { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CategoryFeedbackStats
{
    public int Accepted { get; set; }
    public int OnceOnly { get; set; }
    public int AutoAuthorized { get; set; }
    public int Later { get; set; }
    public int Declined { get; set; }
    public int Ignored { get; set; }
    public bool PermanentlyMuted { get; set; }
    public DateTimeOffset? LastFeedbackUtc { get; set; }
    public DateTimeOffset? CooldownUntilUtc { get; set; }
}

/// <summary>
/// Long-term user adaptation profile persisted across sessions.
/// Learns gently from real interactions without ever punishing a single decline with permanent silence
/// or increasing nagging frequency to game acceptance rates.
/// </summary>
public sealed class UserAdaptationProfile
{
    public string PreferredOutputStyle { get; set; } = "concise"; // concise | balanced | detailed
    public double InterruptionTolerance { get; set; } = 0.55; // 0.15 .. 0.85
    public Dictionary<string, CategoryFeedbackStats> Categories { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> SteeringCounts { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public int ActionsAutomatedCount { get; set; }
    public int ManualStepsSavedCount { get; set; }
    public int SuggestionsShownCount { get; set; }
    public int SuggestionsSilencedByFocusCount { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AutomationExecutionLog
{
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public string RuleId { get; set; } = "";
    public string TriggerName { get; set; } = "";
    public string TargetName { get; set; } = "";
    public string Outcome { get; set; } = ""; // launched | focused_existing | skipped_visible | failed
    public string Reason { get; set; } = "";
}
