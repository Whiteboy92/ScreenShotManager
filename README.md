# <img src="Assets/Icons/app.png" width="40" alt="" /> ScreenShotManager

A powerful, lightweight desktop screenshot tool for Windows built with WPF (.NET 10) that replaces the default Print Screen functionality with advanced capture and annotation features. Also bundles a one-click **Video Downscaler** that hooks into the Explorer right-click menu, a daily **NAS Backup**, a **NAS Monitor** and **Music Sync** for a paired phone.

![Platform](https://img.shields.io/badge/platform-Windows-blue)
![.NET](https://img.shields.io/badge/.NET-10.0-purple)
![License](https://img.shields.io/badge/license-MIT-green)

## ✨ Features

### 🎯 Smart Screen Capture
- **Global Hotkey**: Press `PrtSc` to instantly activate the capture overlay
- **Multi-Monitor Support**: Seamlessly capture across all connected displays
- **Frozen Screen Preview**: The screen freezes when you press PrtSc, allowing you to select any area without distractions
- **Flexible Selection**: Click and drag to select any rectangular area
- **Resizable Selection**: Adjust your selection with corner handles before capturing
- **Dimming Effect**: Non-selected areas are dimmed for better focus (can be disabled in settings)

### 🎨 Annotation Tools
After selecting a region, annotate your screenshot before saving:
- **Drawing Mode**: Toggle drawing with the brush icon or press `D`
- **Color Palette**: Quick access to 6 preset colors (Red, Green, Blue, Yellow, Black, White)
- **Custom Color Picker**: Full RGB color selection with a color dialog
- **Adjustable Brush Size**: 1-50px with slider and +/- buttons
- **Clear Drawings**: Remove all annotations with one click
- **Real-time Preview**: See your annotations before saving

### 💾 Auto-Save & Clipboard
- **Instant Clipboard Copy**: Automatically copies to clipboard for quick pasting
- **Private Clipboard (optional)**: Keep screenshots out of the Windows clipboard history (`Win+V`) and cloud clipboard sync
- **Auto-Save**: Screenshots are automatically saved to your chosen folder
- **Multiple Formats**: Support for PNG (recommended), JPEG, and BMP
- **Custom Naming**: Configurable filename patterns with date/time tags
- **History Management**: Optional auto-cleanup of old screenshots (only files matching your filename pattern are ever deleted)
- **No Overwrites**: A name that already exists gets `_1`, `_2`, … appended

### ⚙️ Settings & Customization
- **Save Location**: Choose where screenshots are saved
- **File Format Dropdown**: Modern UI with format descriptions
  - PNG: Lossless compression, best quality
  - JPEG: Smaller file size, lossy compression
  - BMP: Uncompressed, largest file size
- **Filename Pattern**: Customize with `{date}` and `{time}` tags
- **Dimming Toggle**: Enable/disable the screen dimming effect
- **Startup Option**: Run automatically when Windows starts (per-user, no admin needed)
- **Auto-Clean**: Set maximum number of screenshots to keep on the PC
- **Auto-Save**: All settings changes are saved instantly

### 🖥️ System Integration
- **System Tray**: Runs quietly in the background
- **Quick Access Menu**:
  - <img src="Assets/Icons/camera.png" width="18" alt="" /> Take Screenshot
  - <img src="Assets/Icons/gear.png" width="18" alt="" /> Open Settings
  - <img src="Assets/Icons/folder.png" width="18" alt="" /> Open Save Folder
  - <img src="Assets/Icons/phone.png" width="18" alt="" /> Pair Phone…
  - ↑ NAS backup progress (only while a backup runs)
  - <img src="Assets/Icons/pause.png" width="18" alt="" /> Pause Hotkey
  - <img src="Assets/Icons/power.png" width="18" alt="" /> Exit
- **Tray Notifications**: Get notified when screenshots are captured, when a NAS backup finishes and when the NAS reports a problem

### 🖌️ Look & Feel
- **Dark theme throughout**: Settings, the annotation toolbar and the tray menu share one set of colors with a single blue accent
- **Custom icon set**: Glossy 3D icons generated with Tripo (Nano Banana Pro, 4K, 1:1) and cut down to 64px for the app
- **Responsive controls**: Buttons dip slightly when pressed, the format dropdown slides open from its box, the annotation toolbar fades in under your selection
- **Instant overlay**: The PrtSc overlay itself never animates, so capturing stays immediate

| <img src="Assets/Icons/app.png" width="40" alt="" /> | <img src="Assets/Icons/camera.png" width="40" alt="" /> | <img src="Assets/Icons/gear.png" width="40" alt="" /> | <img src="Assets/Icons/folder.png" width="40" alt="" /> | <img src="Assets/Icons/phone.png" width="40" alt="" /> | <img src="Assets/Icons/pause.png" width="40" alt="" /> |
| :---: | :---: | :---: | :---: | :---: | :---: |
| App & tray | Take screenshot | Settings | Save folder | Pair phone | Pause hotkey |
| <img src="Assets/Icons/power.png" width="40" alt="" /> | <img src="Assets/Icons/music.png" width="40" alt="" /> | <img src="Assets/Icons/headphones.png" width="40" alt="" /> | <img src="Assets/Icons/nas.png" width="40" alt="" /> | <img src="Assets/Icons/pulse.png" width="40" alt="" /> | <img src="Assets/Icons/backup.png" width="40" alt="" /> |
| Exit | Music Wave | Music folder | NAS | NAS monitor | Backup folder |
| <img src="Assets/Icons/folders.png" width="40" alt="" /> | <img src="Assets/Icons/clock.png" width="40" alt="" /> | <img src="Assets/Icons/imagefile.png" width="40" alt="" /> | <img src="Assets/Icons/tag.png" width="40" alt="" /> | <img src="Assets/Icons/sliders.png" width="40" alt="" /> | <img src="Assets/Icons/broom.png" width="40" alt="" /> |
| Folders to back up | Schedule | File format | Filename pattern | Preferences | Auto-Clean |
| <img src="Assets/Icons/plug.png" width="40" alt="" /> | <img src="Assets/Icons/brush.png" width="40" alt="" /> | <img src="Assets/Icons/text.png" width="40" alt="" /> | <img src="Assets/Icons/palette.png" width="40" alt="" /> | <img src="Assets/Icons/check.png" width="40" alt="" /> |
| Connection | Draw | Text | Custom color | Save |

To rebuild the icons from the 4K masters in `Assets/Icons/src/` (kept out of git), run `python Assets/Icons/build_icons.py` (needs Pillow and numpy).

### 🎬 Video Downscaler (Explorer Context Menu)
Right-click any video file in Windows Explorer and pick **"Downscale Video"** to re-encode it one resolution tier lower — no app window needed.

- **One-click from Explorer**: Registers a per-user context-menu entry (HKCU, no admin required) for `.mp4`, `.mkv`, `.mov`, `.webm`, `.avi`, `.m4v`, `.ts`
- **Bundled FFmpeg**: Uses the `Tools\ffmpeg.exe` / `Tools\ffprobe.exe` binaries shipped with the app — no system-wide install required (gyan.dev essentials build `2026-05-28-git-7b46c6a2a3`; a test checks their SHA-256 so a swapped binary fails the build's tests)
- **Smart tier selection**: Reads the source resolution with FFprobe and drops to the next standard tier (4320 → 2160 → 1440 → 1080 → 720 → 480 → 360 → 240). Aspect ratio is preserved; files already at/below 426×240 are skipped
  - `3840x2160 → 2560x1440`
  - `2104x1200 → 1920x1080`
  - `1920x1080 → 1280x720`
- **Background & sequential**: Multiple selected files are queued and processed one at a time without freezing the tray app
- **Single instance via IPC**: A click while the app is already running forwards the file path to the running instance over a Named Pipe instead of launching a duplicate
- **Safe output naming**: Saves next to the original as `movie.downscaled.mp4`, falling back to `movie.downscaled (1).mp4` on collisions; the original is never touched
- **Encode settings**: `libx264`, `-crf 23`, `-preset medium`, audio stream copied (`-c:a copy`)
- **Progress & errors**: Surfaced via tray notifications and logged to `%AppData%\ScreenShotManager\hdr-capture.log`

The CLI entry point is `ScreenShotManager.exe --downscale "<file>"`, which Windows invokes from the context menu.

### 🗄️ NAS Backup
Copies chosen folders to a password-protected folder on your NAS once a day.

- **Daily, at a random hour**: Runs once a day at a random hour, or as soon as the PC is on if a whole day was missed. **Back up now** in Settings → NAS runs it at once
- **Additive**: Uses `robocopy` to copy new and changed files only. Files you delete on the PC stay on the NAS
- **Default folders**: Your screenshot folder → `ScreenShots backup` and the Music Wave backup folder → `Music Wave backup`. Add or remove folders in Settings → NAS
- **Progress**: The tray menu shows `↑ NAS backup: 42%` while it runs (counted by files, not size); Settings shows the same. A notification says how many files were copied
- **Works with Auto-Clean**: Keep e.g. 200 screenshots on the PC and the rest on the NAS. With backup on, Auto-Clean only deletes screenshots older than the last successful backup
- **No stored password**: Open the NAS folder once in Explorer and tick "Remember my credentials". The login stays in Windows Credential Manager, never in the app or `config.json`
- **Tailscale only**: The backup target must be a Tailscale address (`\\<nas>.<tailnet>.ts.net\...` or `100.64.0.0/10`), so Windows never sends your NAS login to a lookalike machine on a café or hotel network

**Setting up a private folder on a UGREEN NAS (UGOS Pro):**
1. Sign in to the NAS with your own account and make sure no one else you share the NAS with is an administrator (admins can read every folder).
2. In Files → Personal folder, create `ScreenShots backup` and `Music Wave backup`.
3. In Settings → NAS → Backup Folder, enter `\\<nas>.<tailnet>.ts.net\personal_folder`. The `personal_folder` share always opens the personal folder of the account you signed in with.
4. Open that path in Explorer once, sign in with your NAS account and tick "Remember my credentials".

Apps on the NAS only see folders mounted into their container. Immich, for example, should mount only its own library folder; don't add your home folder or `/volume1` as an external library.

### 📡 NAS Monitor
Shows a status dot and tray alerts for your NAS (RAID, disk use, containers, temperatures). Point Settings → NAS → NAS Monitor at the HTTPS status page served over Tailscale, e.g. `https://<nas>.<tailnet>.ts.net:8443/status.txt`. A Docker Compose project for the NAS side is in [`NasMonitor/tailscale-nas.compose.yml`](NasMonitor/tailscale-nas.compose.yml).

### 📶 Music Sync
Serves your music folder over HTTPS on the local network to a paired phone. Pair from the tray menu → **Pair Phone…** and pick the folder in Settings.

## 🎮 Keyboard Shortcuts

| Key | Action |
|-----|--------|
| `PrtSc` | Activate screenshot overlay |
| `Click + Drag` | Select area |
| `Enter` | Capture selected area |
| `Ctrl + C` | Capture and copy to clipboard |
| `Esc` | Cancel capture |
| `D` | Toggle drawing mode |

## 🚀 Getting Started

### Requirements
- Windows 10/11
- .NET 10.0 Runtime

### Installation
1. Download the latest release
2. Extract to `%LocalAppData%\Programs\ScreenShotManager` (only your account can change files there; avoid folders like `C:\SomeFolder`, which every local account can write to)
3. Run `ScreenShotManager.exe`
4. The app will start in the system tray

### First-Time Setup
1. **Right-click** the tray icon
2. Select **"Open Settings"**
3. Configure your preferences:
   - Choose a save folder
   - Select your preferred file format
   - Customize the filename pattern
   - Enable "Start on Windows login" if desired
   - Optional: set up NAS Backup and NAS Monitor on the 🗄️ NAS tab

## 📁 Default Settings

- **Save Folder**: `%UserProfile%\Pictures\Screenshots`
- **File Format**: PNG
- **Filename Pattern**: `Screenshot_{date}_{time}`
- **Max History**: 100 screenshots
- **Config Location**: `%AppData%\ScreenShotManager\config.json`

## 🎨 User Interface

### Modern Dark Theme
- Clean, minimalist design
- Smooth animations and transitions
- Custom-styled dropdown with format descriptions
- Invisible scrollbar with gentle scrolling speed
- Custom title bar with window controls

### Annotation Toolbar
- Floating toolbar near selection
- Auto-repositions if near screen edges
- Intuitive icon-based controls
- Real-time size preview
- Visual feedback for active tools

## 🛠️ Technical Details

### Built With
- **Framework**: WPF (.NET 10)
- **Architecture**: SOLID principles with clean separation of concerns
- **Services**: Dependency injection pattern (`Microsoft.Extensions.DependencyInjection`)
- **Keyboard Hook**: Global Windows keyboard hook (Win32 API)
- **Screen Capture**: GDI+ for high-quality captures
- **Video**: Bundled FFmpeg/FFprobe driven via `System.Diagnostics.Process`
- **IPC**: Named Pipes + single-instance mutex for context-menu launches
- **Settings**: JSON-based configuration

### Project Structure
Code is organized by feature; each feature has its own `Services/`, `Services/Interfaces/` and, where needed, `Models/` and `Views/`.
```
ScreenShotManager/
├── Screenshot/           # Capture, overlay, settings window, AppSettings
├── VideoDownscaler/      # Explorer "Downscale Video", FFmpeg/FFprobe, IPC
├── NasBackup/            # Daily robocopy to the NAS
├── NasMonitor/           # NAS status dot + alerts, NAS-side compose file
├── MusicSync/            # HTTPS music server, pairing, mDNS
├── VolumeManager/        # Keeps the microphone at 100%
├── Shared/               # Tray, helpers, converters, custom components
├── Tools/                # Bundled ffmpeg.exe & ffprobe.exe
└── ScreenShotManager.Tests/
```

## 🔧 Advanced Configuration

Edit `%AppData%\ScreenShotManager\config.json` for advanced options:

```json
{
  "SaveFolder": "C:\\Screenshots",
  "FileFormat": "PNG",
  "FilenamePattern": "Screenshot_{date}_{time}",
  "DisableDimming": false,
  "StartOnLogin": false,
  "KeepScreenshotsOutOfClipboardHistory": false,
  "MaxAutoSaveHistory": 100,
  "NasStatusUrl": "https://<nas>.<tailnet>.ts.net:8443/status.txt",
  "NasBackupTarget": "\\\\<nas>.<tailnet>.ts.net\\personal_folder",
  "NasBackupFolders": {
    "ScreenShots backup": "C:\\Screenshots"
  }
}
```

All personal values (NAS address, folders, URLs) live only in this file; nothing is hard-coded.

## 🐛 Troubleshooting

**Screenshot doesn't work:**
- Ensure the app is running (check system tray)
- Try unpausing the hotkey (right-click tray icon)
- Restart the application

**"Start on Windows login" doesn't start the app:**
- No administrator rights needed: it is a per-user startup entry (`HKCU\...\Run`)
- If you moved the exe, start it once from its new place; the entry is refreshed at startup

**Hotkey conflicts with other apps:**
- Use the "Pause Hotkey" option to temporarily disable
- Close other screenshot tools that may intercept PrtSc

**"Downscale Video" missing from the right-click menu:**
- The entry is registered on first launch — start the app once
- Re-launch the app; registration is per-user (HKCU) and idempotent

**Downscale does nothing / fails:**
- Confirm `Tools\ffmpeg.exe` and `Tools\ffprobe.exe` sit next to the executable
- Files already at or below 426×240 are skipped by design
- Check `%AppData%\ScreenShotManager\hdr-capture.log` for the FFmpeg error output

**NAS backup fails or never runs:**
- A failed backup shows a tray notification; **Back up now** in Settings → NAS shows the error too
- `%AppData%\ScreenShotManager\hdr-capture.log` has lines starting `[nas-backup]`
- The target must be a Tailscale address and Tailscale must be connected
- "Access denied" or a login prompt: open the NAS folder in Explorer and tick "Remember my credentials" again

## 📝 License

This project is licensed under the MIT License - feel free to use, modify, and distribute.
