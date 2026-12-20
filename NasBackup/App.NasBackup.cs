using System;
using System.Threading.Tasks;
using ScreenShotManager.NasBackup.Services;
using ScreenShotManager.Shared.Helpers;
using ScreenShotManager.Shared.Services;

namespace ScreenShotManager;

/// <summary>
/// "NAS Backup" feature: copies the chosen folders to a NAS share once a day. Off until a NAS
/// folder is set in Settings → NAS Backup.
/// </summary>
public partial class App
{
    private NasBackupService? nasBackup;
    private string? lastNasBackupError;

    private void InitializeNasBackupFeature()
    {
        if (appCancellationTokenSource == null || settingsService == null)
        {
            return;
        }

        // `settings` is replaced when the settings dialog reloads it, so always read the current one.
        nasBackup = new NasBackupService(() => settings, settingsService);
        nasBackup.Started += () => systemTrayService?.SetNasBackupProgress("↑ NAS backup: checking…");
        nasBackup.ProgressChanged += percent => systemTrayService?.SetNasBackupProgress($"↑ NAS backup: {percent}%");
        nasBackup.Finished += (error, copied) =>
        {
            systemTrayService?.SetNasBackupProgress(null);
            if (error == null)
            {
                Notify("NAS backup finished",
                    copied == 0 ? "Everything was already on the NAS." : $"Copied {copied} new or changed file(s) to the NAS.");
            }
            else if (error != lastNasBackupError)
            {
                // Retries every 15 min while the NAS is down: tell once per distinct problem.
                Notify("NAS backup failed", error, NotificationSeverity.Error);
            }
            lastNasBackupError = error;
        };

        // Started on the UI thread, so the loop's awaits come back to it.
        _ = nasBackup.RunAsync(appCancellationTokenSource.Token)
            .ContinueWith(t => CaptureLog.Write($"[nas-backup] stopped: {t.Exception}"),
                TaskContinuationOptions.OnlyOnFaulted);
    }
}
