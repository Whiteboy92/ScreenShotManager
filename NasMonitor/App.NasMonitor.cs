using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using ScreenShotManager.NasMonitor.Services;
using ScreenShotManager.Shared.Helpers;
using ScreenShotManager.Shared.Services;

namespace ScreenShotManager;

/// <summary>
/// "NAS Monitor" feature: tray notifications when the NAS reports a problem (RAID, disk space,
/// containers, temperature) or stops answering. Off unless the health report address is set in Settings → NAS.
/// </summary>
public partial class App
{
    private void InitializeNasMonitorFeature()
    {
        if (appCancellationTokenSource == null
            || !Uri.TryCreate(settings.NasStatusUrl, UriKind.Absolute, out var url)
            || url.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        systemTrayService?.SetNasStatus(Color.Gray, "NAS: checking…", Array.Empty<string>());

        var monitor = new NasMonitorService(url);
        monitor.Changed += (added, cleared, current) =>
        {
            Dispatcher.BeginInvoke(new Action(() => ShowNasStatus(current)));

            if (added.Count > 0)
            {
                Notify("NAS problem", string.Join("\n", added), NotificationSeverity.Error);
            }
            else if (cleared.Count > 0)
            {
                Notify(current.Count == 0 ? "NAS OK again" : "NAS problem fixed",
                    "Fixed:\n" + string.Join("\n", cleared));
            }
        };

        _ = monitor.RunAsync(appCancellationTokenSource.Token)
            .ContinueWith(t => CaptureLog.Write($"[nas] monitor stopped: {t.Exception}"),
                System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
    }

    private void ShowNasStatus(IReadOnlyCollection<string> issues)
    {
        var (dot, label) = NasMonitorService.LevelOf(issues) switch
        {
            NasLevel.Ok => (Color.FromArgb(46, 160, 67), "NAS: OK"),
            NasLevel.Warning => (Color.FromArgb(230, 140, 0), $"NAS: {Problems(issues.Count)}"),
            _ => issues.Any(NasMonitorService.IsUnreachable)
                ? (Color.FromArgb(215, 58, 73), "NAS: unreachable")
                : (Color.FromArgb(215, 58, 73), $"NAS: {Problems(issues.Count)}"),
        };
        systemTrayService?.SetNasStatus(dot, label, issues);

        static string Problems(int n) => n == 1 ? "1 problem" : $"{n} problems";
    }
}
