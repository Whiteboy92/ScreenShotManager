using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ScreenShotManager.NasBackup.Services;
using ScreenShotManager.Screenshot.Models;
using ScreenShotManager.Screenshot.Services;

namespace ScreenShotManager.Tests.NasBackup;

public class NasBackupTests
{
    private static readonly DateTime Today = new(2026, 12, 20);

    [Fact]
    public void Due_when_never_backed_up_or_a_day_was_missed()
    {
        Assert.True(NasBackupSchedule.IsDue(Today.AddHours(1), null));
        Assert.True(NasBackupSchedule.IsDue(Today.AddHours(0), Today.AddDays(-2).AddHours(12)));
    }

    [Fact]
    public void Not_due_twice_the_same_day()
    {
        Assert.False(NasBackupSchedule.IsDue(Today.AddHours(23), Today.AddHours(1)));
    }

    [Fact]
    public void After_yesterdays_backup_due_from_todays_random_hour()
    {
        var hour = NasBackupSchedule.DueHour(Today);
        Assert.InRange(hour, 0, 23);
        Assert.Equal(hour, NasBackupSchedule.DueHour(Today.AddHours(15))); // stable all day
        var yesterday = Today.AddDays(-1).AddHours(10);
        Assert.True(NasBackupSchedule.IsDue(Today.AddHours(hour), yesterday));
        if (hour > 0)
        {
            Assert.False(NasBackupSchedule.IsDue(Today.AddHours(hour).AddMinutes(-1), yesterday));
        }
    }

    [Fact]
    public void Default_folders_are_screenshots_and_music_wave_backup()
    {
        var s = new AppSettings { SaveFolder = @"C:\Shots", MusicFolder = @"C:\Music" };
        var folders = s.GetNasBackupFolders();
        Assert.Equal(@"C:\Shots", folders["ScreenShots backup"]);
        Assert.Equal(@"C:\Music Settings", folders["music wave BACKUP"]); // NAS names ignore case, like SMB
        Assert.False(s.BacksUpScreenshotsToNas()); // no target yet
        s.NasBackupTarget = @"\\nas\Backup";
        Assert.True(s.BacksUpScreenshotsToNas());
        s.NasBackupFolders = new() { ["Music Wave backup"] = @"C:\Music Settings" };
        Assert.False(s.BacksUpScreenshotsToNas());
    }

    [Fact]
    public void CopyAll_copies_subfolders_and_never_deletes_on_the_target()
    {
        var root = Path.Combine(Path.GetTempPath(), "ssm-nas-" + Guid.NewGuid().ToString("N"));
        var shots = Path.Combine(root, "Screenshots");
        var nas = Path.Combine(root, "nas");
        Directory.CreateDirectory(Path.Combine(shots, "sub"));
        Directory.CreateDirectory(nas);
        try
        {
            File.WriteAllText(Path.Combine(shots, "a.png"), "a");
            File.WriteAllText(Path.Combine(shots, "sub", "b.png"), "b");

            var folders = new Dictionary<string, string>
            {
                ["ScreenShots backup"] = shots + "\\",
                ["Missing"] = Path.Combine(root, "missing"),
            };
            Assert.Null(NasBackupService.CopyAll(nas, folders));
            File.Delete(Path.Combine(shots, "a.png"));
            Assert.Null(NasBackupService.CopyAll(nas, folders));

            Assert.True(File.Exists(Path.Combine(nas, "ScreenShots backup", "a.png")));
            Assert.True(File.Exists(Path.Combine(nas, "ScreenShots backup", "sub", "b.png")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void CopyAll_reports_unreachable_target()
    {
        Assert.NotNull(NasBackupService.CopyAll(Path.Combine(Path.GetTempPath(), "no-such-" + Guid.NewGuid()), new Dictionary<string, string>()));
    }

    [Fact]
    public void Cleanup_keeps_screenshots_not_yet_on_the_nas()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ssm-clean-nas-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var backup = DateTime.Now.AddHours(-1);
            for (var i = 0; i < 4; i++)
            {
                var path = Path.Combine(dir, $"Screenshot_{i}.png");
                File.WriteAllText(path, "x");
                // shot_0, shot_1 were made before the last backup; shot_2, shot_3 after it.
                var t = i < 2 ? backup.AddMinutes(-10 + i) : backup.AddMinutes(10 + i);
                File.SetCreationTime(path, t);
                File.SetLastWriteTime(path, t);
            }

            new SettingsService().CleanupOldFiles(new AppSettings
            {
                SaveFolder = dir,
                MaxAutoSaveHistory = 1,
                NasBackupTarget = @"\\nas\Backup",
                LastNasBackup = backup,
            });

            // Limit 1 would keep only shot_3, but shot_2 isn't on the NAS yet.
            Assert.Equal(new[] { "Screenshot_2.png", "Screenshot_3.png" },
                Array.ConvertAll(Directory.GetFiles(dir), Path.GetFileName));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData(@"\\nas-1.tail1234.ts.net\personal_folder", true)]
    [InlineData(@"\\100.101.102.103\personal_folder", true)]
    [InlineData(@"\\100.127.255.255\x", true)]
    [InlineData(@"\\100.128.0.1\x", false)]      // just outside 100.64.0.0/10
    [InlineData(@"\\192.168.1.20\personal_folder", false)]
    [InlineData(@"\\nas\personal_folder", false)] // short names can be answered by any device on the LAN
    [InlineData(@"\\evil.ts.net.example.com\x", false)]
    [InlineData(@"C:\Backup", false)]
    [InlineData("", false)]
    public void Only_tailscale_paths_are_accepted(string path, bool expected)
    {
        Assert.Equal(expected, NasBackupService.IsTailscalePath(path));
    }

    [Fact]
    public void Cleanup_only_deletes_files_named_by_the_app()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ssm-clean-prefix-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "holiday.jpg"), "x");
            File.WriteAllText(Path.Combine(dir, "Screenshot_1.png"), "x");
            File.WriteAllText(Path.Combine(dir, "Screenshot_2.png"), "x");
            File.SetCreationTime(Path.Combine(dir, "Screenshot_1.png"), DateTime.Now.AddMinutes(-5));

            new SettingsService().CleanupOldFiles(new AppSettings { SaveFolder = dir, MaxAutoSaveHistory = 1 });
            Assert.Equal(new[] { "holiday.jpg", "Screenshot_2.png" },
                Array.ConvertAll(Directory.GetFiles(dir), Path.GetFileName));

            // A pattern with no fixed start can't tell the app's files apart: delete nothing.
            new SettingsService().CleanupOldFiles(new AppSettings { SaveFolder = dir, MaxAutoSaveHistory = 1, FilenamePattern = "{date}_{time}" });
            Assert.Equal(2, Directory.GetFiles(dir).Length);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private sealed class ListProgress : IProgress<int>
    {
        public List<int> Values { get; } = new();
        public void Report(int value) => Values.Add(value);
    }

    [Fact]
    public void CopyAll_reports_percent_and_counts_copied_files()
    {
        var root = Path.Combine(Path.GetTempPath(), "ssm-nas-progress-" + Guid.NewGuid().ToString("N"));
        var shots = Path.Combine(root, "shots");
        var nas = Path.Combine(root, "nas");
        Directory.CreateDirectory(Path.Combine(shots, "sub"));
        Directory.CreateDirectory(nas);
        try
        {
            for (var i = 0; i < 4; i++)
            {
                File.WriteAllText(Path.Combine(shots, i < 3 ? "" : "sub", $"Screenshot_{i}.png"), "x");
            }
            var folders = new Dictionary<string, string> { ["ScreenShots backup"] = shots };

            var progress = new ListProgress();
            Assert.Null(NasBackupService.CopyAll(nas, folders, progress, out var copied));
            Assert.Equal(4, copied);
            Assert.Equal(0, progress.Values[0]);
            Assert.Equal(100, progress.Values[^1]);
            Assert.Equal(progress.Values.OrderBy(v => v), progress.Values); // never goes backwards

            // Nothing changed: nothing copied the second time.
            Assert.Null(NasBackupService.CopyAll(nas, folders, null, out var again));
            Assert.Equal(0, again);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
