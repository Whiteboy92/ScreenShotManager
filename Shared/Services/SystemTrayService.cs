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
        var contextMenu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ImageScalingSize = new Size(20, 20),
            ShowImageMargin = true,
        };

        contextMenu.Items.Add("Take Screenshot", IconHelper.LoadMenuImage("camera"),
            (_, _) => TakeScreenshotRequested?.Invoke(this, EventArgs.Empty));
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Open Settings", IconHelper.LoadMenuImage("gear"),
            (_, _) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty));
        contextMenu.Items.Add("Open Save Folder", IconHelper.LoadMenuImage("folder"),
            (_, _) => OpenSaveFolderRequested?.Invoke(this, EventArgs.Empty));
        contextMenu.Items.Add("Pair Phone…", IconHelper.LoadMenuImage("phone"),
            (_, _) => PairPhoneRequested?.Invoke(this, EventArgs.Empty));
        contextMenu.Items.Add(new ToolStripSeparator());

        pauseItem = CreatePauseMenuItem();
        contextMenu.Items.Add(pauseItem);

        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("Exit", IconHelper.LoadMenuImage("power"),
            (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        return contextMenu;
    }

    private ToolStripMenuItem CreatePauseMenuItem()
    {
        var pauseItem = new ToolStripMenuItem("Pause Hotkey", IconHelper.LoadMenuImage("pause"))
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

    /// <summary>Dark tray menu matching the app's WPF theme tokens (App.xaml).</summary>
    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly Color Text = Color.FromArgb(0xE4, 0xE4, 0xE7);
        private static readonly Color TextDisabled = Color.FromArgb(0xA1, 0xA1, 0xAA);

        public DarkMenuRenderer() : base(new DarkColors()) => RoundedEdges = false;

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Text : TextDisabled;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Text;
            base.OnRenderArrow(e);
        }
    }

    private sealed class DarkColors : ProfessionalColorTable
    {
        private static readonly Color Surface = Color.FromArgb(0x24, 0x24, 0x24);
        private static readonly Color Hover = Color.FromArgb(0x2E, 0x2E, 0x2E);
        private static readonly Color Stroke = Color.FromArgb(0x3A, 0x3A, 0x3A);
        private static readonly Color Accent = Color.FromArgb(0x3B, 0x82, 0xF6);

        public override Color ToolStripDropDownBackground => Surface;
        public override Color ImageMarginGradientBegin => Surface;
        public override Color ImageMarginGradientMiddle => Surface;
        public override Color ImageMarginGradientEnd => Surface;
        public override Color MenuBorder => Stroke;
        public override Color MenuItemBorder => Hover;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color SeparatorDark => Stroke;
        public override Color SeparatorLight => Surface;
        public override Color CheckBackground => Color.FromArgb(0x33, Accent);
        public override Color CheckSelectedBackground => Color.FromArgb(0x55, Accent);
        public override Color CheckPressedBackground => Color.FromArgb(0x55, Accent);
        public override Color ButtonSelectedBorder => Accent;
    }
}
