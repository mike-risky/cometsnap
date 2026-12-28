<p align="center"><img src="assets/png/cometsnap-256.png" width="128" alt="Cometsnap"></p>

<h1 align="center">Cometsnap</h1>

**A free, fun and snappy screenshot and screen recording tool for Windows, macOS and Linux.**
Press Print Screen and it's instant: smart window detection, a pixel-perfect magnifier,
annotations, MP4 and GIF recording, and a panel of your recent shots you can drag into any app.
No paywall, no branding, no forced updates. 🌐 **[cometsnap.com](https://cometsnap.com)**

| | Download | Notes |
|---|---|---|
| **Windows** 10 and 11 | [Installer (x64)](https://github.com/mike-risky/cometsnap/releases/download/nightly/Cometsnap-Setup-x64.exe) · [ARM64](https://github.com/mike-risky/cometsnap/releases/download/nightly/Cometsnap-Setup-arm64.exe) | Portable exe also available |
| **macOS** 14+ | [Cometsnap-macOS.dmg](https://github.com/mike-risky/cometsnap/releases/download/macos-nightly/Cometsnap-macOS.dmg) | Universal: Apple Silicon and Intel |
| **Linux** | [AppImage (x86_64)](https://github.com/mike-risky/cometsnap/releases/download/linux-nightly/Cometsnap-x86_64.AppImage) · [.deb](https://github.com/mike-risky/cometsnap/releases/download/linux-nightly/cometsnap_amd64.deb) | X11 and Wayland, ARM64 builds too |

> 🚀 Early days and moving fast: these are the latest builds, updated with every change.
> See what changed in [CHANGELOG.md](CHANGELOG.md).

## Download

### Windows

Get the installer from the [Latest build](https://github.com/mike-risky/cometsnap/releases/tag/nightly) pre-release:
**`Cometsnap-Setup-x64.exe`** (most PCs) or `Cometsnap-Setup-arm64.exe` (Snapdragon / Surface Pro X).

- Installs just for you, no admin rights. It says clearly whether it is a new install, an update
  (`0.1.41 → 0.1.42`) or a reinstall, closes any running Cometsnap first, and keeps your settings and captures.
- When it finishes, Cometsnap starts and offers to replace your old screen capture tool.
- Uninstall from *Settings > Apps*: startup entry removed, Print Screen goes back to Windows, captures kept.

Setup is small because it installs Microsoft's .NET Desktop Runtime 10 only if your PC does not already have it (one time, Windows asks for permission).

Prefer no install? `Cometsnap-x64.exe` / `Cometsnap-arm64.exe` are truly portable single files:
- Everything (settings, captures, logs, thumbnails) lives in a `CometsnapData` folder next to the exe. Nothing goes to AppData or the registry, so it runs from a USB stick.
- No traces by default: it doesn't start with Windows and doesn't touch Snipping Tool or other capture tools unless you turn that on (Settings, or *Replace your old screen capture…* in the tray menu). Print Screen still opens Cometsnap while it runs.
- It uses the .NET 10 Desktop Runtime that's on most PCs (Setup installs it too). If it's missing, Windows offers the download link.
- Update now swaps in the new exe right where it is, with the same settings.

Windows may show a SmartScreen warning the first time because the exe is not code-signed yet:
click **More info → Run anyway**. Signed releases are on the way (see the code signing policy below).
Uninstall the portable exe by quitting it from the tray and deleting the file and its `CometsnapData` folder.

### macOS

One universal app for Apple Silicon and Intel Macs, macOS 14 Sonoma or newer.

- **Latest build:** `Cometsnap-macOS.dmg` from the [Latest macOS build](https://github.com/mike-risky/cometsnap/releases/tag/macos-nightly) pre-release.
  Open the dmg and drag Cometsnap into Applications.
- The app is not signed with a paid Apple certificate yet, so macOS blocks the first launch.
  **Easiest:** open Terminal, paste this line and press Return, then open Cometsnap normally:
  ```bash
  xattr -dr com.apple.quarantine /Applications/Cometsnap.app
  ```
  Or the click-through way: on macOS 15 and newer, **System Settings → Privacy & Security → Open Anyway**;
  on macOS 14, **right-click Cometsnap → Open → Open**.
- Even quicker, one line that downloads, installs and opens it (run it again to update):
  `curl -fsSL https://raw.githubusercontent.com/mike-risky/cometsnap/main/macos/install.sh | bash`
- Allow **Screen & System Audio Recording** when asked, then click **Quit & Reopen**.
- Keys: **⌘⇧2** capture (Cometsnap offers to take over **⌘⇧4** too), **⌘⇧7** video, **⌘⇧8** GIF,
  and **Print Screen / F13** on PC keyboards. Source and build notes: [`macos/`](macos/README.md).

### Linux

Works on X11 and Wayland (GNOME, KDE Plasma, Cinnamon, Xfce and others), on x86_64 and ARM64.
Get it from the [Latest Linux build](https://github.com/mike-risky/cometsnap/releases/tag/linux-nightly) pre-release:

- **Any distro:** `Cometsnap-x86_64.AppImage` (or `Cometsnap-aarch64.AppImage` on ARM).
  Make it executable and run it: `chmod +x Cometsnap-x86_64.AppImage && ./Cometsnap-x86_64.AppImage`.
  It adds itself to your app menu on first start, and comes with its own ffmpeg for recordings.
- **Ubuntu, Debian, Mint, Pop!_OS:** `sudo apt install ./cometsnap_amd64.deb` (or `cometsnap_arm64.deb`).

On first start Cometsnap offers to take over Print Screen from your desktop's screenshot tool
(automatic on GNOME, Cinnamon and Xfce; other desktops get the commands to bind).
On Wayland, captures and recordings go through the desktop portal, so the first one asks for permission.
Drag any capture out of the tray panel (or the Copied card) into a file manager, browser, chat or office app.
Pick several in the tray panel (Ctrl+click, Shift+click, drag a box on empty space, or Ctrl+A) and drag them all out together.
The playful extras (comet flight, milestones, seasonal looks, Constellation, the tray-panel secret) are here too;
the comet and meteor showers need a compositing desktop, which almost every desktop is.
It speaks English, Spanish, Portuguese, French, German, Italian, Simplified Chinese and Hindi, following your desktop's language (change it in *Settings*).
**Copy text** (Ctrl+Alt+T, or the tray menu): drag over any text and it lands on the clipboard. It uses Tesseract,
offline: `sudo apt install tesseract-ocr` (plus e.g. `tesseract-ocr-fra` for other languages).
**Scrolling capture**: in any capture, drag over the part that scrolls and, still holding the button, scroll; let go
to finish (Ctrl+Alt+Print Screen opens the capture with this reminder). It needs an X11 session for now.
**Scan a QR code** (Ctrl+Alt+Q, or the tray menu): drag over a QR code and what it holds is copied, with an Open link button for web links.
**QR code maker** (the QR code button in the tray panel, or `cometsnap --qr-maker`): make styled QR codes, saved as PNG or SVG.
Recordings open in a small trimmer (the **Trim** button on the Copied card, or double-click one in the tray panel):
drag the yellow handles to cut the start and end, drag across the timeline and press Del to cut a part out.
The untouched recording is kept, so every cut stays adjustable.

## Features

Described for Windows (keys use Print Screen). The macOS and Linux apps share the same ideas and look;
see [`macos/`](macos/README.md) and [`linux/`](linux/) for their details.

- Lives in the tray: left click opens a flyout with your last 30 captures, right click gives the full menu
- Speaks **English, Spanish, Portuguese, French, German, Italian, Simplified Chinese and Hindi**: it follows the Windows display language (English otherwise), and *Settings > Language* switches it on the spot. The installer follows Windows too.
- A proper **Settings** window (tray panel > Settings): language, start with Windows, sounds, shortcuts (click and press the new keys), captures folder, recording and the playful extras. Every change applies right away
- **Print Screen** (or Ctrl+Shift+S) freezes the screen instantly
- Hover to detect the window under the cursor, click to grab it, or drag any area (edges snap to windows).
  The moment you let go it's copied and saved: no toolbar in the way
- First run offers to **replace your old screen capture**: Cometsnap takes over Print Screen from
  Windows' Snipping Tool (or Greenshot, ShareX, Lightshot, Snagit...)
- **Starts with Windows** by default, so Print Screen works right after you log in. Turn it off in
  *Options > Start with Windows* (it also follows the exe if you move or re-download it)
- Magnifier loupe with pixel grid, X/Y, selection size and hex color; it sits in a corner and dodges your cursor
- Pixel-precise keyboard control: arrows = 1 px, Shift + arrows = 10 px, Enter to confirm, Esc to cancel
- A small **Edit** card pops up after each capture (it never steals focus). Click it, or double-click
  a capture in the tray, to open the editor. Big labeled tools: select/move, arrow, line, box, circle,
  text, speech bubble, highlighter, pen, numbered steps, blur, spotlight (greys out the rest) and crop.
  8 colors, 3 sizes, undo/redo, zoom. **Copy & close** or **Save** finishes and closes the editor.
  Shapes stay editable: re-open a capture later and keep going
- Prefer annotating on the frozen screen? Turn off *Options > Instant capture* to get the quick bar back
- Copied to the clipboard and auto-saved to `Pictures\Cometsnap\yyyy-MM\`
- Left-click the tray icon for the flyout: big capture buttons and your last 30 captures.
  Click a thumbnail to copy it, double-click to edit it, drag it straight into Word, Outlook, Teams or a browser
- After every capture, the capture itself rides a comet into the tray, with an optional soft click (both in *Options*)
- **Drag any capture out** of the tray panel (or the Copied card) and drop it into Teams, Word, Outlook, a browser or Explorer
- **Pick several captures** in the tray panel with Ctrl+click, Shift+click, a box drawn on empty space or Ctrl+A,
  then drag any of them to drop them all at once into Explorer, Outlook, Teams or Slack. Copy and Delete work on the whole selection
- Little extras, all discreet: a tiny meteor shower for snap milestones (100th, 1,000th…) and a monthly
  "You captured N snaps" card, a snowy comet in December and a pumpkin comet at Halloween (*Options* to turn off),
  **Constellation** mode in the editor that joins numbered steps with faint star lines, and a secret in the tray
  panel for anyone who knows ↑ ↑ ↓ ↓ ← → ← → B A
- **Minimal mode** (Settings or the tray menu): rather not have the space theme? Cometsnap turns clean and neutral,
  with graphite colors, the system font, plain words and no animations or celebrations. The tray icon becomes a small
  neon outline of the comet. Every feature stays the same, on Windows, macOS and Linux
- Fullscreen, active window and delayed captures (3, 5 or 10 s), multi-monitor and mixed DPI
- **Screen recording**: MP4 with PC sound and microphone, or an animated GIF, of any area or the whole screen
- **Scrolling capture**: start any capture, drag over the part that scrolls (or press on a window) and, **while still
  holding the button, scroll with the wheel**. The page scrolls as usual and Cometsnap glues one tall image; let go
  to finish, Esc cancels. Sticky headers and footers appear once. Works with Copy text too, to read a whole long page.
  Ctrl+Alt+Print Screen opens the capture with a reminder of how it works
- **Copy text (OCR)** (Ctrl+Alt+T): drag over any text on screen and the text lands on the clipboard. Also the **T**
  button on the Copied card and **Copy text** in the editor. Uses the OCR built into Windows, offline: nothing is uploaded.
  Prefer another engine? Settings > Capturing > Text recognition lets you pick **OneOCR**, the engine inside Windows 11's
  Snipping Tool, which reads handwriting and tricky text better. One click copies it from your Snipping Tool (Cometsnap
  never ships Microsoft's files), or point it to a folder with `oneocr.dll`, `oneocr.onemodel` and `onnxruntime.dll`.
  If it can't run, Windows' OCR quietly takes over.
  No window pops up: the text goes straight to the clipboard.
- **QR codes**: when a capture has a QR code in it, the Copied card offers **Copy QR** and, for web links, **Open link**
  (the screenshot stays on the clipboard; turn it off in Settings). **Scan a QR code** (Ctrl+Alt+Q, or the tray menu):
  drag over a QR code (or a barcode) and what it holds lands on the clipboard right away, read offline. A web link gets an **Open link** button on the Copied card; nothing opens on its own.
  On macOS it is ⌘⇧1 and uses Apple's Vision; every shortcut can be changed in Settings
- **QR code maker**: the **QR code** button in the tray's top row opens a full QR code studio. A link or text, Wi-Fi,
  a contact card, email, SMS, a phone number or a location; 8 dot shapes, 6 corner frames and 6 centers, colors and
  gradients, a background (or none), a logo in the middle (28 built-in icons or your own picture, recolored if you
  like) and a frame with a caption. The preview is scan-checked as you go. Copy, drag out, or save as PNG or SVG
- **Color picker** (Win+Shift+C, or the tray menu): the loupe opens, click any pixel and its color lands on the
  clipboard as `#RRGGBB` (Shift+click for `rgb(...)`). In any capture, **C** copies the color under the cursor too
- **Capture colors**: pick the look of the capture screen in Settings (Comet blue, Sun yellow, Terracotta, Flame
  orange or Stardust). Crosshair, frames, loupe, size tag, scrolling frame and Copied card follow, with a live preview
- **Updates come to you**: once a day Cometsnap asks GitHub Releases whether a new version is out. A small card
  says what it brings (in your language) with **Update now**, **Later** and **Skip this version**; Update now downloads
  the small installer, checks it and restarts Cometsnap. Nothing installs without your click, and *Settings › Updates*
  turns the check off. The portable exe updates itself in place (or gets a download link when its folder is read-only); macOS and Linux have the same card

## Keys

| Where | Key | Action |
|---|---|---|
| Anywhere | **Print Screen** (or **Ctrl+Shift+S**) | Region / window capture |
| Anywhere | **Ctrl+Print Screen** | Fullscreen of the monitor under the mouse |
| Anywhere | **Alt+Print Screen** | Active window |
| Anywhere | **Shift+Print Screen** | Record a region / window to MP4 (press again, click the tray icon or ■ to stop) |
| Anywhere | **Ctrl+Shift+Print Screen** | Record a region / window to an animated GIF |
| Anywhere | **Ctrl+Alt+Print Screen** | Scrolling capture (hold the button and scroll, let go to finish) |
| Anywhere | **Ctrl+Alt+T** | Copy the text in an area (OCR) |
| Anywhere | **Ctrl+Alt+Q** | Scan a QR code or barcode in an area (copies what it holds) |
| Anywhere | **Win+Shift+C** | Color picker: click a pixel to copy its `#RRGGBB` |
| Overlay | click | Capture the highlighted window |
| Overlay | drag | Capture a free region (hold **Alt** to disable edge snapping, hold **Space** to move it) |
| Overlay | arrows / **Shift**+arrows | Move the cursor 1 px / 10 px |
| Overlay | **Enter** | Capture the highlighted window |
| Overlay | **Esc** / right click | Close |
| Overlay | **F** | Capture the whole monitor |
| Overlay | **W** | Toggle window detection |
| Overlay | **C** / **Shift+C** | Copy the color under the cursor as `#RRGGBB` / `rgb(...)` |
| Editor | **V** | Select: drag to move, arrows to nudge, **Del** to delete, pick a color or size to change it |
| Editor | **A** / **L** / **R** / **E** | Arrow / line / box / circle (Shift = 45°, square, perfect circle) |
| Editor | **T** / **K** | Text / speech bubble (drag from the target to where the bubble goes) |
| Editor | **H** / **P** / **N** | Highlighter / pen / numbered steps |
| Editor | **B** / **S** / **C** | Blur / spotlight / crop |
| Editor | **1**–**8**, **[** / **]** | Color, size |
| Editor | **Ctrl+Z** / **Ctrl+Y** | Undo / redo (moves, colors and deletes too) |
| Editor | **Ctrl+C** or **Ctrl+Enter** | Copy, save and close |
| Editor | **Ctrl+Shift+C** | Copy the text in the image (OCR) |
| Editor | **Ctrl+S** / **Ctrl+Shift+S** | Save and close / save a copy as… |
| Editor | **Ctrl+wheel**, **Ctrl+0**, **Ctrl+1** | Zoom, fit, 100% |
| Trimmer | drag the yellow handles, or **I** / **O** | Trim the start / end of a recording |
| Trimmer | drag across the timeline, then **Del** | Cut that part out (click a cut to put it back) |
| Trimmer | **Space**, **←** / **→**, **Home** / **End** | Play / pause, step a frame (Shift = 1 s), jump to start / end |
| Trimmer | **Ctrl+C** / **Ctrl+S** / **Ctrl+Shift+S** | Copy and close / save and close / save a copy as… |

Recordings open in the trimmer from the card that appears after recording, or with a double-click
in the tray panel. Saving keeps the untouched original hidden next to it, so you can re-open and
change the cuts later.

With *Instant capture* off, the same tool keys work on the frozen screen once a region is selected,
and **Ctrl+E** opens the selection in the editor.

## Roadmap

1. ✅ **Snappy core**: tray, hotkeys, capture overlay, loupe, quick annotations
2. ✅ **Full editor**: all tools, re-editable captures (docs mode with PDF/DOCX/Markdown export comes later)
3. ✅ **Video**: MP4/GIF recording with sound, trim and cut
4. ✅ **Everywhere**: Windows, macOS and Linux apps, in 8 languages
5. **Smart tools**: ✅ OCR, ✅ scrolling capture, ✅ color picker, ✅ QR reader, ✅ QR code maker
6. **Share**: Imgur, SFTP, S3, OneDrive, Google Drive

## Building

Windows: requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) on Windows.
macOS and Linux: see [`macos/README.md`](macos/README.md) and [`linux/`](linux/).

```powershell
dotnet build Cometsnap.sln
dotnet test Cometsnap.sln
dotnet publish src/Cometsnap.App -c Release -r win-x64 -o out/x64   # portable out/x64/Cometsnap.exe
dotnet publish src/Cometsnap.App -c Release -r win-x64 -p:CometsnapFlavor=Installed -o out/x64/installed   # small exe for Setup
# Setup (Inno Setup 6.3+): ISCC /DArch=x64 /DSourceExe=..\out\x64\installed\Cometsnap.exe installer\Cometsnap.iss   -> out/Cometsnap-Setup-x64.exe
```

Every push builds `Cometsnap.exe` for x64 and ARM64 with GitHub Actions.

The Linux app lives in `linux/` (Avalonia on .NET 8) and builds on any Linux machine:

```bash
cd linux
dotnet test tests/Cometsnap.Linux.Tests
dotnet run --project src/Cometsnap.Linux
packaging/package.sh x86_64        # build/Cometsnap-x86_64.AppImage and build/cometsnap_amd64.deb
```

## Project layout

```
src/Cometsnap.App      WPF app: tray, flyout, overlay, quick bar
src/Cometsnap.Core     capture engine, window detection, hotkeys, storage, settings
src/Cometsnap.Editor   vector annotation model + rendering
tests/                 unit tests
assets/                icon, sounds
linux/                 Linux app (Avalonia): X11 + Wayland portal capture, editor, recorder, packaging
```

## Brand

Logo, colors and type rules are in [assets/BRAND.md](assets/BRAND.md).
Fonts: Bungee and Bungee Shade by David Jonathan Ross, [SIL Open Font License](assets/fonts/OFL.txt).

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers, reviewers and approvers: [Michael Solioz](https://github.com/mike-risky). Every signing request is approved by hand.
- Only files built from this repository by its GitHub Actions workflow are signed. Full policy: [CODE_SIGNING.md](CODE_SIGNING.md).

## Privacy

This program will not transfer any information to other networked systems unless specifically requested
by the user or the person installing or operating it. See [PRIVACY.md](PRIVACY.md).

## License

[GNU GPL v3 or later](LICENSE) © 2026 Michael Solioz

The Windows capture includes code from [ShareX](https://github.com/ShareX/ShareX), © 2007-2026 ShareX Team, also under the GPL.
Versions up to 1.7.1 were released under the MIT License and stay available under it.

Cometsnap is built with open source libraries and fonts that keep their own licenses. They are all credited,
with their full license texts, in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt), which also ships with every download.
