using Helix.Core.Link;
using Helix.Core.Models;

namespace Helix.Core.Pulse;

/// <summary>
/// Pulse + Strand — Lightweight foreground activity state machine, pre-wake snapshot keeper,
/// adaptive proactive suggestion engine, feedback learner, and App-Pair auto-delegation tracker.
/// </summary>
public sealed class PulseEngine
{
    private string _currentAppPath = "";
    private string _previousAppPath = "";
    private string _currentTitle = "";
    private int _switchCount;
    private int _windowTicks;
    private int _steadyTicks;
    private int _activeTicks;
    private int _quietTicks;
    private readonly int[] _cooldownTicks = new int[3];
    private DateTimeOffset _lastSampleUtc = DateTimeOffset.MinValue;

    // App-Pair runtime tracker
    private readonly Dictionary<string, (uint CandidatePid, uint SeenPid, int Steps)> _pairTrackers = new();

    private readonly List<WorkTrailItem> _recentTrail = new();

    public PulseSnapshot LastExternalSnapshot { get; private set; } = new();

    public void Reset()
    {
        _currentAppPath = "";
        _previousAppPath = "";
        _currentTitle = "";
        _switchCount = 0;
        _windowTicks = 0;
        _steadyTicks = 0;
        _activeTicks = 0;
        _recentTrail.Clear();
        LastExternalSnapshot = new PulseSnapshot();
    }

    private void RecordTrailItem(string appName, string title, DateTimeOffset nowUtc)
    {
        _recentTrail.RemoveAll(x => (nowUtc - x.LastSeenUtc).TotalMinutes > 10);
        var existing = _recentTrail.FirstOrDefault(x =>
            x.AppName.Equals(appName, StringComparison.OrdinalIgnoreCase) &&
            x.WindowTitle.Equals(title, StringComparison.Ordinal));
        if (existing is not null)
        {
            existing.Seconds += 1;
            existing.LastSeenUtc = nowUtc;
        }
        else
        {
            _recentTrail.Add(new WorkTrailItem
            {
                AppName = appName,
                WindowTitle = title,
                Seconds = 1,
                LastSeenUtc = nowUtc
            });
            if (_recentTrail.Count > 6)
                _recentTrail.RemoveAt(0);
        }
    }

    /// <summary>
    /// Feeds an 800ms foreground sample from an external (non-Helix) window.
    /// Preserves the pre-wake snapshot and optionally returns a proactive offer candidate.
    /// </summary>
    public ProactiveOffer? ObserveSample(
        HelixConfig config,
        IReadOnlyList<AppPairRule> pairRules,
        string exePath,
        string windowTitle,
        uint idleMs,
        DateTimeOffset nowUtc,
        bool isFullscreen = false)
    {
        if (_quietTicks > 0) _quietTicks--;
        for (int i = 0; i < 3; i++)
            if (_cooldownTicks[i] > 0) _cooldownTicks[i]--;

        if (!config.PulseEnabled) return null;
        if (idleMs >= 90_000)
        {
            _switchCount = 0;
            _steadyTicks = 0;
            _activeTicks = 0;
            return null;
        }
        if (isFullscreen || string.IsNullOrWhiteSpace(exePath)) return null;

        string baseName = LinkCatalogService.GetBaseName(exePath);
        if (LinkCatalogService.IsSystemNoisePath(exePath) ||
            config.ExcludedApps.Any(e => e.Equals(baseName, StringComparison.OrdinalIgnoreCase)))
            return null;

        if (_lastSampleUtc != DateTimeOffset.MinValue && (nowUtc - _lastSampleUtc).TotalSeconds > 90)
        {
            _switchCount = 0;
            _steadyTicks = 0;
            _activeTicks = 0;
        }
        _lastSampleUtc = nowUtc;

        if (++_windowTicks > 375) // ~5 minutes at 800ms
        {
            _switchCount = 0;
            _windowTicks = 1;
        }

        if (!exePath.Equals(_currentAppPath, StringComparison.OrdinalIgnoreCase))
        {
            _switchCount = exePath.Equals(_previousAppPath, StringComparison.OrdinalIgnoreCase)
                ? _switchCount + 1
                : (string.IsNullOrEmpty(_currentAppPath) ? 0 : 1);
            _previousAppPath = _currentAppPath;
            _currentAppPath = exePath;
            _steadyTicks = 0;
        }

        string effectiveTitle = config.WindowTitleEnabled ? windowTitle : "";
        if (!effectiveTitle.Equals(_currentTitle, StringComparison.Ordinal))
        {
            _currentTitle = effectiveTitle;
            _steadyTicks = 0;
        }

        _steadyTicks = Math.Min(_steadyTicks + 1, 100_000);
        _activeTicks = Math.Min(_activeTicks + 1, 100_000);

        string cleanApp = LinkCatalogService.CleanDisplayName(_currentAppPath);
        RecordTrailItem(cleanApp, effectiveTitle, nowUtc);

        // Always update pre-wake snapshot so Sense feeds current work as ambient invisible input!
        LastExternalSnapshot = new PulseSnapshot
        {
            AppPath = _currentAppPath,
            AppName = cleanApp,
            PreviousAppPath = _previousAppPath,
            PreviousAppName = string.IsNullOrEmpty(_previousAppPath) ? "" : LinkCatalogService.CleanDisplayName(_previousAppPath),
            WindowTitle = effectiveTitle,
            SampledAtUtc = nowUtc,
            SteadySeconds = _steadyTicks * 4 / 5,
            SwitchCount = _switchCount,
            ActiveMinutes = _activeTicks / 75,
            Valid = true,
            RecentTrail = _recentTrail
                .OrderByDescending(x => x.LastSeenUtc)
                .Select(x => new WorkTrailItem
                {
                    AppName = x.AppName,
                    WindowTitle = x.WindowTitle,
                    Seconds = x.Seconds,
                    LastSeenUtc = x.LastSeenUtc
                })
                .ToList()
        };

        // Check focus protection & quiet window
        if (_quietTicks > 0) return null;
        if (config.FocusProtection && idleMs < (uint)Math.Max(500, config.FocusPauseMs)) return null;

        int[] weights = config.OfferWeights is { Length: 3 } ? config.OfferWeights : [0, 0, 0];

        // 0: Repeated app switching -> suggest App Pair
        if (CanSuggest(config, 0) &&
            !string.IsNullOrEmpty(_previousAppPath) &&
            _switchCount >= Math.Max(4, 8 - 2 * weights[0]) &&
            !AlreadyPaired(pairRules, _currentAppPath, _previousAppPath))
        {
            string a = LinkCatalogService.CleanDisplayName(_previousAppPath);
            string b = LinkCatalogService.CleanDisplayName(_currentAppPath);
            return new ProactiveOffer
            {
                KindIndex = 0,
                Kind = "app_pair",
                Title = $"以后打开 {a} 时，也自动帮你准备好 {b}？",
                Detail = $"最近 5 分钟内在 {a} 和 {b} 之间切换了 {_switchCount} 次",
                Reason = $"检测到你在 {a} 与 {b} 之间反复往返切换 {_switchCount} 次，未读取窗口正文。",
                PrimaryAction = "建立自动配对",
                SecondaryAction = "稍后",
                TriggerAppPath = _previousAppPath,
                TargetAppPath = _currentAppPath,
                CreatedAtUtc = nowUtc
            };
        }

        // 1: Reading assistance (sustained PDF / DOCX / textbook / PubMed / NotebookLM)
        if (CanSuggest(config, 1) &&
            config.WindowTitleEnabled &&
            _steadyTicks >= Math.Max(300, 750 - 150 * weights[1]) &&
            IsStudyReadingTitle(_currentTitle))
        {
            return new ProactiveOffer
            {
                KindIndex = 1,
                Kind = "reading_note",
                Title = "看这份资料有一会儿了，要帮你梳理重点或答疑吗？",
                Detail = _currentTitle.Length > 42 ? _currentTitle[..42] + "…" : _currentTitle,
                Reason = $"同一文档窗口已持续停留约 {_steadyTicks / 75} 分钟，按 Alt+Shift+S 可选文提问。",
                PrimaryAction = "开始整理",
                SecondaryAction = "稍后",
                CreatedAtUtc = nowUtc
            };
        }

        // 2: Rest reminder (~45 min continuous activity)
        if (CanSuggest(config, 2) &&
            _activeTicks >= Math.Max(1800, 3375 - 375 * weights[2]))
        {
            int mins = Math.Max(1, _activeTicks / 75);
            return new ProactiveOffer
            {
                KindIndex = 2,
                Kind = "rest_nudge",
                Title = $"已经连续专注约 {mins} 分钟了，要休息一下吗？",
                Detail = "我可以先静默 10 分钟，不打扰你。",
                Reason = $"本机连续活跃约 {mins} 分钟，未上传任何内容。",
                PrimaryAction = "好，静默 10 分钟",
                SecondaryAction = "继续专注",
                CreatedAtUtc = nowUtc
            };
        }

        return null;
    }

    /// <summary>
    /// Evaluates whether an App-Pair rule should fire for the current foreground app + PID.
    /// Fires when trigger stays active ~4 seconds (5 ticks) and target window is not already open.
    /// </summary>
    public AppPairRule? EvaluateAppPairs(
        IReadOnlyList<AppPairRule> rules,
        string foregroundExePath,
        uint foregroundPid,
        Func<string, bool> isTargetVisible)
    {
        if (string.IsNullOrWhiteSpace(foregroundExePath) || foregroundPid == 0) return null;

        foreach (var rule in rules)
        {
            if (rule.Paused || string.IsNullOrWhiteSpace(rule.TriggerPath) || string.IsNullOrWhiteSpace(rule.TargetPath))
                continue;

            _pairTrackers.TryGetValue(rule.Id, out var tracker);

            if (!foregroundExePath.Equals(rule.TriggerPath, StringComparison.OrdinalIgnoreCase))
            {
                tracker.Steps = 0;
                _pairTrackers[rule.Id] = tracker;
                continue;
            }

            if (foregroundPid == tracker.SeenPid) continue;

            if (tracker.CandidatePid != foregroundPid)
            {
                tracker.CandidatePid = foregroundPid;
                tracker.Steps = 0;
            }

            tracker.Steps++;
            if (tracker.Steps < 5)
            {
                _pairTrackers[rule.Id] = tracker;
                continue;
            }

            tracker.SeenPid = foregroundPid;
            tracker.Steps = 0;
            _pairTrackers[rule.Id] = tracker;

            if (isTargetVisible(rule.TargetPath))
            {
                rule.SkippedCount++;
                continue;
            }

            rule.LaunchedCount++;
            return rule;
        }

        return null;
    }

    /// <summary>
    /// Learns from user feedback on proactive offers:
    /// choice: "accept" | "later" | "decline" | "never" | "ignore"
    /// </summary>
    public void RecordFeedback(HelixConfig config, int kindIndex, string choice)
    {
        if (kindIndex is < 0 or > 2) return;
        if (config.OfferWeights is not { Length: 3 }) config.OfferWeights = [0, 0, 0];

        _quietTicks = choice == "later" ? 750 : 375;

        switch (choice)
        {
            case "accept":
                config.OfferWeights[kindIndex] = Compat.Clamp(config.OfferWeights[kindIndex] + 1, -2, 2);
                _cooldownTicks[kindIndex] = 2250;
                ResetCounterFor(kindIndex);
                break;
            case "later":
                _cooldownTicks[kindIndex] = 750; // ~10 min
                break;
            case "decline":
                config.OfferWeights[kindIndex] = Compat.Clamp(config.OfferWeights[kindIndex] - 1, -2, 2);
                _cooldownTicks[kindIndex] = 4500;
                ResetCounterFor(kindIndex);
                break;
            case "never":
                config.DisabledOfferMask |= (1 << kindIndex);
                _cooldownTicks[kindIndex] = 4500;
                ResetCounterFor(kindIndex);
                break;
            case "ignore":
            default:
                _cooldownTicks[kindIndex] = 1125;
                break;
        }
    }

    public void ResetFeedbackLearning(HelixConfig config)
    {
        config.DisabledOfferMask = 0;
        config.OfferWeights = [0, 0, 0];
        _quietTicks = 0;
        Array.Clear(_cooldownTicks, 0, _cooldownTicks.Length);
    }

    public static ProactiveOffer CreatePreviewOffer() => new()
    {
        KindIndex = 0,
        Kind = "app_pair",
        Title = "你刚才一直在查医学资料，需要我帮你梳理重点吗？",
        Detail = "预览模式 · 悬停可暂停倒计时，点击可直接展开对话",
        Reason = "这是主动询问的统一视觉预览，不会读取本机记录或改动偏好。",
        PrimaryAction = "展开聊聊",
        SecondaryAction = "稍后",
        IsPreview = true,
        CreatedAtUtc = DateTimeOffset.UtcNow
    };

    private bool CanSuggest(HelixConfig config, int kind) =>
        (config.DisabledOfferMask & (1 << kind)) == 0 && _cooldownTicks[kind] <= 0;

    private void ResetCounterFor(int kind)
    {
        if (kind == 0) _switchCount = 0;
        else if (kind == 1) _steadyTicks = 0;
        else if (kind == 2) _activeTicks = 0;
    }

    private static bool AlreadyPaired(IReadOnlyList<AppPairRule> rules, string a, string b) =>
        rules.Any(r =>
            (r.TriggerPath.Equals(a, StringComparison.OrdinalIgnoreCase) && r.TargetPath.Equals(b, StringComparison.OrdinalIgnoreCase)) ||
            (r.TriggerPath.Equals(b, StringComparison.OrdinalIgnoreCase) && r.TargetPath.Equals(a, StringComparison.OrdinalIgnoreCase)));

    private static bool IsStudyReadingTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return false;
        string[] cues = [".pdf", ".docx", "教材", "讲义", "论文", "PubMed", "NotebookLM", "医学", "解剖", "生理"];
        return cues.Any(c => title.ContainsIgnoreCase(c));
    }
}
