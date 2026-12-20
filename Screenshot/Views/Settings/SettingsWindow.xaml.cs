using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using ScreenShotManager.Screenshot.Models;
using ScreenShotManager.Screenshot.Services.Interfaces;
using MessageBox = System.Windows.MessageBox;

namespace ScreenShotManager.Screenshot.Views.Settings;

public partial class SettingsWindow
{
    private readonly ISettingsService settingsService;
    private readonly AppSettings settings;
    private readonly Func<IProgress<int>, Task<(string? Error, int Copied)>>? backUpNow;

    /// <param name="backUpNow">Runs a NAS backup now, reporting 0-100; returns the error (null = ok) and files copied. Null = feature unavailable.</param>
    public SettingsWindow(ISettingsService settingsService, AppSettings settings, Func<IProgress<int>, Task<(string? Error, int Copied)>>? backUpNow = null)
    {
        try
        {
            InitializeComponent();
            
            this.settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.backUpNow = backUpNow;
            
            LoadSettings();
            SetupEventHandlers();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to initialize settings window: {ex.Message}", "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
            throw;
        }
    }

    private void SetupEventHandlers()
    {
        BrowseFolderButton.Click += OnBrowseFolderClick;
        FilenamePatternTextBox.TextChanged += OnFilenamePatternChanged;
        MaxHistorySlider.ValueChanged += OnMaxHistoryChanged;
        DisableDimmingCheckBox.Checked += (_, _) => SaveDisableDimming(true);
        DisableDimmingCheckBox.Unchecked += (_, _) => SaveDisableDimming(false);
        ClipboardHistoryCheckBox.Checked += (_, _) => SaveClipboardHistory(true);
        ClipboardHistoryCheckBox.Unchecked += (_, _) => SaveClipboardHistory(false);
        StartOnLoginCheckBox.Checked += OnStartOnLoginChecked;
        StartOnLoginCheckBox.Unchecked += OnStartOnLoginUnchecked;
        MusicSyncEnabledCheckBox.Checked += (_, _) => SaveMusicSyncEnabled(true);
        MusicSyncEnabledCheckBox.Unchecked += (_, _) => SaveMusicSyncEnabled(false);
        BrowseMusicFolderButton.Click += OnBrowseMusicFolderClick;
        MusicSyncPortTextBox.TextChanged += OnMusicSyncPortChanged;
        BrowseMusicBackupFolderButton.Click += OnBrowseMusicBackupFolderClick;
        ResetMusicBackupFolderButton.Click += OnResetMusicBackupFolderClick;
        NasStatusUrlTextBox.TextChanged += OnNasStatusUrlChanged;
        NasBackupTargetTextBox.TextChanged += OnNasBackupTargetChanged;
        AddNasBackupFolderButton.Click += OnAddNasBackupFolderClick;
        RemoveNasBackupFolderButton.Click += OnRemoveNasBackupFolderClick;
        NasBackupNowButton.Click += OnNasBackupNowClick;
    }

    private void ScrollViewer_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        try
        {
            var scrollViewer = sender as System.Windows.Controls.ScrollViewer;
            if (scrollViewer == null) return;

            double scrollAmount = e.Delta / 3.0;
            scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - scrollAmount);
            
            e.Handled = true;
        }
        catch
        {
            // Silently handle scroll errors
        }
    }

    private void LoadSettings()
    {
        try
        {
            SaveFolderTextBox.Text = settings.SaveFolder;
            
            FileFormatDropdown.SelectedValue = settings.FileFormat.ToUpper();

            FilenamePatternTextBox.Text = settings.FilenamePattern;
            DisableDimmingCheckBox.IsChecked = settings.DisableDimming;
            StartOnLoginCheckBox.IsChecked = settings.StartOnLogin;
            ClipboardHistoryCheckBox.IsChecked = settings.KeepScreenshotsOutOfClipboardHistory;
            MaxHistorySlider.Value = settings.MaxAutoSaveHistory;
            MusicSyncEnabledCheckBox.IsChecked = settings.MusicSyncEnabled;
            MusicFolderTextBox.Text = settings.MusicFolder;
            MusicSyncPortTextBox.Text = settings.MusicSyncPort.ToString();

            NasStatusUrlTextBox.Text = settings.NasStatusUrl;
            NasBackupTargetTextBox.Text = settings.NasBackupTarget;
            ShowNasBackupFolders();
            NasBackupNowButton.IsEnabled = backUpNow != null;
            UpdateNasBackupStatus();

            UpdateMusicBackupFolder();
            UpdateMaxHistoryText();
            UpdateFilenamePreview();
        }
        catch (Exception ex)
        {
            ShowError($"Error loading settings: {ex.Message}");
        }
    }

    private void UpdateMaxHistoryText()
    {
        MaxHistoryText.Text = ((int)MaxHistorySlider.Value).ToString();
    }

    private void UpdateFilenamePreview()
    {
        var pattern = FilenamePatternTextBox.Text;
        if (pattern.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            FilenamePreview.Text = "Characters like \\ / : * ? \" < > | are saved as _";
            return;
        }

        var example = pattern
            .Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd"))
            .Replace("{time}", DateTime.Now.ToString("HH-mm-ss"));
        
        var format = FileFormatDropdown.SelectedValue.ToLower();

        FilenamePreview.Text = $"Example: {example}.{format}";
    }

    private void OnFilenamePatternChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        try
        {
            UpdateFilenamePreview();
            settings.FilenamePattern = FilenamePatternTextBox.Text;
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save filename pattern: {ex.Message}");
        }
    }

    private void FileFormatDropdown_SelectionChanged(object? sender, string selectedFormat)
    {
        try
        {
            UpdateFilenamePreview();
            settings.FileFormat = selectedFormat.ToUpper();
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save file format: {ex.Message}");
        }
    }

    private void OnMaxHistoryChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        try
        {
            UpdateMaxHistoryText();
            settings.MaxAutoSaveHistory = (int)MaxHistorySlider.Value;
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save max history: {ex.Message}");
        }
    }

    private void SaveDisableDimming(bool isDisabled)
    {
        try
        {
            settings.DisableDimming = isDisabled;
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save dimming setting: {ex.Message}");
        }
    }

    private void SaveClipboardHistory(bool keepOut)
    {
        try
        {
            settings.KeepScreenshotsOutOfClipboardHistory = keepOut;
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save clipboard setting: {ex.Message}");
        }
    }

    private void SaveMusicSyncEnabled(bool isEnabled)
    {
        try
        {
            settings.MusicSyncEnabled = isEnabled;
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save music sync setting: {ex.Message}");
        }
    }

    private void OnMusicSyncPortChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        // Ignore partial/invalid input; the last valid port is kept. 1024+ avoids privileged ports.
        if (!int.TryParse(MusicSyncPortTextBox.Text, out var port) || port < 1024 || port > 65535)
        {
            return;
        }

        try
        {
            settings.MusicSyncPort = port;
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save music sync port: {ex.Message}");
        }
    }

    private void OnBrowseMusicFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new FolderBrowserDialog
            {
                Description = "Select the music folder your phone syncs from",
                SelectedPath = settings.MusicFolder,
                ShowNewFolderButton = true,
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
                !string.IsNullOrEmpty(dialog.SelectedPath))
            {
                MusicFolderTextBox.Text = dialog.SelectedPath;

                settings.MusicFolder = dialog.SelectedPath;
                settingsService.Save(settings);
                // The default backup folder sits next to the music folder, so it moves too.
                UpdateMusicBackupFolder();
            }
        }
        catch (Exception ex)
        {
            ShowError($"Error opening folder browser: {ex.Message}");
        }
    }

    /// <summary>Shows the folder the backup actually lands in, and whether it's the default one.</summary>
    private void UpdateMusicBackupFolder()
    {
        var isDefault = string.IsNullOrWhiteSpace(settings.MusicBackupFolder);
        MusicBackupFolderTextBox.Text = settings.GetMusicBackupFolder();
        ResetMusicBackupFolderButton.IsEnabled = !isDefault;
        MusicBackupFolderHint.Text = isDefault
            ? "Default: a folder next to the music folder."
            : "Custom folder.";
    }

    private void OnBrowseMusicBackupFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new FolderBrowserDialog
            {
                Description = "Select the folder for the phone's settings backup",
                SelectedPath = settings.GetMusicBackupFolder(),
                ShowNewFolderButton = true,
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
                !string.IsNullOrEmpty(dialog.SelectedPath))
            {
                settings.MusicBackupFolder = dialog.SelectedPath;
                settingsService.Save(settings);
                UpdateMusicBackupFolder();
            }
        }
        catch (Exception ex)
        {
            ShowError($"Error opening folder browser: {ex.Message}");
        }
    }

    private void OnResetMusicBackupFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            settings.MusicBackupFolder = string.Empty;
            settingsService.Save(settings);
            UpdateMusicBackupFolder();
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save backup folder: {ex.Message}");
        }
    }

    private void UpdateNasBackupStatus(string? error = null)
    {
        NasBackupStatusText.Text = error != null
            ? $"Failed: {error}"
            : settings.LastNasBackup is { } last
                ? $"Last backup: {last:g}"
                : "Not backed up yet.";
    }

    private void OnNasStatusUrlChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        var url = NasStatusUrlTextBox.Text.Trim();
        // Same rule the monitor applies at start-up: empty (off) or a full https address.
        if (url.Length > 0 && !(Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
        {
            return;
        }

        try
        {
            settings.NasStatusUrl = url;
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save NAS monitor address: {ex.Message}");
        }
    }

    private void OnNasBackupTargetChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        var target = NasBackupTargetTextBox.Text.Trim();
        var valid = target.Length == 0 || ScreenShotManager.NasBackup.Services.NasBackupService.IsTailscalePath(target);
        NasBackupTargetHint.Foreground = valid
            ? (System.Windows.Media.Brush)FindResource("TextSecondaryBrush")
            : System.Windows.Media.Brushes.IndianRed;
        if (!valid)
        {
            return; // not saved: see the hint under the box
        }

        try
        {
            settings.NasBackupTarget = target;
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save NAS folder: {ex.Message}");
        }
    }

    /// <summary>One line per folder: "local folder → NAS folder name"; Tag holds the NAS name.</summary>
    private void ShowNasBackupFolders()
    {
        NasBackupFoldersList.ItemsSource = settings.GetNasBackupFolders()
            .Select(p => new System.Windows.Controls.ListBoxItem { Content = $"{p.Value}  →  {p.Key}", Tag = p.Key })
            .ToList();
    }

    private void SaveNasBackupFolders(System.Collections.Generic.Dictionary<string, string> folders)
    {
        try
        {
            settings.NasBackupFolders = folders;
            settingsService.Save(settings);
            ShowNasBackupFolders();
        }
        catch (Exception ex)
        {
            ShowError($"Failed to save backup folders: {ex.Message}");
        }
    }

    private void OnAddNasBackupFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new FolderBrowserDialog { Description = "Select a folder to back up to the NAS" };
        if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrEmpty(dialog.SelectedPath))
        {
            return;
        }

        var folder = Path.TrimEndingDirectorySeparator(dialog.SelectedPath);
        var name = Path.GetFileName(folder);
        var folders = new System.Collections.Generic.Dictionary<string, string>(settings.GetNasBackupFolders(), StringComparer.OrdinalIgnoreCase);
        // An added folder lands in <NAS folder>\<its name>, so names must differ (and a drive root has none).
        if (string.IsNullOrEmpty(name))
        {
            ShowError("Pick a folder, not a whole drive.");
            return;
        }
        if (folders.ContainsKey(name))
        {
            ShowError($"The NAS already gets a folder named \"{name}\". Two folders with the same name would mix on the NAS.");
            return;
        }

        folders[name] = folder;
        SaveNasBackupFolders(folders);
    }

    private void OnRemoveNasBackupFolderClick(object sender, RoutedEventArgs e)
    {
        if (NasBackupFoldersList.SelectedItem is not System.Windows.Controls.ListBoxItem { Tag: string nasName })
        {
            return;
        }

        var folders = new System.Collections.Generic.Dictionary<string, string>(settings.GetNasBackupFolders(), StringComparer.OrdinalIgnoreCase);
        folders.Remove(nasName);
        SaveNasBackupFolders(folders);
    }

    private async void OnNasBackupNowClick(object sender, RoutedEventArgs e)
    {
        if (backUpNow == null)
        {
            return;
        }

        NasBackupNowButton.IsEnabled = false;
        NasBackupStatusText.Text = "Backing up: checking what changed…";
        try
        {
            var (error, copied) = await backUpNow(new Progress<int>(p => NasBackupStatusText.Text = $"Backing up… {p}%"));
            UpdateNasBackupStatus(error);
            if (error == null)
            {
                NasBackupStatusText.Text += copied == 0 ? " (nothing new)" : $" ({copied} file(s) copied)";
            }
        }
        finally
        {
            NasBackupNowButton.IsEnabled = true;
        }
    }

    private void OnBrowseFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new FolderBrowserDialog
            {
                Description = "Select default save folder for screenshots",
                SelectedPath = settings.SaveFolder,
                ShowNewFolderButton = true,
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK && 
                !string.IsNullOrEmpty(dialog.SelectedPath))
            {
                SaveFolderTextBox.Text = dialog.SelectedPath;
                
                settings.SaveFolder = dialog.SelectedPath;
                settingsService.Save(settings);
            }
        }
        catch (Exception ex)
        {
            ShowError($"Error opening folder browser: {ex.Message}");
        }
    }


    private void OnStartOnLoginChecked(object sender, RoutedEventArgs e)
    {
        try
        {
            // HKCU\...\Run is per-user: no admin needed, so the app never has to run elevated.
            settings.StartOnLogin = true;
            settingsService.SetStartupRegistry(true);
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            StartOnLoginCheckBox.IsChecked = false;
            ShowError($"Error enabling startup option: {ex.Message}");
        }
    }

    private void OnStartOnLoginUnchecked(object sender, RoutedEventArgs e)
    {
        try
        {
            settings.StartOnLogin = false;
            settingsService.SetStartupRegistry(false);
            settingsService.Save(settings);
        }
        catch (Exception ex)
        {
            ShowError($"Error disabling startup option: {ex.Message}");
        }
    }
    
    private void ShowError(string message)
    {
        MessageBox.Show(message, "Error",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }
}

