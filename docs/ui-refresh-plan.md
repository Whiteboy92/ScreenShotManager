# UI refresh plan

Goal: a calmer, more consistent dark UI that feels responsive, plus one matching set of modern icons in place of the emoji used today. Built on the existing `App.xaml` styles and the `CustomTitleBar` / `CustomDropdown` components, with no new UI library.

## 1. Design tokens (`App.xaml`)

Today: 7 brushes, corner radii of 3/4/6 picked one by one, and a dull accent (`#1a4d7a`).

| Before | After | Why |
| --- | --- | --- |
| `AccentBrush #1a4d7a`, hover `#2563a3` | Accent `#3B82F6`, hover `#2F6FDB`, pressed `#2560C0` | The current accent is close to the background, so primary actions don't stand out |
| Radii 3/4/6 picked per control | `RadiusSm 4`, `RadiusMd 8` as `CornerRadius` resources | Same corners everywhere |
| No surface steps | `Surface0 #1B1B1B` (window), `Surface1 #242424` (card), `Surface2 #2E2E2E` (hover), `Stroke #3A3A3A` | Gives depth without drop shadows |
| `Segoe UI` defaults | `Segoe UI Variable`, sizes 12/13/15/20 as resources | Matches Windows 11 |
| No motion tokens | `EaseOut` = `KeySpline 0.23,1,0.32,1`, durations `Fast 120ms` / `Base 180ms` | Every animation uses the same curve |

## 2. Interaction polish

| Where | Before | After | Why |
| --- | --- | --- | --- |
| `ModernButtonStyle`, `SecondaryButtonStyle` | Hover swaps color instantly, no pressed state | `ScaleTransform` to 0.97 on `IsPressed` (120ms ease-out, center origin); background `ColorAnimation` 150ms on hover | The press confirms the click; a short color fade feels less abrupt |
| Settings tabs (`SettingsTabItemStyle`) | Instant restyle | Keep it instant; add a 2px accent underline on the selected tab | Tabs get clicked often, so animation would only slow them down |
| `CustomDropdown` popup | `PopupAnimation="Fade"` (system speed) | Opacity 0 to 1 plus `TranslateY` -4 to 0, 150ms ease-out, anchored under the trigger; the chevron turns 180° | The popup should come from its trigger, and the system fade is slow |
| Settings / Pairing window open | Appears instantly | Opacity 0 to 1 plus scale 0.97 to 1, 200ms ease-out, center origin | These windows open rarely, so a soft entrance fits |
| **Overlay open (PrtSc)** | Instant | **Stays instant.** No animation | It opens from a keyboard shortcut many times a day; any delay hurts |
| Overlay toolbar | Appears instantly | Opacity plus `TranslateY` 6 to 0, 150ms ease-out | It appears after a mouse selection, and the motion shows where it came from |
| Title bar min/max/close | `─ □ ✕` text characters | `Segoe Fluent Icons` glyphs `E921 / E922 / E8BB` | Crisp at any DPI and matches Windows |
| Reduced motion | Not handled | If `SystemParameters.ClientAreaAnimation` is false, skip transforms and keep only opacity | Accessibility |

## 3. Overlay restyle (`OverlayWindow.xaml`)

The annotation toolbar is the only light-themed surface: `#F0F0F0`, `White` buttons, a `LimeGreen` "Save ✅".

- Toolbar becomes `Surface1` with an 8px radius, a `Stroke` border and a soft shadow (blur 16, opacity 0.35).
- Tool toggles: 36×36 with a transparent background, `Surface2` on hover, accent tint when checked.
- Color swatches: round 20px dots, with a 2px white ring on the selected one.
- Save becomes an accent button reading "Save" with a check icon. "Clear all" becomes a secondary button.
- The instruction text moves into a small dark pill (`#CC000000`, radius 8) instead of a heavy drop shadow.

## 4. Tray menu (`SystemTrayService`)

The WinForms `ContextMenuStrip` uses the default light renderer, and two items carry emoji.

- Add a `ToolStripProfessionalRenderer` with a dark `ProfessionalColorTable` built from the same tokens.
- Use the new icons as 16/20px `Image` on each item (and drop the emoji from the text).
- Keep the NAS status dot as it is (`CreateDot`), since it is drawn at runtime and is already clear.

## 5. Icons (Tripo, Nano Banana Pro)

### Inventory (what gets an icon)

| # | Icon | Used in |
| --- | --- | --- |
| 1 | **App icon / tray** (camera + selection frame) | `Icon/app.ico`, title bar logo, tray, Explorer "Downscale Video" verb |
| 2 | Take screenshot | Tray menu |
| 3 | Settings (gear) | Tray menu, Settings title bar |
| 4 | Open folder | Tray menu, "Save Location" header |
| 5 | Pair phone | Tray menu, Pairing title, "Music Sync" header |
| 6 | Pause | Tray "Pause Hotkey" |
| 7 | Exit (power) | Tray menu |
| 8 | Screenshot tab | Settings tab "Screenshot Manager" |
| 9 | Music | Settings tab "Music Wave", "Music Folder" header |
| 10 | NAS / server | Settings tab "NAS", "Backup Folder on the NAS" |
| 11 | File format (image file) | "File Format" header |
| 12 | Filename pattern (tag) | "Filename Pattern" header |
| 13 | Preferences (sliders) | "Preferences" header |
| 14 | Auto-clean (broom) | "Auto-Clean" header |
| 15 | Backup (disk with arrow) | "Backup Folder" header |
| 16 | Connection (plug) | "Connection" header |
| 17 | Monitor (pulse/radar) | "NAS Monitor" header |
| 18 | Folders to back up | "Folders to Back Up" header |
| 19 | Schedule (clock) | "Schedule" header |
| 20 | Brush | Overlay draw tool |
| 21 | Text | Overlay text tool |
| 22 | Palette | Overlay color picker |
| 23 | Save (check) | Overlay Save button |

**Not generated:** window min/max/close and the dropdown chevron. At 10px a raster image blurs, so these use Segoe Fluent glyphs (section 2).

### Generation settings (as requested)

- Tool: Tripo, image model **Nano Banana Pro**
- Aspect ratio **1:1**, **1 image per icon**, **4K** resolution
- 23 runs in total

### Shared prompt (keeps the set consistent)

> Modern app icon of **{subject}**, single centered object, soft 3D with rounded geometry, glossy material, gentle top-left studio light, subtle soft shadow beneath, limited palette of electric blue #3B82F6 and cool white with one accent per icon, clean silhouette that stays readable at 16 pixels, no text, no letters, no border, on a plain solid #00FF00 background, 12% padding around the object.

The solid green background is there because image models rarely output real transparency. It gets keyed out in the next step.

### Post-processing

The model outputs 4K images, but the app shows them at 16–48px. Shipping 23 4K PNGs would add tens of MB and look no sharper.

1. Key out the `#00FF00` background and trim, then save `Assets/Icons/src/<name>.png` (4K masters, kept out of the build).
2. Downscale to `Assets/Icons/<name>.png` at 64px for XAML and 20px for the tray, using a high-quality resampler.
3. App icon: build a multi-size `Icon/app.ico` (16, 20, 24, 32, 48, 256).
4. Check each icon at 16px on a dark background. Regenerate any whose silhouette turns to mush.

### Wiring

- XAML: add an `Image` inside the existing header `StackPanel`s (`Width=18`, `RenderOptions.BitmapScalingMode=HighQuality`), and remove the emoji from the text.
- Tabs: change `Header` to a `StackPanel` holding the icon and the label.
- Tray: set `ToolStripMenuItem.Image` from embedded resources.
- `.csproj`: `<Resource Include="Assets\Icons\*.png" />`, with `src\` excluded.

## Order of work

1. Tokens and button press/hover styles (section 1, plus the button rows of section 2). Every window uses them.
2. Overlay restyle (section 3).
3. Generate the icons, post-process, and wire them in (section 5).
4. Tray dark renderer and tray icons (section 4).
5. Title bar glyphs, dropdown motion, window entrance, reduced motion.
6. Manual check: PrtSc capture flow, every Settings tab, the tray menu, and 100%/150%/200% DPI.
