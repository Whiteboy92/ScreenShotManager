using System;
using System.Collections.Generic;
using ScreenShotManager.NasMonitor.Services;

namespace ScreenShotManager.Tests.NasMonitor;

public sealed class NasMonitorTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    [Fact]
    public void Healthy_report_has_no_issues()
    {
        var report = """
            time 1799999990
            raid md0 [UUU]
            raid md1 [UUU]
            disk /volume1 42
            container immich_server running Up 2 hours (healthy)
            container tailscale running Up 3 hours
            temp 48000
            """;

        Assert.Empty(NasHealthParser.FindIssues(report, Now));
    }

    [Fact]
    public void Each_problem_is_reported()
    {
        var report = "time 1799999990\nraid md1 [UU_]\ndisk /volume1 93\n"
                     + "container immich_redis exited Exited (1) 5 minutes ago\n"
                     + "container immich_server running Up 1 hour (unhealthy)\ntemp 91000\r\n";

        Assert.Equal(new[]
        {
            "RAID md1 degraded [UU_]",
            "Disk /volume1 is 93% full",
            "Container immich_redis is exited",
            "Container immich_server is unhealthy",
            "NAS temperature 91°C",
        }, NasHealthParser.FindIssues(report, Now));
    }

    [Fact]
    public void Stale_or_missing_timestamp_is_an_issue()
    {
        Assert.Equal(new[] { "NAS health report is stale (10 min old)" },
            NasHealthParser.FindIssues("time 1799999400\n", Now));
        Assert.Equal(new[] { "NAS health report is malformed" },
            NasHealthParser.FindIssues("<html>404</html>", Now));
    }

    [Fact]
    public void Monitor_reports_only_changes_and_treats_unreachable_variants_as_one()
    {
        var monitor = new NasMonitorService(new Uri("https://nas.example/status.txt"));
        var events = new List<(string Added, string Cleared)>();
        monitor.Changed += (a, c, _) => events.Add((string.Join("|", a), string.Join("|", c)));

        monitor.Apply(Array.Empty<string>()); // first check always reports, so the tray row leaves "checking"
        monitor.Apply(new[] { "Disk /volume1 is 91% full" });
        monitor.Apply(new[] { "Disk /volume1 is 91% full" });
        monitor.Apply(new[] { "NAS unreachable over Tailscale (timeout)" });
        monitor.Apply(new[] { "NAS unreachable over Tailscale (refused)" });
        monitor.Apply(Array.Empty<string>());

        Assert.Equal(new[]
        {
            ("", ""),
            ("Disk /volume1 is 91% full", ""),
            ("NAS unreachable over Tailscale (timeout)", "Disk /volume1 is 91% full"),
            ("", "NAS unreachable over Tailscale (refused)"),
        }, events);
    }

    [Theory]
    [InlineData(NasLevel.Ok)]
    [InlineData(NasLevel.Warning, "Disk /volume1 is 93% full", "Container immich_server is unhealthy")]
    [InlineData(NasLevel.Error, "Disk /volume1 is 93% full", "Container immich_redis is exited")]
    [InlineData(NasLevel.Error, "RAID md1 degraded [UU_]")]
    [InlineData(NasLevel.Error, "NAS unreachable over Tailscale (timeout)")]
    public void Level_is_red_for_outages_and_orange_for_warnings(NasLevel expected, params string[] issues)
    {
        Assert.Equal(expected, NasMonitorService.LevelOf(issues));
    }
}
