using Helix.Core.Link;
using Helix.Core.Models;
using Helix.Core.Prime;

namespace Helix.Core.Pulse;

/// <summary>
/// Repeated Low-Risk Action Detector &amp; Cycle-Safe Automation Guard.
/// Observes real ordered app-launch transitions (A -> B within 45 seconds) across distinct episodes.
/// After sufficient evidence (>= 3 episodes), proposes explicit 3-choice authorization:
///   [以后自动] [仅这一次] [不用]
/// Never turns a single acceptance into permanent automation, and blocks A->B->A cycle loops.
/// </summary>
public sealed class RepetitionDetector
{
    private const int EpisodeWindowSeconds = 45;
    private const int EpisodeDedupMinutes = 3;
    private const int RequiredEvidenceCount = 3;

    private string _lastAppPath = "";
    private DateTimeOffset _lastSwitchUtc = DateTimeOffset.MinValue;
    private readonly Dictionary<string, List<DateTimeOffset>> _pairEpisodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _proposedAtUtc = new(StringComparer.OrdinalIgnoreCase);

    public void Reset()
    {
        _lastAppPath = "";
        _lastSwitchUtc = DateTimeOffset.MinValue;
        _pairEpisodes.Clear();
        _proposedAtUtc.Clear();
    }

    /// <summary>
    /// Checks whether adding Trigger -> Target would form a cycle (A->B->A or A->B->C->A)
    /// with existing active AppPairRules.
    /// </summary>
    public static bool WouldCreateCycle(IReadOnlyList<AppPairRule> rules, string triggerPath, string targetPath)
    {
        if (string.IsNullOrWhiteSpace(triggerPath) || string.IsNullOrWhiteSpace(targetPath))
            return true;
        if (triggerPath.Equals(targetPath, StringComparison.OrdinalIgnoreCase))
            return true;

        // BFS from targetPath following existing active rules to see if we can reach triggerPath
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        queue.Enqueue(targetPath);

        while (queue.Count > 0)
        {
            string cur = queue.Dequeue();
            if (!visited.Add(cur)) continue;
            if (cur.Equals(triggerPath, StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (var r in rules)
            {
                if (r.Paused) continue;
                if (r.TriggerPath.Equals(cur, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(r.TargetPath))
                    queue.Enqueue(r.TargetPath);
            }
        }
        return false;
    }

    /// <summary>
    /// Feeds a real foreground app observation. When a distinct ordered transition (A -> B within 45s)
    /// accumulates >= 3 separate episodes without being paired or cyclic, returns an explicit L3 offer.
    /// </summary>
    public PrimeDecision? ObserveAppTransition(
        HelixState state,
        string currentExePath,
        DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(currentExePath) || LinkCatalogService.IsSystemNoisePath(currentExePath))
            return null;

        string prev = _lastAppPath;
        var prevTime = _lastSwitchUtc;

        if (currentExePath.Equals(prev, StringComparison.OrdinalIgnoreCase))
            return null;

        _lastAppPath = currentExePath;
        _lastSwitchUtc = nowUtc;

        if (string.IsNullOrWhiteSpace(prev) || prevTime == DateTimeOffset.MinValue)
            return null;

        double gapSec = (nowUtc - prevTime).TotalSeconds;
        if (gapSec < 1 || gapSec > EpisodeWindowSeconds)
            return null;

        // Skip if already paired or would create an automation cycle
        if (state.PairRules.Any(r =>
                r.TriggerPath.Equals(prev, StringComparison.OrdinalIgnoreCase) &&
                r.TargetPath.Equals(currentExePath, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }
        if (WouldCreateCycle(state.PairRules, prev, currentExePath))
            return null;

        string key = $"{prev.ToLowerInvariant()}=>{currentExePath.ToLowerInvariant()}";
        if (!_pairEpisodes.TryGetValue(key, out var episodes))
        {
            episodes = new List<DateTimeOffset>();
            _pairEpisodes[key] = episodes;
        }

        // Prune episodes older than 7 days
        episodes.RemoveAll(t => (nowUtc - t).TotalDays > 7);

        // Deduplicate rapid back-and-forth within EpisodeDedupMinutes so one alt-tab burst = 1 episode
        if (episodes.Count > 0 && (nowUtc - episodes[^1]).TotalMinutes < EpisodeDedupMinutes)
            return null;

        episodes.Add(nowUtc);
        if (episodes.Count < RequiredEvidenceCount)
            return null;

        // Avoid repeating the same proposal too frequently
        if (_proposedAtUtc.TryGetValue(key, out var lastProp) && (nowUtc - lastProp).TotalHours < 6)
            return null;

        _proposedAtUtc[key] = nowUtc;

        string trigName = LinkCatalogService.CleanDisplayName(prev);
        string targName = LinkCatalogService.CleanDisplayName(currentExePath);

        return new PrimeDecision
        {
            Category = "app_pair",
            KindIndex = 0,
            Observations =
            [
                $"观察到 {episodes.Count} 次独立操作：打开 {trigName} 后 {Math.Round(gapSec)} 秒内打开 {targName}"
            ],
            InferredIntent = $"启动 {trigName} 时通常需要配合使用 {targName}",
            Confidence = Math.Min(0.95, 0.72 + episodes.Count * 0.06),
            Decision = "suggest",
            OutputType = "dynamic_card",
            Level = InteractionLevel.L3_ActionBubble,
            InterruptionCost = 0.25,
            ExpectedValue = 0.86,
            Message = $"以后打开 {trigName} 时，要顺便打开 {targName} 吗？",
            Detail = $"已观察到 {episodes.Count} 次相同顺序 · 仅点「以后自动」才会建立规则",
            Reason = $"在 {episodes.Count} 次独立时段中，打开 {trigName} 后均在 45 秒内打开了 {targName}。",
            MatterId = state.ActiveMatterId,
            TriggerAppPath = prev,
            TargetAppPath = currentExePath,
            Card = new DynamicCardSpec
            {
                CardType = "repetition_offer",
                Prompt = $"证据：{trigName} → {targName}（已发生 {episodes.Count} 次）"
            },
            Actions =
            [
                new AdaptiveActionItem { Label = "以后自动", Type = "auto_pair_always", TriggerPath = prev, TargetPath = currentExePath, Style = "primary" },
                new AdaptiveActionItem { Label = "仅这一次", Type = "auto_pair_once", TriggerPath = prev, TargetPath = currentExePath, Style = "secondary" },
                new AdaptiveActionItem { Label = "不用", Type = "decline", Style = "ghost" }
            ],
            CreatedAtUtc = nowUtc
        };
    }
}
