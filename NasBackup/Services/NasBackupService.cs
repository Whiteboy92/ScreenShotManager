using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using ScreenShotManager.Screenshot.Models;
using ScreenShotManager.Screenshot.Services.Interfaces;
using ScreenShotManager.Shared.Helpers;

namespace ScreenShotManager.NasBackup.Services;

/// <summary>
/// Copies the chosen folders to the NAS once a day at a random hour, with robocopy. Only adds and
/// updates files: a file deleted on the PC (e.g. by auto-clean) stays on the NAS.
/// Runs on the UI thread (it reads and saves the shared settings); only the copying is off it.
/// </summary>
public sealed class NasBackupService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

    private readonly Func<AppSettings> settings;
    private readonly ISettingsService settingsService;
    private bool busy;

    /// <summary>Raised after every backup: null on success, otherwise what went wrong.</summary>
    public event Action<string?>? Finished;

    public NasBackupService(Func<AppSettings> settings, ISettingsService settingsService)
    {
        this.settings = settings;
        this.settingsService = settingsService;
    }

    public async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var s = settings();
            if (!string.IsNullOrWhiteSpace(s.NasBackupTarget) && NasBackupSchedule.IsDue(DateTime.Now, s.LastNasBackup))
            {
                await BackUpNowAsync();
            }

            try { await Task.Delay(CheckInterval, token); }
            catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>Call on the UI thread. Returns null on success, otherwise what went wrong.</summary>
    public async Task<string?> BackUpNowAsync()
    {
        if (busy)
        {
            return "A backup is already running.";
        }

        busy = true;
        string? error;
        try
        {
            var s = settings();
            var started = DateTime.Now;
            var target = s.NasBackupTarget;
            var folders = s.GetNasBackupFolders();
            error = IsTailscalePath(target)
                ? await Task.Run(() => CopyAll(target, folders))
                : NotTailscaleMessage;
            if (error == null)
            {
                s.LastNasBackup = started;
                settingsService.Save(s);
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        finally
        {
            busy = false;
        }

        CaptureLog.Write($"[nas-backup] {error ?? "ok"}");
        Finished?.Invoke(error);
        return error;
    }

    /// <param name="folders">NAS folder name → local folder.</param>
    public const string NotTailscaleMessage =
        "Use the NAS's Tailscale address (\\\\<name>.<tailnet>.ts.net\\... or \\\\100.x.x.x\\...).";

    /// <summary>
    /// True for \\&lt;host&gt;.ts.net\... or \\100.64-127.x.x\... (Tailscale). Windows sends a login
    /// attempt to whatever answers the path; Tailscale only reaches your own devices, while a LAN
    /// address or short name could be answered by a stranger's device on café or hotel Wi-Fi.
    /// </summary>
    public static bool IsTailscalePath(string path)
    {
        if (!path.StartsWith(@"\\", StringComparison.Ordinal)
            || !Uri.TryCreate(path, UriKind.Absolute, out var uri) || !uri.IsUnc)
        {
            return false;
        }

        if (IPAddress.TryParse(uri.Host, out var ip))
        {
            var b = ip.GetAddressBytes();
            return b.Length == 4 && b[0] == 100 && (b[1] & 0xC0) == 64; // 100.64.0.0/10
        }

        return uri.Host.EndsWith(".ts.net", StringComparison.OrdinalIgnoreCase);
    }

    internal static string? CopyAll(string target, IReadOnlyDictionary<string, string> folders)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return "No NAS folder is set.";
        }

        if (!Directory.Exists(target))
        {
            return $"Can't open {target}. Is the NAS on, and is its login saved in Windows?";
        }

        foreach (var (nasName, folder) in folders)
        {
            // A plain folder name only: "..", "C:\x" or "a\b" would land outside the NAS folder.
            if (string.IsNullOrWhiteSpace(nasName) || nasName.Trim('.').Length == 0
                || nasName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                return $"\"{nasName}\" isn't a valid NAS folder name.";
            }

            var source = Path.TrimEndingDirectorySeparator(folder);
            if (!Directory.Exists(source))
            {
                continue; // e.g. Music Wave hasn't saved a backup yet
            }

            var dest = Path.Combine(target, nasName);
            var code = Robocopy(source, Path.TrimEndingDirectorySeparator(dest));
            if (code >= 8) // robocopy: 0-7 = success (copied / nothing to do), 8+ = some files failed
            {
                return $"Backing up {source} failed (robocopy code {code}, details in the app log).";
            }
        }

        return null;
    }

    private static int Robocopy(string source, string dest)
    {
        var info = new ProcessStartInfo("robocopy")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        // /E subfolders, no /PURGE so nothing is ever deleted on the NAS; /XJ skips junction loops;
        // /FFT tolerates the NAS's coarser timestamps so unchanged files aren't recopied.
        foreach (var arg in new[] { source, dest, "/E", "/XJ", "/FFT", "/R:2", "/W:5", "/NP", "/NFL", "/NDL", "/NJH" })
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException("Couldn't start robocopy.");
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode >= 8)
        {
            CaptureLog.Write($"[nas-backup] robocopy {source} -> {dest} exit {process.ExitCode}\n{output}");
        }

        return process.ExitCode;
    }
}

public static class NasBackupSchedule
{
    /// <summary>The hour a backup is due on <paramref name="day"/>: random, but the same all day.</summary>
    public static int DueHour(DateTime day) => new Random(DateOnly.FromDateTime(day).DayNumber).Next(24);

    public static bool IsDue(DateTime now, DateTime? lastSuccess)
    {
        // Never backed up, or a whole day was missed (PC off at the due hour): go now.
        if (lastSuccess == null || lastSuccess.Value.Date < now.Date.AddDays(-1))
        {
            return true;
        }

        return lastSuccess.Value.Date < now.Date && now.Hour >= DueHour(now);
    }
}
