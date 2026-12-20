using System;

namespace ScreenShotManager.Shared.Services.Interfaces;

/// <summary>
/// Interface for system tray management
/// </summary>
public interface ISystemTrayService : IDisposable
{
    event EventHandler? OpenSettingsRequested;
    event EventHandler? OpenSaveFolderRequested;
    event EventHandler? ExitRequested;
    event EventHandler<bool>? PauseToggled;
    event EventHandler? TakeScreenshotRequested;
    event EventHandler? PairPhoneRequested;
    
    void Initialize();
    void ShowNotification(string title, string message, NotificationSeverity severity = NotificationSeverity.Info);

    /// <summary>
    /// Sets the tray icon hover tooltip. Pass null/empty to restore the default text.
    /// Used to surface live downscale progress. Must be called on the UI thread.
    /// </summary>
    void SetStatus(string? status);

    /// <summary>
    /// Shows (first call) and updates the NAS status row: a colored dot, a label, and the
    /// current problems as its submenu. Must be called on the UI thread.
    /// </summary>
    void SetNasStatus(System.Drawing.Color dot, string label, System.Collections.Generic.IReadOnlyCollection<string> details);

    /// <summary>
    /// Shows a "NAS backup: 42%" row while a backup runs; null hides it. Must be called on the UI thread.
    /// </summary>
    void SetNasBackupProgress(string? text);
}

