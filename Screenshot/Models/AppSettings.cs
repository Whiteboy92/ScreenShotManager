using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScreenShotManager.Screenshot.Models;

/// <summary>
/// Application settings model
/// </summary>
public class AppSettings
{
    public string SaveFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        "Screenshots"
    );

    public string FileFormat { get; set; } = "PNG";
    public string FilenamePattern { get; set; } = "Screenshot_{date}_{time}";
    public bool DisableDimming { get; set; }
    public bool StartOnLogin { get; set; }

    /// <summary>Screenshots skip Windows clipboard history (Win+V) and cloud clipboard.</summary>
    public bool KeepScreenshotsOutOfClipboardHistory { get; set; }
    public int MaxAutoSaveHistory { get; set; } = 100;

    // Music Sync (LAN API the Android player pulls new songs from).
    public bool MusicSyncEnabled { get; set; }

    public string MusicFolder { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);

    public int MusicSyncPort { get; set; } = 47821;

    /// <summary>
    /// Legacy shared secret from before per-device pairing. Moved into the devices registry
    /// (as a hash) on start and cleared, so it no longer sits in config.json in plain text.
    /// </summary>
    public string MusicSyncToken { get; set; } = string.Empty;

    /// <summary>
    /// Where the phone app's settings/playlists backup is saved. Empty = a sibling of the music
    /// folder named "&lt;music folder&gt; Settings" (e.g. C:\Music → C:\Music Settings).
    /// </summary>
    public string MusicBackupFolder { get; set; } = string.Empty;

    /// <summary>
    /// NAS health report polled over Tailscale, e.g. https://&lt;nas&gt;.&lt;tailnet&gt;.ts.net:8443/status.txt.
    /// Personal value: set in Settings → NAS (stored in config.json), never committed.
    /// Empty = NAS monitor off. Read once at startup.
    /// </summary>
    public string NasStatusUrl { get; set; } = string.Empty;

    /// <summary>
    /// Folder on the NAS that backups are copied into, e.g. \\nas\Backup. Its login is kept by
    /// Windows (Credential Manager), never by this app. Empty = NAS backup off.
    /// </summary>
    public string NasBackupTarget { get; set; } = string.Empty;

    /// <summary>
    /// NAS folder name (inside <see cref="NasBackupTarget"/>) → local folder copied into it.
    /// Null = screenshots → "ScreenShots backup", Music Wave backup → "Music Wave backup".
    /// </summary>
    public Dictionary<string, string>? NasBackupFolders { get; set; }

    /// <summary>Start time of the last backup that finished without errors.</summary>
    public DateTime? LastNasBackup { get; set; }

    public Dictionary<string, string> GetNasBackupFolders() =>
        NasBackupFolders ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ScreenShots backup"] = SaveFolder,
            ["Music Wave backup"] = GetMusicBackupFolder(),
        };

    /// <summary>True when screenshots go to the NAS, so auto-clean must not delete ones not copied yet.</summary>
    public bool BacksUpScreenshotsToNas() =>
        !string.IsNullOrWhiteSpace(NasBackupTarget)
        && GetNasBackupFolders().Values.Any(f => string.Equals(
            Path.TrimEndingDirectorySeparator(f), Path.TrimEndingDirectorySeparator(SaveFolder), StringComparison.OrdinalIgnoreCase));

    public string GetMusicBackupFolder() =>
        string.IsNullOrWhiteSpace(MusicBackupFolder)
            ? MusicFolder.TrimEnd('\\', '/') + " Settings"
            : MusicBackupFolder;

    public string GetFileName()
    {
        var now = DateTime.Now;
        var name = FilenamePattern
            .Replace("{date}", now.ToString("yyyy-MM-dd"))
            .Replace("{time}", now.ToString("HH-mm-ss"))
            + "." + FileFormat.ToLower();
        // No \ / : etc.: the name must stay a file inside the save folder.
        return string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
    }
}

