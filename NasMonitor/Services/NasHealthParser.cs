using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ScreenShotManager.NasMonitor.Services;

/// <summary>
/// Turns the plain-text report written by the NAS "health" container into a list of problems.
/// One fact per line: "time &lt;unix&gt;", "raid &lt;md&gt; [UU_]", "disk &lt;mount&gt; &lt;percent&gt;",
/// "container &lt;name&gt; &lt;state&gt; &lt;status...&gt;", "temp &lt;millidegrees C&gt;". Unknown lines are ignored.
/// </summary>
public static class NasHealthParser
{
    public const int DiskFullPercent = 90;
    public const int HotMilliCelsius = 85_000;
    public static readonly TimeSpan MaxReportAge = TimeSpan.FromMinutes(5);

    /// <summary>Limits on what a misbehaving NAS can put in the tray menu and notifications.</summary>
    public const int MaxIssues = 20;
    public const int MaxIssueLength = 100;

    public static List<string> FindIssues(string report, DateTimeOffset now)
    {
        var issues = new List<string>();
        var sawTime = false;

        foreach (var rawLine in report.Split('\n'))
        {
            var parts = rawLine.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            switch (parts[0])
            {
                case "time" when long.TryParse(parts[1], out var unix):
                    sawTime = true;
                    var age = now - DateTimeOffset.FromUnixTimeSeconds(unix);
                    if (age > MaxReportAge)
                    {
                        issues.Add($"NAS health report is stale ({(int)age.TotalMinutes} min old)");
                    }
                    break;

                // mdstat member map: "_" marks a missing/failed disk, e.g. [UU_].
                case "raid" when parts.Length >= 3 && parts[2].StartsWith('[') && parts[2].Contains('_'):
                    issues.Add($"RAID {parts[1]} degraded {parts[2]}");
                    break;

                case "disk" when parts.Length >= 3 && int.TryParse(parts[2], out var percent) && percent >= DiskFullPercent:
                    issues.Add($"Disk {parts[1]} is {percent}% full");
                    break;

                case "container" when parts.Length >= 3:
                    var status = string.Join(' ', parts, 3, parts.Length - 3);
                    if (parts[2] != "running")
                    {
                        issues.Add($"Container {parts[1]} is {parts[2]}");
                    }
                    else if (status.Contains("(unhealthy)", StringComparison.Ordinal))
                    {
                        issues.Add($"Container {parts[1]} is unhealthy");
                    }
                    break;

                case "temp" when int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var milli) && milli >= HotMilliCelsius:
                    issues.Add($"NAS temperature {milli / 1000}°C");
                    break;
            }
        }

        if (!sawTime)
        {
            issues.Add("NAS health report is malformed");
        }

        return issues
            .Select(i => i.Length > MaxIssueLength ? i[..MaxIssueLength] + "…" : i)
            .Distinct()
            .Take(MaxIssues)
            .ToList();
    }
}
