using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;
using ScreenShotManager.Shared.Helpers;
using ScreenShotManager.Screenshot.Models;
using ScreenShotManager.Screenshot.Services.Interfaces;

namespace ScreenShotManager.Screenshot.Services;

/// <summary>
/// Service for managing application settings
/// </summary>
public class SettingsService : ISettingsService
{
    private const string StartupRegistryKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "ScreenShotManager";
    
    private static readonly string DefaultConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ScreenShotManager",
        "config.json"
    );

    private readonly string configPath;

    public SettingsService()
        : this(DefaultConfigPath)
    {
    }

    internal SettingsService(string configPath)
    {
        this.configPath = configPath;
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(configPath))
            {
                var json = File.ReadAllText(configPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch (Exception ex)
        {
            // Keep the unreadable file: the next save would otherwise overwrite it with defaults.
            CaptureLog.Write($"[settings] config.json unreadable, using defaults: {ex.Message}");
            try { File.Copy(configPath, configPath + ".bad", overwrite: true); } catch { }
        }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        try
        {
            FileHelper.EnsureDirectoryExists(configPath);

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
            };
            var json = JsonSerializer.Serialize(settings, options);
            // Write then swap, so a crash mid-save never leaves a half-written config behind.
            var temp = configPath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, configPath, overwrite: true);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to save settings: {ex.Message}", ex);
        }
    }

    public void SetStartupRegistry(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, true);
            if (key != null)
            {
                if (enable)
                {
                    var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
                    if (exePath != null)
                    {
                        key.SetValue(AppName, $"\"{exePath}\""); // quoted: the path may contain spaces
                    }
                }
                else
                {
                    key.DeleteValue(AppName, false);
                }
            }
        }
        catch (Exception ex)
        {
            throw new UnauthorizedAccessException($"Failed to update startup settings: {ex.Message}", ex);
        }
    }

    public void CleanupOldFiles(AppSettings settings)
    {
        if (settings.MaxAutoSaveHistory <= 0)
            return;

        // Only files this app named: the fixed start of the filename pattern ("Screenshot_" by default).
        // shortcut: a pattern that starts with a tag has no fixed start, so auto-clean then does nothing.
        var prefix = settings.FilenamePattern.Split('{')[0];
        if (prefix.Length == 0)
            return;

        try
        {
            var directory = new DirectoryInfo(settings.SaveFolder);
            if (!directory.Exists)
                return;

            var files = directory.GetFiles("*.*")
                .Where(f => FileHelper.IsImageFile(f.Extension)
                            && f.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.CreationTime)
                .ToList();

            var toDelete = files.Skip(settings.MaxAutoSaveHistory);
            if (settings.BacksUpScreenshotsToNas())
            {
                // Only delete what the last good NAS backup (started at this time) already copied.
                var backedUpBefore = settings.LastNasBackup ?? DateTime.MinValue;
                toDelete = toDelete.Where(f => f.CreationTime < backedUpBefore && f.LastWriteTime < backedUpBefore);
            }

            foreach (var file in toDelete)
            {
                FileHelper.TryDeleteFile(file.FullName);
            }
        }
        catch
        {

        }
    }
}

