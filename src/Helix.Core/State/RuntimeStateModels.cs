namespace Helix.Core.State;

public enum HelixPhase
{
    Unknown = 0,
    Idle = 1,
    Awake = 2,
    Perceiving = 3,
    Thinking = 4,
    Acting = 5,
    Verifying = 6,
    Waiting = 7,
    Success = 8,
    Error = 9,
    Offline = 10
}

public static class HelixPhaseNames
{
    public static string ToWireName(this HelixPhase phase) => phase switch
    {
        HelixPhase.Idle => "idle",
        HelixPhase.Awake => "awake",
        HelixPhase.Perceiving => "perceiving",
        HelixPhase.Thinking => "thinking",
        HelixPhase.Acting => "acting",
        HelixPhase.Verifying => "verifying",
        HelixPhase.Waiting => "waiting",
        HelixPhase.Success => "success",
        HelixPhase.Error => "error",
        HelixPhase.Offline => "offline",
        _ => "unknown"
    };

    public static string ToDisplayLabel(this HelixPhase phase) => phase switch
    {
        HelixPhase.Idle => "待机感知",
        HelixPhase.Awake => "已唤醒",
        HelixPhase.Perceiving => "感知输入",
        HelixPhase.Thinking => "理解与推理",
        HelixPhase.Acting => "执行动作",
        HelixPhase.Verifying => "结果验证",
        HelixPhase.Waiting => "等待回应",
        HelixPhase.Success => "已完成",
        HelixPhase.Error => "异常中断",
        HelixPhase.Offline => "离线 / 未连接",
        _ => "未初始化"
    };
}

public sealed class ActiveMatterRef
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Status { get; set; } = "active";
    public string Goal { get; set; } = "";
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public ActiveMatterRef Clone() => new()
    {
        Id = Id,
        Title = Title,
        Status = Status,
        Goal = Goal,
        UpdatedAtUtc = UpdatedAtUtc
    };
}

public sealed class ContextSourceUsage
{
    public string Kind { get; set; } = ""; // identity | matter | history | memory | perception | resources | action | attachment
    public string Label { get; set; } = "";
    public int Tokens { get; set; }
    public string Source { get; set; } = "";
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;

    public ContextSourceUsage Clone() => new()
    {
        Kind = Kind,
        Label = Label,
        Tokens = Tokens,
        Source = Source,
        TimestampUtc = TimestampUtc
    };
}

public sealed class RuntimeContextState
{
    public int UsedTokens { get; set; }
    public int BudgetTokens { get; set; } = 3200;
    public int MemoryCount { get; set; }
    public int HistoryTurnsIncluded { get; set; }
    public int HistoryTurnsTotal { get; set; }
    public bool Truncated { get; set; }
    public List<ContextSourceUsage> Sources { get; set; } = new();

    public RuntimeContextState Clone() => new()
    {
        UsedTokens = UsedTokens,
        BudgetTokens = BudgetTokens,
        MemoryCount = MemoryCount,
        HistoryTurnsIncluded = HistoryTurnsIncluded,
        HistoryTurnsTotal = HistoryTurnsTotal,
        Truncated = Truncated,
        Sources = Sources.Select(s => s.Clone()).ToList()
    };
}

public sealed class RuntimePerceptionState
{
    public string Status { get; set; } = "unknown"; // unknown | disabled | idle | active | paused
    public string ActiveApp { get; set; } = "";
    public string FocusState { get; set; } = "unknown"; // unknown | focused | transitioning | idle
    public double InterruptionCost { get; set; } = 0.5;
    public double Confidence { get; set; } = 0.0;
    public DateTimeOffset? LastEventUtc { get; set; }

    public RuntimePerceptionState Clone() => new()
    {
        Status = Status,
        ActiveApp = ActiveApp,
        FocusState = FocusState,
        InterruptionCost = InterruptionCost,
        Confidence = Confidence,
        LastEventUtc = LastEventUtc
    };
}

public sealed class RuntimeMemoryState
{
    public string Status { get; set; } = "unknown"; // unknown | disabled | idle | retrieved
    public int HitCount { get; set; }
    public int TotalCount { get; set; }
    public DateTimeOffset? LastRetrievedUtc { get; set; }

    public RuntimeMemoryState Clone() => new()
    {
        Status = Status,
        HitCount = HitCount,
        TotalCount = TotalCount,
        LastRetrievedUtc = LastRetrievedUtc
    };
}

public sealed class RuntimeActionState
{
    public string RunId { get; set; } = "";
    public string Label { get; set; } = "";
    public int CurrentStep { get; set; }
    public int TotalSteps { get; set; }
    public string CurrentStepLabel { get; set; } = "";
    public double Progress { get; set; }
    public string Status { get; set; } = "idle"; // idle | planning | running | verifying | succeeded | partial | failed | cancelled
    public string VerificationSummary { get; set; } = "";
    public string ErrorMessage { get; set; } = "";

    public RuntimeActionState Clone() => new()
    {
        RunId = RunId,
        Label = Label,
        CurrentStep = CurrentStep,
        TotalSteps = TotalSteps,
        CurrentStepLabel = CurrentStepLabel,
        Progress = Progress,
        Status = Status,
        VerificationSummary = VerificationSummary,
        ErrorMessage = ErrorMessage
    };
}

public sealed class RuntimeHealthState
{
    public string Status { get; set; } = "unknown"; // unknown | ok | warning | error | offline
    public string Message { get; set; } = "";
    public string Code { get; set; } = "";

    public RuntimeHealthState Clone() => new()
    {
        Status = Status,
        Message = Message,
        Code = Code
    };
}

public sealed class PhaseTransitionRecord
{
    public long Revision { get; set; }
    public string FromPhase { get; set; } = "unknown";
    public string ToPhase { get; set; } = "unknown";
    public string Source { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class HelixRuntimeSnapshot
{
    public HelixPhase PhaseEnum { get; set; } = HelixPhase.Unknown;
    public string Phase => PhaseEnum.ToWireName();
    public string PhaseLabel => PhaseEnum.ToDisplayLabel();
    public ActiveMatterRef? ActiveMatter { get; set; }
    public RuntimeContextState Context { get; set; } = new();
    public RuntimePerceptionState Perception { get; set; } = new();
    public RuntimeMemoryState Memory { get; set; } = new();
    public RuntimeActionState Action { get; set; } = new();
    public RuntimeHealthState Health { get; set; } = new();
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public long Revision { get; set; }
    public string Source { get; set; } = "bootstrap";
}
