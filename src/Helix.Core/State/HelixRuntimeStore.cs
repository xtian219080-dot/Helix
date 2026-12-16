namespace Helix.Core.State;

/// <summary>
/// Single authoritative runtime state store for Helix.
/// All surfaces (Double Helix visual, Status Inspector, Action Progress, Chat Feedback, Settings)
/// subscribe to snapshots from this store. Starts in Unknown (neutral), validates legal phase
/// transitions, records traceable transition history, and bumps a monotonic revision on every change.
/// </summary>
public sealed class HelixRuntimeStore
{
    private readonly object _sync = new();
    private readonly List<PhaseTransitionRecord> _transitions = new();

    private HelixPhase _phase = HelixPhase.Unknown;
    private ActiveMatterRef? _activeMatter;
    private RuntimeContextState _context = new();
    private RuntimePerceptionState _perception = new();
    private RuntimeMemoryState _memory = new();
    private RuntimeActionState _action = new();
    private RuntimeHealthState _health = new();
    private DateTimeOffset _updatedAtUtc = DateTimeOffset.UtcNow;
    private long _revision = 0;
    private string _lastSource = "bootstrap";

    public event Action<HelixRuntimeSnapshot>? Changed;

    public static bool CanTransition(HelixPhase from, HelixPhase to)
    {
        if (from == to) return true;
        if (to is HelixPhase.Error or HelixPhase.Offline or HelixPhase.Idle or HelixPhase.Awake)
            return true;

        return from switch
        {
            HelixPhase.Unknown => true,
            HelixPhase.Idle => to is HelixPhase.Perceiving or HelixPhase.Awake or HelixPhase.Thinking or HelixPhase.Acting or HelixPhase.Waiting,
            HelixPhase.Awake => to is HelixPhase.Perceiving or HelixPhase.Thinking or HelixPhase.Acting or HelixPhase.Waiting or HelixPhase.Success,
            HelixPhase.Perceiving => to is HelixPhase.Thinking or HelixPhase.Acting or HelixPhase.Waiting or HelixPhase.Success,
            HelixPhase.Thinking => to is HelixPhase.Acting or HelixPhase.Verifying or HelixPhase.Waiting or HelixPhase.Success or HelixPhase.Perceiving,
            HelixPhase.Acting => to is HelixPhase.Verifying or HelixPhase.Waiting or HelixPhase.Success or HelixPhase.Thinking,
            HelixPhase.Verifying => to is HelixPhase.Success or HelixPhase.Waiting or HelixPhase.Acting,
            HelixPhase.Waiting => to is HelixPhase.Perceiving or HelixPhase.Thinking or HelixPhase.Acting or HelixPhase.Verifying or HelixPhase.Success,
            HelixPhase.Success => to is HelixPhase.Perceiving or HelixPhase.Thinking or HelixPhase.Acting or HelixPhase.Waiting,
            HelixPhase.Error => to is HelixPhase.Perceiving or HelixPhase.Thinking or HelixPhase.Acting or HelixPhase.Waiting,
            HelixPhase.Offline => to is HelixPhase.Perceiving or HelixPhase.Thinking or HelixPhase.Acting or HelixPhase.Waiting,
            _ => false
        };
    }

    public bool TrySetPhase(HelixPhase next, string source, string reason = "", DateTimeOffset? nowUtc = null)
    {
        HelixRuntimeSnapshot? snap = null;
        lock (_sync)
        {
            if (!CanTransition(_phase, next))
                return false;

            if (_phase == next && string.IsNullOrEmpty(reason))
                return true;

            var from = _phase;
            _phase = next;
            _revision++;
            _updatedAtUtc = nowUtc ?? DateTimeOffset.UtcNow;
            _lastSource = string.IsNullOrWhiteSpace(source) ? "system" : source;

            _transitions.Add(new PhaseTransitionRecord
            {
                Revision = _revision,
                FromPhase = from.ToWireName(),
                ToPhase = next.ToWireName(),
                Source = _lastSource,
                Reason = reason,
                TimestampUtc = _updatedAtUtc
            });
            if (_transitions.Count > 24)
                _transitions.RemoveRange(0, _transitions.Count - 24);

            snap = BuildSnapshotLocked();
        }

        Changed?.Invoke(snap);
        return true;
    }

    public HelixRuntimeSnapshot Update(
        string source,
        HelixPhase? phase = null,
        string phaseReason = "",
        ActiveMatterRef? activeMatter = null,
        bool clearActiveMatter = false,
        RuntimeContextState? context = null,
        RuntimePerceptionState? perception = null,
        RuntimeMemoryState? memory = null,
        RuntimeActionState? action = null,
        RuntimeHealthState? health = null,
        DateTimeOffset? nowUtc = null)
    {
        HelixRuntimeSnapshot snap;
        lock (_sync)
        {
            var ts = nowUtc ?? DateTimeOffset.UtcNow;
            _lastSource = string.IsNullOrWhiteSpace(source) ? "system" : source;

            if (phase.HasValue && CanTransition(_phase, phase.Value) && _phase != phase.Value)
            {
                var from = _phase;
                _phase = phase.Value;
                _transitions.Add(new PhaseTransitionRecord
                {
                    Revision = _revision + 1,
                    FromPhase = from.ToWireName(),
                    ToPhase = phase.Value.ToWireName(),
                    Source = _lastSource,
                    Reason = phaseReason,
                    TimestampUtc = ts
                });
                if (_transitions.Count > 24)
                    _transitions.RemoveRange(0, _transitions.Count - 24);
            }

            if (clearActiveMatter) _activeMatter = null;
            else if (activeMatter is not null) _activeMatter = activeMatter.Clone();

            if (context is not null) _context = context.Clone();
            if (perception is not null) _perception = perception.Clone();
            if (memory is not null) _memory = memory.Clone();
            if (action is not null) _action = action.Clone();
            if (health is not null) _health = health.Clone();

            _revision++;
            _updatedAtUtc = ts;
            snap = BuildSnapshotLocked();
        }

        Changed?.Invoke(snap);
        return snap;
    }

    public HelixRuntimeSnapshot GetSnapshot()
    {
        lock (_sync)
        {
            return BuildSnapshotLocked();
        }
    }

    public IReadOnlyList<PhaseTransitionRecord> GetTransitionHistory()
    {
        lock (_sync)
        {
            return _transitions.ToList();
        }
    }

    private HelixRuntimeSnapshot BuildSnapshotLocked() => new()
    {
        PhaseEnum = _phase,
        ActiveMatter = _activeMatter?.Clone(),
        Context = _context.Clone(),
        Perception = _perception.Clone(),
        Memory = _memory.Clone(),
        Action = _action.Clone(),
        Health = _health.Clone(),
        UpdatedAtUtc = _updatedAtUtc,
        Revision = _revision,
        Source = _lastSource
    };
}
