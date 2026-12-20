using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using ScreenShotManager.NasBackup.Services;
using ScreenShotManager.NasMonitor.Services;
using ScreenShotManager.Screenshot.Models;
using ScreenShotManager.Shared.Helpers;

namespace ScreenShotManager.Tests.Shared;

public class LowFixesTests
{
    // gyan.dev essentials build 2026-05-28-git-7b46c6a2a3. Update these (and the README) only when
    // deliberately replacing the binaries with ones downloaded from the official source.
    [Theory]
    [InlineData("ffmpeg.exe", "c698cd5687dfed2cc4c78fe28229d5e90493dbb73a5c738f67c63f638b19bcc6")]
    [InlineData("ffprobe.exe", "5e1831ca917702e40ae97a8d3a35d0decea931934f127ea1dc81869dc6fc7448")]
    public void Bundled_ffmpeg_binaries_match_pinned_checksums(string exe, string sha256)
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Tools", exe));
        Assert.Equal(sha256, Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant());
    }

    [Fact]
    public void GetFreePath_never_returns_an_existing_file()
    {
        var dir = Directory.CreateTempSubdirectory("ssm-free-").FullName;
        try
        {
            var path = Path.Combine(dir, "Screenshot_x.png");
            Assert.Equal(path, FileHelper.GetFreePath(path));
            File.WriteAllText(path, "x");
            File.WriteAllText(Path.Combine(dir, "Screenshot_x_1.png"), "x");
            Assert.Equal(Path.Combine(dir, "Screenshot_x_2.png"), FileHelper.GetFreePath(path));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void GetFileName_cannot_leave_the_save_folder()
    {
        var name = new AppSettings { FilenamePattern = @"..\..\C:x/{date}", FileFormat = "PNG" }.GetFileName();
        Assert.Equal(name, Path.GetFileName(name));
        Assert.StartsWith(".._.._C_x_", name);
    }

    [Fact]
    public void Health_report_problems_are_capped_and_shortened()
    {
        var now = DateTimeOffset.UtcNow;
        var report = $"time {now.ToUnixTimeSeconds()}\n"
            + string.Join("\n", Enumerable.Range(0, 500).Select(i => $"disk /d{i}{new string('x', 300)} 99"));
        var issues = NasHealthParser.FindIssues(report, now);
        Assert.Equal(NasHealthParser.MaxIssues, issues.Count);
        Assert.All(issues, i => Assert.True(i.Length <= NasHealthParser.MaxIssueLength + 1));
    }

    [Theory]
    [InlineData("..")]
    [InlineData(@"..\x")]
    [InlineData(@"C:\x")]
    [InlineData("a/b")]
    [InlineData(" ")]
    public void Backup_refuses_nas_folder_names_that_are_paths(string nasName)
    {
        var target = Directory.CreateTempSubdirectory("ssm-nasname-").FullName;
        try
        {
            var error = NasBackupService.CopyAll(target, new Dictionary<string, string> { [nasName] = target });
            Assert.Contains("isn't a valid NAS folder name", error);
        }
        finally
        {
            Directory.Delete(target, true);
        }
    }
}
