# What's new in Cometsnap

All the changes worth knowing about, newest first. The same list, in 8 languages,
lives on [cometsnap.com/changelog](https://cometsnap.com/changelog).

Downloads are on the [Releases page](https://github.com/mike-risky/cometsnap/releases).
Changes merged after the last release show up under "Latest build" first: they are already in the
`nightly`, `macos-nightly` and `linux-nightly` builds and become part of the next numbered release.

## Latest build (coming in the next release)

### Fixed
- **"Check now" no longer says you're up to date too early.** Right after a release, while its files are still being
  uploaded, Cometsnap now tells you a new version is on its way.

## v1.8.0 — 28 December 2026

### Changed
- **Cometsnap is now under the GNU GPL v3** instead of MIT, on Windows, Mac and Linux. It stays free and open source.
  The Windows capture now builds on code from [ShareX](https://github.com/ShareX/ShareX), which uses the same license.

### Fixed
- **A sturdier capture (Windows).** Every capture opens in a brand-new window instead of one kept since the app
  started, nothing can move or shrink it while you select, and a pointer locked to one screen by another app is freed
  even when it is stuck at the edge. A slow app can't hold the capture up anymore.
- **No more freeze after a capture (Windows)** when another app is busy with the clipboard: copying now happens in the
  background.
- **Ready for the first capture after a break.** On Windows with two screens, the first capture
  after leaving the PC for a while could get stuck on one screen while the other went grey; the second capture
  worked. Cometsnap now keeps the part that catches your screenshot key in memory, so Windows can't push it out
  during a break and hand the key to Snipping Tool instead. It also gets ready again the moment your screens turn
  back on, and if a screen wakes up a moment late, an open capture stretches over it as soon as it appears.

## v1.7.1 — 1 December 2026

### Fixed
- **Print Screen stays Cometsnap's, even after Snipping Tool comes back.** On Windows, reinstalling or updating
  Snipping Tool (or a Windows update) could hand Print Screen back to it, so Snipping Tool opened instead of
  Cometsnap. The installed Cometsnap now keeps Windows' "Use the Print screen key to open screen capture" switched
  off while it owns the key, re-arms its keyboard hook every few seconds so no other app can get in front of it,
  and has a backup hotkey that still opens Cometsnap (and repairs the hook) if Windows ever drops it.
- **Keyboards with a screenshot key.** Many keyboards (and their software) send Win+Shift+S, Snipping Tool's own
  shortcut, instead of Print Screen, so Snipping Tool opened however well Cometsnap held Print Screen. While Cometsnap
  owns Print Screen, Win+Shift+S now opens Cometsnap too. You can switch that off in Settings.

## v1.7.0 — 30 November 2026

### Improved
- **A truly portable Windows version.** `Cometsnap-x64.exe` / `Cometsnap-arm64.exe` now keep everything (settings,
  captures, logs) in a `CometsnapData` folder right next to the exe, so it runs from a USB stick and nothing goes to
  AppData. It leaves no trace on the PC by default: it doesn't start with Windows and doesn't touch Snipping Tool or
  other capture tools unless you turn that on (Print Screen still opens Cometsnap while it runs). Delete the exe and
  its folder and it's all gone. On its first start it takes your existing Cometsnap settings along. **Update now**
  swaps in the new version right where it is.
- **Much smaller Windows downloads.** The portable exe is now about **9 MB instead of 83 MB**: it no longer carries its
  own copy of .NET (it uses the .NET 10 Desktop Runtime most PCs have, and Setup installs it too; if it's missing,
  Windows offers the download). Copy text now talks to Windows' OCR engine directly instead of through a 24 MB
  Microsoft bridge, which also brings the installer down from 8 MB to **5 MB**.

### New
- **OneOCR for Copy text (Windows).** Settings > Capturing > Text recognition now offers a second engine: OneOCR, the
  one inside Windows 11's Snipping Tool. It reads handwriting and tricky text better than Windows' classic OCR. One
  click copies it from your own Snipping Tool (its folder is locked, so Cometsnap keeps a copy in its data folder), or
  choose a folder that holds `oneocr.dll`, `oneocr.onemodel` and `onnxruntime.dll`. Cometsnap never ships Microsoft's
  files. Windows OCR stays the default, and if OneOCR can't run, Windows OCR quietly reads instead. Thanks to the Reddit
  user who suggested it, and to the people who worked out how to call OneOCR (b1tg/win11-oneocr, AuroraWright/oneocr,
  wangfu91/oneocr-rs). If Snipping Tool isn't installed, Settings says so and offers a Microsoft Store button.
- **Copy text is quicker to use (Windows and Mac).** The text goes straight to the clipboard and no text window opens
  anymore, not even when you click the Copied card.

## v1.6.0 — 29 November 2026

### New
- **QR code maker.** A fifth button in the tray's top row (and "Create a QR code…" in the menu) opens a full QR code
  studio. Put in a link or any text, a Wi-Fi login (phones join without typing the password), a contact card, an
  email, a text message, a phone number or a map location. Then make it yours: 8 dot shapes (rounded, dots, fluid,
  classy, diamond, lines, sparkles…), 6 corner frames and 6 centers, one color or a linear or radial gradient, eyes
  in their own colors, a colored, gradient or see-through background with rounded corners, a logo in the middle
  (28 built-in icons, the Cometsnap logo or your own picture, in its own colors or recolored, on a plate or not) and
  a frame with a caption like "SCAN ME". Eight ready-made looks to start from. The preview is scan-checked as you go
  and warns you when a design gets hard to read. Copy it, drag it into any app, or save it as PNG (up to 4096 px) or
  SVG, sharp at any size for print. A link on your clipboard is filled in for you, and everything is kept for next
  time. On Windows, macOS and Linux.

## v1.5.0 — 29 November 2026

### New
- **Minimal mode.** Prefer a quiet tool to a space theme? Switch on Minimal mode in Settings (or in the tray menu) and
  Cometsnap goes clean and neutral: graphite colors, the system font and plain words ("Connect steps" instead of
  "Constellation", "Settings" instead of "Mission control"). No comet flying into the tray, no starry header, no meteor
  showers, seasonal looks or secret codes. The tray icon and a tiny mark at the bottom of the panel become a small
  neon outline of the comet, with "cometsnap" written small. Every feature stays exactly the same, on Windows, macOS
  and Linux. It's off by default and switches back any time.

### Better
- **Credits for the open source parts.** Every download now carries THIRD-PARTY-NOTICES.txt, which names each
  open source library and font Cometsnap is built with, with its full license. You'll find it next to Cometsnap.exe
  after Setup, inside the Mac app and in the Linux AppImage and .deb, and the About box points to it.

### Fixed
- **The Copied card stays fully on screen.** After a capture the card could run past the right edge (half the Edit
  button and the close ✕ cut off), most of all with two screens or once the Text, Style and QR buttons showed up.
  It now measures itself and sits in the bottom-right corner of the screen you are working on, whatever its size,
  your scaling or the buttons it shows, on Windows, macOS and Linux. The color picker's card too.

## v1.4.0 — 28 November 2026

### New
- **Share-ready style, your way.** Make screenshots look the way they do in social posts, and build the look
  yourself in the new **Style studio** with a big live preview: rounded or square corners, a border in any color,
  a drop shadow you move pixel by pixel (left, right, up, down) with its own blur, opacity and color, a laser line
  or neon glow in any color, and a backdrop (one color, a gradient, the capture blurred behind itself, or deep space
  with stars). Turn each part on or off and mix them freely, or start from Clean, Showcase, Frosted, Neon, Laser,
  Comet or Polaroid. Three switches decide where it applies: **Style on copy** (clipboard), **Style on export**
  (saved files and what you drag out of the tray) and **Style per shot**, a ✨ button on the Copied card that
  styles just that capture. Copy and export stay raw by default, so capture is as instant as ever. Windows, macOS and Linux.
- **QR codes, spotted for you.** Just capture as usual: when there's a QR code in the screenshot, the Copied card
  shows **Copy QR** (puts what the code holds on the clipboard) and, for web links, **Open link**. The screenshot
  itself is copied and saved exactly as before, and nothing opens on its own. Want only the code? Ctrl+Alt+Q
  (⌘⇧1 on macOS, or the tray menu) scans an area and copies the code right away, barcodes too (EAN, UPC, Code 128,
  Data Matrix and more). Everything is read offline. Turn the spotting off in Settings. Windows, macOS and Linux.
- **One-click updates, on every platform.** Once a day Cometsnap quietly asks GitHub whether a new version
  is out. If there is one, a small card says "Cometsnap 1.4 is here" with what the new version brings, in your
  language, plus **Update now**, **Later** and **Skip this version**. Nothing installs without your click.
  - **Windows (installed):** one click downloads the small installer, checks it, installs it and restarts Cometsnap.
    Your settings stay. The portable exe gets a download link instead.
  - **macOS:** Cometsnap downloads the new .dmg and opens it: drag Cometsnap into Applications and choose Replace.
  - **Linux:** the AppImage updates itself and restarts. A .deb install gets the download link.
  - Settings has a new **Updates** section: switch the daily check off, or press **Check now**.
- Release pages now also carry the macOS and Linux downloads next to the Windows ones.

### Improved
- **A quick mission briefing on first launch.** The "Replace your old screen capture" window now also explains
  Cometsnap in four short lines (press, let go and it's copied and saved, click the Copied card to edit, find
  your snaps in the tray) plus the handy shortcuts: video, GIF, copy text and the color picker. It shows the
  keys you actually have, on Windows, macOS and Linux, in all 8 languages.

### Fixed
- **Windows: the first capture after a long break could get stuck on one screen.** Another app (a game, a
  remote desktop window, the sign-in screen after sleep) sometimes left the mouse pointer locked to one screen.
  Cometsnap now frees it as soon as capture opens. Print Screen is also caught more reliably after the PC
  wakes up, so it no longer falls through to Snipping Tool.

## v1.3.1 — 28 November 2026

### Fixed
- **Windows: Cometsnap 1.3.0 installed with Setup closed right after starting.** It starts again, and every
  build is now launched once in CI before it ships.

## v1.3.0 — 28 November 2026

### New
- **Change any shortcut, on every platform.** Settings has a shortcut editor on Windows, macOS and Linux:
  click a shortcut and press the new keys.
- **Name your captures your way.** A file name pattern with tags such as `{date}`, `{time}`, `{year}`,
  `{month}`, `{day}`, `{hour}`, `{minute}`, `{second}` and `{counter}`. A `/` makes a subfolder.
  The default keeps the old names.
- **Where captures go.** Choose PNG or JPG, ask where to save each time, or open every capture straight
  in the editor. The clipboard copy still happens instantly, before anything else.
- **Capture colors.** Pick the look of the capture screen in Settings: Comet blue, Sun yellow, Terracotta,
  Flame orange or Stardust, with a live preview.
- **Color picker** (Win+Shift+C, ⌘⇧6 on macOS, Super+Shift+C on Linux): click any pixel and its color lands
  on the clipboard as `#RRGGBB` (Shift+click for `rgb(...)`). In any capture, **C** copies the color under the cursor.

### Smaller download (Windows)
- The installer is now about **6 MB** instead of 62 MB. It only downloads the free Microsoft .NET Desktop Runtime
  if your PC doesn't have it yet.
- The portable exe is compressed: about **83 MB** instead of 238 MB.
- Cometsnap now runs on .NET 10 (Microsoft ended support for .NET 8 in November 2026).

### Fixed
- **Windows:** on two screens, the first capture after a quiet spell could feel stuck on one screen.
  The first drag is now always caught, and Cometsnap stays warm in the background at no cost.
- **macOS:** the first-launch notes now lead with a one-line Terminal fix that opens the app normally,
  without the Privacy & Security detour.

## v1.2.0 — 27 November 2026

### Improved
- **Scrolling capture, reworked:** start any capture, drag over the part that scrolls and, while still
  holding the button, scroll with the wheel. Cometsnap glues one tall image; let go to finish, Esc cancels.
  Sticky headers and footers appear only once.

## v1.1.0 — 27 November 2026

### New
- **Copy text (OCR)** on Windows, macOS and Linux: drag over any text on screen and it lands on the clipboard.
  It runs offline, nothing is uploaded.
- **Scrolling capture** on Windows, macOS and Linux: one tall image of a long page.
- **Pick several captures** in the tray panel (Ctrl+click, Shift+click, a box or Ctrl+A) and drag them out
  together into Explorer, Outlook, Teams or Slack. Copy and Delete work on the whole selection.

### macOS
- **Painless install:** a one-line Terminal install, and the app offers to move itself into Applications
  so the screen permission sticks.
- **Really takes over the screenshot shortcuts:** ⌘⇧3, ⌘⇧4 and ⌘⇧5 switch over at once, survive logout and
  come back to macOS if you untick the option.

## v1.0.0 — 26 November 2026

The first release, on Windows, macOS and Linux.

- **Instant capture:** Print Screen freezes the screen, hover to grab a window or drag any area.
  The moment you let go it's copied and saved.
- **Magnifier loupe** with pixel grid, size and color, which dodges your cursor.
- **Editor:** arrows, boxes, text, speech bubbles, highlighter, numbered steps, blur, spotlight and crop.
  Shapes stay editable.
- **Tray panel** with your last 30 captures: click to copy, double-click to edit, drag into any app.
- **Screen recording:** MP4 with sound and microphone, or an animated GIF, with trim and cut afterwards.
- **Replace your old capture tool:** the first run offers to take over Print Screen from Snipping Tool and friends.
- **Settings window** and **8 languages:** English, French, German, Italian, Spanish, Portuguese,
  Simplified Chinese and Hindi.
- **Little delights:** a comet trail into the tray, milestone meteor showers, seasonal comets, Constellation
  mode and a secret for anyone who knows ↑ ↑ ↓ ↓ ← → ← → B A.
- Installer and portable exe for Windows (x64 and ARM64), a universal DMG for macOS, AppImage and .deb for Linux.
