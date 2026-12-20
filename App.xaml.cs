using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ScreenShotManager.Screenshot.Models;
using ScreenShotManager.Screenshot.Services;
using ScreenShotManager.Screenshot.Services.Interfaces;
using ScreenShotManager.Screenshot.Views.Overlay;
using ScreenShotManager.Screenshot.Views.Settings;
using ScreenShotManager.Shared.Services;
using ScreenShotManager.Shared.Services.Interfaces;
using ScreenShotManager.VolumeManager.Services;
using ScreenShotManager.VolumeManager.Services.Interfaces;
using Bitmap = System.Drawing.Bitmap;
using MessageBox = System.Windows.MessageBox;

namespace ScreenShotManager;

public partial class App
{
    // Services
    private IKeyboardHookService? keyboardHookService;
    private ISystemTrayService? systemTrayService;
    private IScreenCaptureService? screenCaptureService;
    private ISettingsService? settingsService;
    private IVolumeMonitorService? inputVolumeMonitorService;
    
    // State
    private AppSettings settings = new();
    private CancellationTokenSource? appCancellationTokenSource;
    private bool isCapturing;

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        var parsed = ParseArgs(e.Args);

        // Single-instance gate. A secondary launch (e.g. an Explorer "Downscale Video" click while
        // the tray app is already running) forwards its file path over the pipe and exits here.
        if (!TryBecomePrimaryOrForward(parsed))
        {
            return;
        }

        // Create cancellation token for the entire app lifetime
        appCancellationTokenSource = new CancellationTokenSource();

        InitializeServices();
        LoadSettings();
        RefreshStartupEntry();
        SetupEventHandlers();
        StartServices();

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Downscale feature: IPC server, background queue and context-menu registration.
        InitializeDownscaleFeature(parsed);

        // Music sync feature: LAN API the Android player downloads new songs from.
        InitializeMusicSyncFeature();

        // NAS monitor: tray alerts from the NAS health report, reachable over Tailscale anywhere.
        InitializeNasMonitorFeature();

        // NAS backup: daily copy of the chosen folders to the NAS.
        InitializeNasBackupFeature();

        if (parsed.OpenSettings)
        {
            Dispatcher.BeginInvoke(new Action(OpenSettings));
        }
    }

    private void InitializeServices()
    {
        try
        {
            settingsService = new SettingsService();
            screenCaptureService = new ScreenCaptureService();
            keyboardHookService = new KeyboardHookService();
            systemTrayService = new SystemTrayService();
            inputVolumeMonitorService = new InputVolumeMonitorService();
        }
        catch (Exception ex)
        {
            ShowError($"Failed to initialize services: {ex.Message}\n\nThe application will now exit.");
            Shutdown();
        }
    }

    /// <summary>Points the login entry at this exe, so moving the app keeps "Start on login" working.</summary>
    private void RefreshStartupEntry()
    {
        try
        {
            if (settings.StartOnLogin)
            {
                settingsService?.SetStartupRegistry(true);
            }
        }
        catch (Exception ex)
        {
            Shared.Helpers.CaptureLog.Write($"[startup] couldn't update the login entry: {ex.Message}");
        }
    }

    private void LoadSettings()
    {
        try
        {
            settings = settingsService!.Load();
        }
        catch (Exception ex)
        {
            ShowError($"Failed to load settings: {ex.Message}\n\nUsing default settings.");
            settings = new AppSettings();
        }
    }

    private void SetupEventHandlers()
    {
        try
        {
            if (keyboardHookService != null)
            {
                keyboardHookService.PrintScreenPressed += OnPrintScreenPressed;
            }

            if (systemTrayService != null)
            {
                systemTrayService.TakeScreenshotRequested += (_, _) => HandleScreenCapture();
                systemTrayService.OpenSettingsRequested += (_, _) => OpenSettings();
                systemTrayService.OpenSaveFolderRequested += (_, _) => OpenSaveFolder();
                systemTrayService.PairPhoneRequested += (_, _) => OpenPairingWindow();
                systemTrayService.ExitRequested += (_, _) => ExitApplication();
                systemTrayService.PauseToggled += OnPauseToggled;
            }
        }
        catch (Exception ex)
        {
            ShowError($"Failed to setup event handlers: {ex.Message}");
        }
    }

    private void StartServices()
    {
        try
        {
            systemTrayService?.Initialize();
            keyboardHookService?.Start();

            if (inputVolumeMonitorService != null && appCancellationTokenSource != null)
            {
                _ = inputVolumeMonitorService.StartMonitoringAsync(appCancellationTokenSource.Token);
            }

            WarmUpCapturePipeline();
        }
        catch (Exception ex)
        {
            ShowError($"Failed to start services: {ex.Message}\n\nSome features may not work correctly.");
        }
    }

    /// <summary>
    /// Pays the one-time costs of the first screenshot up front so PrtSc feels instant:
    /// spins up the DXGI capture pipeline on a background thread and warms the WPF render
    /// thread (BAML/render-thread init) with a throwaway off-screen window. Both best-effort.
    /// </summary>
    private void WarmUpCapturePipeline()
    {
        var capture = screenCaptureService;
        if (capture != null)
        {
            _ = Task.Run(() =>
            {
                try { capture.WarmUp(); }
                catch { /* warm-up must never crash startup */ }
            });
        }

        Dispatcher.BeginInvoke(new Action(WarmUpWpfRenderThread),
            System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private static void WarmUpWpfRenderThread()
    {
        try
        {
            var warm = new Window
            {
                Width = 1,
                Height = 1,
                Left = -32000,
                Top = -32000,
                WindowStyle = WindowStyle.None,
                ShowInTaskbar = false,
                ShowActivated = false,
                AllowsTransparency = true,
                Background = System.Windows.Media.Brushes.Transparent,
            };
            warm.Show();
            warm.Close();
        }
        catch { /* warm-up must never crash startup */ }
    }

    private void OnPauseToggled(object? sender, bool isPaused)
    {
        try
        {
            if (keyboardHookService != null)
            {
                keyboardHookService.IsPaused = isPaused;
            }
        }
        catch (Exception ex)
        {
            ShowError($"Failed to toggle pause: {ex.Message}");
        }
    }

    private void OnPrintScreenPressed(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(HandleScreenCapture);
    }

    private void HandleScreenCapture()
    {
        // ShowDialog pumps a nested message loop, so PrtSc presses queued while the overlay is
        // open would re-enter here and stack overlays (screenshot of a screenshot). Ignore them.
        if (isCapturing)
        {
            return;
        }

        isCapturing = true;
        try
        {
            if (screenCaptureService == null)
            {
                ShowError("Screen capture service is not initialized.");
                return;
            }

            var overlay = new OverlayWindow(screenCaptureService, settings);
            var result = overlay.ShowDialog();

            if (result == true && overlay.CapturedBitmap != null)
            {
                ProcessCapturedScreenshot(overlay.CapturedBitmap);
            }
        }
        catch (Exception ex)
        {
            ShowError($"Error capturing screenshot: {ex.Message}\n\nStack trace:\n{ex.StackTrace}");
        }
        finally
        {
            isCapturing = false;
        }
    }

    private async void ProcessCapturedScreenshot(Bitmap bitmap)
    {
        try
        {
            if (screenCaptureService == null)
            {
                ShowError("Screen capture service is not initialized.");
                bitmap.Dispose();
                return;
            }

            var fileName = settings.GetFileName();
            // Two captures in the same second must not overwrite each other.
            var filePath = Shared.Helpers.FileHelper.GetFreePath(Path.Combine(settings.SaveFolder, fileName));
            
            var copyTask = screenCaptureService.CopyToClipboardAsync(bitmap, settings.KeepScreenshotsOutOfClipboardHistory);
            var saveTask = screenCaptureService.SaveToFileAsync(bitmap, filePath, settings.FileFormat);
            
            await Task.WhenAll(copyTask, saveTask);

            bitmap.Dispose();

            systemTrayService?.ShowNotification(
                "Screenshot Captured",
                $"Saved to: {fileName}"
            );

            _ = Task.Run(() => settingsService?.CleanupOldFiles(settings));
        }
        catch (Exception ex)
        {
            bitmap.Dispose();
            ShowError($"Error processing screenshot: {ex.Message}\n\nFile: {settings.SaveFolder}\nDetails: {ex.InnerException?.Message ?? "None"}");
        }
    }

    private void OpenSettings()
    {
        try
        {
            if (settingsService == null)
            {
                ShowError("Settings service is not initialized.");
                return;
            }

            var settingsWindow = new SettingsWindow(settingsService, settings,
                nasBackup == null ? null : progress => nasBackup.BackUpNowAsync(progress));
            if (settingsWindow.ShowDialog() == true)
            {
                LoadSettings();
            }

            // The window auto-saves into `settings`, so apply music sync changes however it closed.
            ApplyMusicSyncSettings();
        }
        catch (Exception ex)
        {
            ShowError($"Error opening settings: {ex.Message}");
        }
    }

    private void OpenSaveFolder()
    {
        try
        {
            if (!Directory.Exists(settings.SaveFolder))
            {
                Directory.CreateDirectory(settings.SaveFolder);
            }

            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{Path.TrimEndingDirectorySeparator(settings.SaveFolder)}\"", // may contain spaces
                UseShellExecute = true,
            };
            System.Diagnostics.Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            ShowError($"Failed to open save folder: {ex.Message}\n\nFolder: {settings.SaveFolder}\n\nPlease check if the folder exists.");
        }
    }

    private void ExitApplication()
    {
        try
        {
            CleanupServices();
            Shutdown();
        }
        catch
        {
            Shutdown();
        }
    }

    private void CleanupServices()
    {
        CleanupDownscaleFeature();
        CleanupMusicSyncFeature();

        try { keyboardHookService?.Dispose(); }
        catch { /* Silently dispose */ }

        try { systemTrayService?.Dispose(); }
        catch { /* Silently dispose */ }

        try { screenCaptureService?.Dispose(); }
        catch { /* Silently dispose */ }

        try 
        { 
            inputVolumeMonitorService?.StopMonitoring();
            appCancellationTokenSource?.Cancel();
            appCancellationTokenSource?.Dispose();
        } 
        catch { /* Silently dispose */ }
    }

    private void Application_Exit(object sender, ExitEventArgs e)
    {
        CleanupServices();
    }

    private void ShowError(string message) => Notify("Error", message, NotificationSeverity.Error);

    /// <summary>
    /// Unified user-facing notification. Pops a tray balloon (the app has no main window),
    /// marshalling onto the UI thread since the tray icon is WinForms-affine. Falls back to a
    /// modal MessageBox only before the tray exists (e.g. a failure during service init).
    /// </summary>
    private void Notify(string title, string message, NotificationSeverity severity = NotificationSeverity.Info)
    {
        void Show()
        {
            if (systemTrayService != null)
            {
                systemTrayService.ShowNotification(title, message, severity);
            }
            else
            {
                var image = severity == NotificationSeverity.Error
                    ? MessageBoxImage.Error
                    : MessageBoxImage.Information;
                MessageBox.Show(message, title, MessageBoxButton.OK, image);
            }
        }

        if (Dispatcher.CheckAccess())
        {
            Show();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(Show));
        }
    }
}