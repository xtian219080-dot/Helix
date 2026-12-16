namespace Helix.Core.Blocks;

/// <summary>
/// Executable, strictly-constrained action attached to any block item, message card, or proactive hook.
/// Always validated and executed by Helix's C# controlled executor (never arbitrary shell commands).
/// </summary>
public sealed class BlockAction
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Label { get; set; } = "";
    /// <summary>
    /// open_resource | handoff_resource | open_url | steer | send_prompt | promote_focus | dismiss
    /// </summary>
    public string Type { get; set; } = "send_prompt";
    public string Target { get; set; } = ""; // resource id/name, file path, or https:// url
    public string Payload { get; set; } = ""; // prompt text, handoff context, or steering instruction
    public string Style { get; set; } = "secondary"; // primary | secondary | ghost
}

public sealed class ChecklistBlockItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..6];
    public string Text { get; set; } = "";
    public string Note { get; set; } = "";
    public bool Done { get; set; }
    public BlockAction? Action { get; set; }
}

public sealed class ResourceBlockItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string PathOrUrl { get; set; } = "";
    public string Kind { get; set; } = "web"; // app | web | file | folder | new_discovery
    public string Reason { get; set; } = "";
    public string Badge { get; set; } = ""; // e.g. "遗忘 18 天" | "为你新发现" | "可接力"
    public bool IsForgotten { get; set; }
    public bool IsNewDiscovery { get; set; }
    public bool SupportsHandoff { get; set; }
    public BlockAction? PrimaryAction { get; set; }
    public BlockAction? SecondaryAction { get; set; }
}

public sealed class CompareColumn
{
    public string Title { get; set; } = "";
    public List<string> Points { get; set; } = new();
}

public sealed class ChoiceBlockOption
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..6];
    public string Label { get; set; } = "";
    public string Feedback { get; set; } = "";
    public bool IsCorrect { get; set; }
}

/// <summary>
/// One of Helix's 7 orthogonal, composable UI primitives (Adaptive Output Blocks):
/// 1. summary   — headline + crisp takeaway
/// 2. checklist — interactive checkable steps with progress &amp; per-step actions
/// 3. resources — local / forgotten / newly discovered external resources with 1-click launch or handoff
/// 4. compare   — side-by-side structured comparison columns
/// 5. choice    — interactive self-test / hook question with instant inline feedback
/// 6. keypoints — concise structured takeaways / concept breakdown
/// 7. status    — verified action receipt (app launch / clipboard SHA-256 verification)
/// </summary>
public sealed class AdaptiveBlock
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Kind { get; set; } = "summary"; // summary | checklist | resources | compare | choice | keypoints | status
    public string Heading { get; set; } = "";
    public string Body { get; set; } = "";
    public string Tone { get; set; } = "neutral"; // neutral | success | warning | error | info
    public List<ChecklistBlockItem> Items { get; set; } = new();
    public List<ResourceBlockItem> Resources { get; set; } = new();
    public List<CompareColumn> Columns { get; set; } = new();
    public List<ChoiceBlockOption> Options { get; set; } = new();
    public List<string> Points { get; set; } = new();
    public List<BlockAction> Actions { get; set; } = new();
}

/// <summary>
/// Bidirectional co-guidance chip allowing the human to steer AI depth, angle, or role with 1 click.
/// </summary>
public sealed class SteeringChip
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..6];
    public string Label { get; set; } = "";
    public string Direction { get; set; } = "deeper"; // deeper | simpler | clinical | user_lead | handoff
    public string Prompt { get; set; } = "";
}

/// <summary>
/// A composable adaptive UI surface rendered identically across:
/// - L3 Proactive Hook Bubble (compact 1-2 blocks, 1-click promote to Focus Surface)
/// - Gate Focus Surface (pinned interactive workspace hiding the long chat stream)
/// - Inline Conversation Card (embedded cleanly beneath an AI message bubble)
/// </summary>
public sealed class AdaptiveSurface
{
    public string Id { get; set; } = "sf-" + Guid.NewGuid().ToString("N")[..8];
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Mode { get; set; } = "focus"; // focus | inline | bubble | receipt
    public string Category { get; set; } = "general"; // plan | study_hook | resources | comparison | action_receipt
    public string? SessionId { get; set; }
    public List<AdaptiveBlock> Blocks { get; set; } = new();
    public List<SteeringChip> SteeringChips { get; set; } = new();
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Controlled tool invocation requested by the LLM brain (either via OpenAI tool_calls or structured block).
/// </summary>
public sealed class AgentToolCall
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = ""; // open_resource | handoff_to_resource | search_local_resources | show_focus_surface
    public string ArgumentsJson { get; set; } = "{}";
}
