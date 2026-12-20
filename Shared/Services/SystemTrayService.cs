using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ScreenShotManager.Shared.Helpers;
using ScreenShotManager.Shared.Services.Interfaces;

namespace ScreenShotManager.Shared.Services;

/// <summary>
/// Service for managing system tray icon and interactions
/// </summary>
public class SystemTrayService : ISystemTrayService
{
    private const string DefaultTooltip = "ScreenShotManager - Screenshot Tool";

    private NotifyIcon? notifyIcon;
    private ToolStripMenuItem? pauseItem;
    private ToolStripMenuItem? nasItem;
    private ToolStripMenuItem? backupItem;
    private ToolStripSeparator? backupSeparator;

    public event EventHandler? OpenSettingsRequested;
    public event EventHandler? OpenSaveFolderRequested;
    public event EventHandler? ExitRequested;
    public event EventHandler<bool>? PauseToggled;
    public event EventHandler? TakeScreenshotRequested;
    public event EventHandler? PairPhoneRequested;

    public void Initialize()
    {
        notifyIcon = new NotifyIcon
        {
            Icon = IconHelper.CreateTrayIcon(),
            Visible = true,
            Text = DefaultTooltip,
        };

        var contextMenu = CreateContextMenu();
        notifyIcon.ContextMenuStrip = contextMenu;
        notifyIcon.DoubleClick += (_, _) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    private ContextMenuStrip CreateContextMenu()
    {
        var contextMenu = new ContextMenuStrip();
        
        contextMenu.Items.Add("📸 Take Screenshot", null, 
            (_, _) => TakeScreenshotRequested?.Invoke(this, EventArgs.Empty));
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Open Settings", null, 
            (_, _) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty));
        contextMenu.Items.Add("Open Save Folder", null, 
            (_, _) => OpenSaveFolderRequested?.Invoke(this, EventArgs.Empty));
        contextMenu.Items.Add("🎵 Pair Phone…", null,
            (_, _) => PairPhoneRequested?.Invoke(this, EventArgs.Empty));
        contextMenu.Items.Add(new ToolStripSeparator());
        
        pauseItem = CreatePauseMenuItem();
        contextMenu.Items.Add(pauseItem);
        
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Exit", null, 
            (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        return contextMenu;
    }

    private ToolStripMenuItem CreatePauseMenuItem()
    {
        var pauseItem = new ToolStripMenuItem("Pause Hotkey")
        {
            CheckOnClick = true,
        };
        pauseItem.CheckedChanged += (_, _) => 
            PauseToggled?.Invoke(this, pauseItem.Checked);
        return pauseItem;
    }

    public void ShowNotification(string title, string message, NotificationSeverity severity = NotificationSeverity.Info)
    {
        var icon = severity switch
        {
            NotificationSeverity.Error => ToolTipIcon.Error,
            NotificationSeverity.Warning => ToolTipIcon.Warning,
            _ => ToolTipIcon.Info,
        };

        // Errors/warnings linger longer so they aren't missed; info auto-dismisses quickly.
        var timeoutMs = severity == NotificationSeverity.Info ? 2000 : 5000;
        notifyIcon?.ShowBalloonTip(timeoutMs, title, message, icon);
    }

    public void SetStatus(string? status)
    {
        if (notifyIcon == null)
        {
            return;
        }

        var text = string.IsNullOrWhiteSpace(status) ? DefaultTooltip : status;

        // NotifyIcon.Text is capped at 63 chars on legacy shells; trim defensively.
        if (text.Length > 63)
        {
            text = string.Concat(text.AsSpan(0, 62), "…");
        }

        notifyIcon.Text = text;
    }

    public void SetNasStatus(Color dot, string label, IReadOnlyCollection<string> details)
    {
        var menu = notifyIcon?.ContextMenuStrip;
        if (menu == null)
        {
            return;
        }

        if (nasItem == null)
        {
            // Own group right above "Pause Hotkey"; only appears when the NAS monitor is on.
            nasItem = new ToolStripMenuItem();
            var index = menu.Items.IndexOf(pauseItem!);
            menu.Items.Insert(index, nasItem);
            menu.Items.Insert(index + 1, new ToolStripSeparator());
        }

        var oldImage = nasItem.Image;
        nasItem.Image = CreateDot(dot);
        oldImage?.Dispose();
        nasItem.Text = label;

        nasItem.DropDownItems.Clear();
        foreach (var detail in details)
        {
            nasItem.DropDownItems.Add(new ToolStripMenuItem(detail) { Enabled = false });
        }
    }

    public void SetNasBackupProgress(string? text)
    {
        var menu = notifyIcon?.ContextMenuStrip;
        if (menu == null)
        {
            return;
        }

        if (backupItem == null)
        {
            // Own group right above "Pause Hotkey", hidden while no backup runs.
            backupItem = new ToolStripMenuItem { Enabled = false };
            backupSeparator = new ToolStripSeparator();
            var index = menu.Items.IndexOf(pauseItem!);
            menu.Items.Insert(index, backupItem);
            menu.Items.Insert(index + 1, backupSeparator);
        }

        backupItem.Text = text ?? string.Empty;
        backupItem.Visible = text != null;
        backupSeparator!.Visible = text != null;
    }

    private static Bitmap CreateDot(Color color)
    {
        var bitmap = new Bitmap(16, 16);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, 3, 3, 10, 10);
        return bitmap;
    }

    public void Dispose()
    {
        if (notifyIcon != null)
        {
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            notifyIcon = null;
        }
        GC.SuppressFinalize(this);
    }
}

