using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using Helix.Core.Storage;

namespace Helix.Desktop.Services;

public sealed record StartupMilestone(string Name, double ElapsedMs, string? Detail = null);

/// <summary>
/// High-resolution startup timeline recorder for diagnosing and verifying zero-flicker launch.
/// Writes sanitized timing entries (zero PII, zero clipboard/memory data) to local diagnostics log.
/// </summary>
public static class StartupTracer
{
    private static readonly Stopwatch Watch = Stopwatch.StartNew();
    private static readonly object Sync = new();
    private static readonly List<StartupMilestone> Milestones = new();
    private static readonly string SessionId = Guid.NewGuid().ToString("N")[..10];
    private static bool _flushed;

    public static void Mark(string name, string? detail = null)
    {
        lock (Sync)
        {
            Milestones.Add(new StartupMilestone(name, Math.Round(Watch.Elapsed.TotalMilliseconds, 2), detail));
        }
    }

    public static IReadOnlyList<StartupMilestone> GetSnapshot()
    {
        lock (Sync)
        {
            return Milestones.ToList();
        }
    }

    public static void FlushToDisk(string dataDir, bool force = false)
    {
        List<StartupMilestone> copy;
        lock (Sync)
        {
            if (_flushed && !force) return;
            _flushed = true;
            copy = Milestones.ToList();
        }

        try
        {
            string logDir = Path.Combine(dataDir, "logs");
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, "startup-trace.jsonl");
            var entry = new
            {
                sessionId = SessionId,
                recordedAtUtc = DateTimeOffset.UtcNow,
                totalMs = copy.Count > 0 ? copy[^1].ElapsedMs : Math.Round(Watch.Elapsed.TotalMilliseconds, 2),
                milestones = copy
            };
            string line = JsonSerializer.Serialize(entry, HelixStore.JsonOptions) + Environment.NewLine;
            File.AppendAllText(logPath, line, Encoding.UTF8);
        }
        catch
        {
            // Diagnostics must never impact startup reliability
        }
    }
}
