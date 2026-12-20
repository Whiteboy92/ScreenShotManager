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

    /// <summary>Raised on the UI thread when a backup starts.</summary>
    public event Action? Started;

    /// <summary>Raised on the UI thread with 0-100 while a backup copies.</summary>
    public event Action<int>? ProgressChanged;

    /// <summary>Raised after every backup: (null on success, otherwise what went wrong; files copied).</summary>
    public event Action<string?, int>? Finished;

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

    /// <summary>
    /// Call on the UI thread. <paramref name="progress"/> gets 0-100 as files are copied.
    /// Returns null on success, otherwise what went wrong, plus how many files were copied.
    /// </summary>
    public async Task<(string? Error, int Copied)> BackUpNowAsync(IProgress<int>? progress = null)
    {
        if (busy)
        {
            return ("A backup is already running.", 0);
        }

        busy = true;
        Started?.Invoke();
        string? error;
        var copied = 0;
        try
        {
            var s = settings();
            var started = DateTime.Now;
            var target = s.NasBackupTarget;
            var folders = s.GetNasBackupFolders();
            // Progress<T> made here posts its reports back to the UI thread.
            var report = new Progress<int>(p =>
            {
                progress?.Report(p);
                ProgressChanged?.Invoke(p);
            });
            if (IsTailscalePath(target))
            {
                (error, copied) = await Task.Run(() =>
                {
                    var e = CopyAll(target, folders, report, out var n);
                    return (e, n);
                });
            }
            else
            {
                error = NotTailscaleMessage;
            }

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

        CaptureLog.Write($"[nas-backup] {error ?? $"ok, {copied} file(s) copied"}");
        Finished?.Invoke(error, copied);
        return (error, copied);
    }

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

    internal static string? CopyAll(string target, IReadOnlyDictionary<string, string> folders) =>
        CopyAll(target, folders, null, out _);

    /// <param name="folders">NAS folder name → local folder.</param>
    /// <param name="progress">0-100: files copied out of the files a list-only pass found to copy.</param>
    internal static string? CopyAll(string target, IReadOnlyDictionary<string, string> folders, IProgress<int>? progress, out int copied)
    {
        copied = 0;
        if (string.IsNullOrWhiteSpace(target))
        {
            return "No NAS folder is set.";
        }

        if (!Directory.Exists(target))
        {
            return $"Can't open {target}. Is the NAS on, and is its login saved in Windows?";
        }

        var jobs = new List<(string Source, string Dest)>();
        foreach (var (nasName, folder) in folders)
        {
            // A plain folder name only: "..", "C:\x" or "a\b" would land outside the NAS folder.
            if (string.IsNullOrWhiteSpace(nasName) || nasName.Trim('.').Length == 0
                || nasName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                return $"\"{nasName}\" isn't a valid NAS folder name.";
            }

            var source = Path.TrimEndingDirectorySeparator(folder);
            if (Directory.Exists(source)) // e.g. Music Wave may not have saved a backup yet
            {
                jobs.Add((source, Path.TrimEndingDirectorySeparator(Path.Combine(target, nasName))));
            }
        }

        // Pass 1 lists what would be copied (compares file details only), so progress can be a %.
        var total = 0;
        foreach (var (source, dest) in jobs)
        {
            var code = Robocopy(source, dest, listOnly: true, _ => total++);
            if (code >= 8)
            {
                return $"Checking {source} failed (robocopy code {code}, details in the app log).";
            }
        }

        progress?.Report(0);
        var done = 0;
        foreach (var (source, dest) in jobs)
        {
            var code = Robocopy(source, dest, listOnly: false, _ =>
            {
                done++;
                // Files changed since pass 1 can push done past total: never report over 99 until finished.
                progress?.Report(total == 0 ? 99 : Math.Min(99, done * 100 / total));
            });
            if (code >= 8) // robocopy: 0-7 = success (copied / nothing to do), 8+ = some files failed
            {
                copied = done;
                return $"Backing up {source} failed (robocopy code {code}, details in the app log).";
            }
        }

        copied = done;
        progress?.Report(100);
        return null;
    }

    /// <summary>Runs robocopy and calls <paramref name="onFile"/> for each file it copies (or would copy).</summary>
    private static int Robocopy(string source, string dest, bool listOnly, Action<string> onFile)
    {
        var info = new ProcessStartInfo("robocopy")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        // /E subfolders, no /PURGE so nothing is ever deleted on the NAS; /XJ skips junction loops;
        // /FFT tolerates the NAS's coarser timestamps so unchanged files aren't recopied.
        // Output: one line per copied file (/NDL /NJH /NJS hide the rest, /XX hides NAS-only files).
        var args = new List<string> { source, dest, "/E", "/XJ", "/FFT", "/R:2", "/W:5", "/NP", "/NDL", "/NJH", "/NJS", "/XX" };
        if (listOnly)
        {
            args.Add("/L");
        }

        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException("Couldn't start robocopy.");
        var output = new System.Text.StringBuilder();
        while (process.StandardOutput.ReadLine() is { } line)
        {
            output.AppendLine(line);
            // shortcut: file lines are told apart by their tab and the absence of "ERROR" (robocopy's
            // labels are translated on non-English Windows); a miscount only skews the %, not the copy.
            if (line.Contains('\t') && !line.Contains("ERROR", StringComparison.Ordinal))
            {
                onFile(line);
            }
        }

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
