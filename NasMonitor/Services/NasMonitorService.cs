using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ScreenShotManager.NasMonitor.Services;

/// <summary>
/// Polls the NAS health report (served by Tailscale, so it works from any network the PC's
/// Tailscale is on) and reports only changes: problems that appeared and problems that cleared.
/// </summary>
public sealed class NasMonitorService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

    /// <summary>Consecutive failed polls before "unreachable" is reported; rides out blips and PC sleep/wake.</summary>
    private const int FailuresBeforeUnreachable = 3;

    // The report is a few hundred bytes; refuse anything big instead of buffering it.
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 64 * 1024 };
    private readonly Uri statusUrl;
    private HashSet<string>? current;
    private int failures;

    /// <summary>
    /// (new problems, cleared problems, all current problems). Raised after the first check and
    /// then only when something changed. Background thread.
    /// </summary>
    public event Action<IReadOnlyList<string>, IReadOnlyList<string>, IReadOnlyCollection<string>>? Changed;

    public NasMonitorService(Uri statusUrl) => this.statusUrl = statusUrl;

    public async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            await PollOnceAsync(token);
            try { await Task.Delay(Interval, token); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task PollOnceAsync(CancellationToken token)
    {
        List<string> issues;
        try
        {
            var report = await http.GetStringAsync(statusUrl, token);
            failures = 0;
            issues = NasHealthParser.FindIssues(report, DateTimeOffset.UtcNow);
        }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            if (++failures < FailuresBeforeUnreachable)
            {
                return; // keep the last known state until the outage is confirmed
            }
            issues = new List<string> { $"NAS unreachable over Tailscale ({ex.GetBaseException().Message})" };
        }
        catch (OperationCanceledException)
        {
            return;
        }

        Apply(issues);
    }

    internal void Apply(IEnumerable<string> issues)
    {
        var first = current == null;
        var previous = current ?? new HashSet<string>();
        var next = issues.ToHashSet();
        // The unreachable text embeds the error message; treat any variant as the same issue.
        var added = next.Where(i => !previous.Contains(i) && !(IsUnreachable(i) && previous.Any(IsUnreachable))).ToList();
        var cleared = previous.Where(i => !next.Contains(i) && !(IsUnreachable(i) && next.Any(IsUnreachable))).ToList();
        current = next;

        if (first || added.Count > 0 || cleared.Count > 0)
        {
            Changed?.Invoke(added, cleared, next);
        }
    }

    /// <summary>Red: NAS down, RAID degraded or a container stopped. Orange: anything else.</summary>
    public static NasLevel LevelOf(IReadOnlyCollection<string> issues)
    {
        if (issues.Count == 0)
        {
            return NasLevel.Ok;
        }

        return issues.Any(i => IsUnreachable(i)
                               || i.StartsWith("RAID ", StringComparison.Ordinal)
                               || (i.StartsWith("Container ", StringComparison.Ordinal) && !i.EndsWith(" is unhealthy", StringComparison.Ordinal)))
            ? NasLevel.Error
            : NasLevel.Warning;
    }

    internal static bool IsUnreachable(string issue) => issue.StartsWith("NAS unreachable", StringComparison.Ordinal);
}

public enum NasLevel
{
    Ok,
    Warning,
    Error,
}
