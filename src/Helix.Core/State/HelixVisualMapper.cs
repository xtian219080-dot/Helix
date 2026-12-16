namespace Helix.Core.State;

/// <summary>
/// Pure visual state derived deterministically from an authoritative HelixRuntimeSnapshot.
/// Both strands carry explicit meaning:
///   - Cyan strand: Input &amp; Sense (user intent, context, perception)
///   - Purple strand: Output &amp; Action (Helix reasoning, execution, verification)
///   - 5 Base-pair rungs:
///       0: Matter &lt;-&gt; Prime
///       1: Sense &lt;-&gt; Intent
///       2: Memory &lt;-&gt; Context
///       3: Plan &lt;-&gt; Action
///       4: Action &lt;-&gt; Verify
/// </summary>
public sealed class HelixVisualState
{
    public string Phase { get; set; } = "unknown";
    public string StatusLabel { get; set; } = "未初始化";
    public double Brightness { get; set; } = 0.55;
    public double Saturation { get; set; } = 0.45;
    public double RotationSpeed { get; set; } = 0.0;
    public string CyanPulseMode { get; set; } = "muted"; // none | muted | steady | input_wave | breathe
    public string PurplePulseMode { get; set; } = "muted"; // none | muted | steady | action_flow | closing_verify | breathe | complete_sweep | error_break
    public bool[] ActiveRungs { get; set; } = [false, false, false, false, false];
    public bool RungBroken { get; set; }
    public double ContextLoadRatio { get; set; }
    public string AccentMode { get; set; } = "neutral"; // neutral | normal | success | error | offline
    public bool DataPresent { get; set; }
}

public static class HelixVisualMapper
{
    public static HelixVisualState DeriveHelixVisual(HelixRuntimeSnapshot? snapshot)
    {
        if (snapshot is null || snapshot.PhaseEnum == HelixPhase.Unknown)
        {
            return new HelixVisualState
            {
                Phase = "unknown",
                StatusLabel = "未初始化",
                Brightness = 0.50,
                Saturation = 0.40,
                RotationSpeed = 0.0,
                CyanPulseMode = "muted",
                PurplePulseMode = "muted",
                ActiveRungs = [false, false, false, false, false],
                RungBroken = false,
                ContextLoadRatio = 0.0,
                AccentMode = "neutral",
                DataPresent = false
            };
        }

        double budget = Math.Max(1, snapshot.Context.BudgetTokens);
        double loadRatio = Compat.Clamp(snapshot.Context.UsedTokens / budget, 0.0, 1.0);
        bool hasMatter = snapshot.ActiveMatter is not null && !string.IsNullOrWhiteSpace(snapshot.ActiveMatter.Id);
        bool hasSense = snapshot.Perception.Status is "active" or "idle" && snapshot.Perception.LastEventUtc.HasValue;
        bool hasMemoryHit = snapshot.Memory.HitCount > 0;
        bool hasAction = snapshot.Action.Status is "planning" or "running" or "verifying" or "succeeded" or "partial" or "failed";

        var visual = new HelixVisualState
        {
            Phase = snapshot.Phase,
            StatusLabel = snapshot.PhaseLabel,
            ContextLoadRatio = Math.Round(loadRatio, 3),
            DataPresent = true
        };

        switch (snapshot.PhaseEnum)
        {
            case HelixPhase.Idle:
                visual.Brightness = 0.56;
                visual.Saturation = 0.85;
                visual.RotationSpeed = 0.55;
                visual.CyanPulseMode = "none"; // Never fake activity in idle
                visual.PurplePulseMode = "none";
                visual.ActiveRungs = [hasMatter, false, false, false, false];
                visual.AccentMode = "normal";
                break;

            case HelixPhase.Awake:
                visual.Brightness = 0.84;
                visual.Saturation = 1.0;
                visual.RotationSpeed = 0.85;
                visual.CyanPulseMode = "steady";
                visual.PurplePulseMode = "steady";
                visual.ActiveRungs = [hasMatter, hasSense, hasMemoryHit, false, false];
                visual.AccentMode = "normal";
                break;

            case HelixPhase.Perceiving:
                visual.Brightness = 0.86;
                visual.Saturation = 1.0;
                visual.RotationSpeed = 0.92;
                visual.CyanPulseMode = "input_wave";
                visual.PurplePulseMode = "steady";
                visual.ActiveRungs = [hasMatter, true, hasMemoryHit, false, false];
                visual.AccentMode = "normal";
                break;

            case HelixPhase.Thinking:
                visual.Brightness = 0.95;
                visual.Saturation = 1.0;
                visual.RotationSpeed = 1.15;
                visual.CyanPulseMode = "steady";
                visual.PurplePulseMode = "breathe";
                visual.ActiveRungs = [true, hasSense, true, true, false];
                visual.AccentMode = "normal";
                break;

            case HelixPhase.Acting:
                visual.Brightness = 0.96;
                visual.Saturation = 1.0;
                visual.RotationSpeed = 1.25;
                visual.CyanPulseMode = "steady";
                visual.PurplePulseMode = "action_flow";
                visual.ActiveRungs = [hasMatter, hasSense, hasMemoryHit, true, false];
                visual.AccentMode = "normal";
                break;

            case HelixPhase.Verifying:
                visual.Brightness = 0.94;
                visual.Saturation = 1.0;
                visual.RotationSpeed = 1.05;
                visual.CyanPulseMode = "steady";
                visual.PurplePulseMode = "closing_verify";
                visual.ActiveRungs = [hasMatter, false, false, true, true];
                visual.AccentMode = "normal";
                break;

            case HelixPhase.Waiting:
                visual.Brightness = 0.74;
                visual.Saturation = 0.90;
                visual.RotationSpeed = 0.65;
                visual.CyanPulseMode = "breathe";
                visual.PurplePulseMode = "breathe";
                visual.ActiveRungs = [hasMatter, hasSense, hasMemoryHit, hasAction, false];
                visual.AccentMode = "normal";
                break;

            case HelixPhase.Success:
                visual.Brightness = 0.96;
                visual.Saturation = 1.0;
                visual.RotationSpeed = 0.85;
                visual.CyanPulseMode = "steady";
                visual.PurplePulseMode = "complete_sweep";
                visual.ActiveRungs = [true, true, true, true, true];
                visual.AccentMode = "success";
                break;

            case HelixPhase.Error:
                visual.Brightness = 0.82;
                visual.Saturation = 0.95;
                visual.RotationSpeed = 0.25;
                visual.CyanPulseMode = "steady";
                visual.PurplePulseMode = "error_break";
                visual.ActiveRungs = [hasMatter, false, false, true, false];
                visual.RungBroken = true; // Shape + motion + color cue, never color-only!
                visual.AccentMode = "error";
                break;

            case HelixPhase.Offline:
                visual.Brightness = 0.44;
                visual.Saturation = 0.14;
                visual.RotationSpeed = 0.0;
                visual.CyanPulseMode = "none";
                visual.PurplePulseMode = "none";
                visual.ActiveRungs = [false, false, false, false, false];
                visual.AccentMode = "offline";
                break;
        }

        return visual;
    }
}
