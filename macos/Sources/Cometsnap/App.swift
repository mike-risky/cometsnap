import AppKit
import CometsnapCore

@main
enum CometsnapMain {
    static func main() {
        let app = NSApplication.shared
        let controller = AppController()
        app.delegate = controller
        app.setActivationPolicy(.accessory)
        app.run()
    }
}

struct HotkeyDisplay {
    let capture: String
    let video: String
    let gif: String
    var text = "⌘⇧9"
    var scrolling = "⌘⇧0"
    var color = "⌘⇧6"
    var qr = "⌘⇧1"
}

/// Owns everything: settings, the menu bar item, the flyout, capture, recording and editors.
final class AppController: NSObject, NSApplicationDelegate {
    let paths = AppPaths.standard
    private(set) var settings = AppSettings()
    private(set) var recentItems: [RecentItem] = []

    private(set) var statusItem: StatusItemController!
    private(set) var flyout: FlyoutPanel!
    private(set) var capture: CaptureController!
    private(set) var recorder: Recorder!
    private(set) var scrolling: ScrollingCapture!
    private var textWindows: [TextWindow] = []
    private var reading = false
    private(set) var editCard: EditCard!
    private var editors: [EditorWindow] = []
    private var trimmers: [TrimWindow] = []
    private var settingsWindow: SettingsWindow?
    private var welcome: WelcomeWindow?
    /// The daily update check and the "Cometsnap X is here" card.
    private(set) var updater: Updater!

    var capturesDirectory: URL { paths.capturesDirectory(settings) }

    var hotkeyDisplay: HotkeyDisplay {
        let changed = settings.hotkeys[HotkeyAction.capture.rawValue] != nil
        return HotkeyDisplay(capture: settings.takeOverSystemShortcut && !changed ? "⌘⇧4" : settings.hotkey(.capture).display,
                             video: settings.hotkey(.video).display, gif: settings.hotkey(.gif).display,
                             text: settings.hotkey(.text).display, scrolling: settings.hotkey(.scrolling).display,
                             color: settings.hotkey(.color).display, qr: settings.hotkey(.qr).display)
    }

    /// While Settings listens for new keys, the app's own shortcuts must not catch them.
    func pauseHotkeys() { HotkeyCenter.shared.unregisterAll() }

    /// The {counter} value the next saved capture will get.
    var nextNameCounter: Int { max(0, settings.nameCounter) + 1 }

    /// Uses up a {counter} value (only when the name pattern has one) and returns it.
    func takeNameCounter() -> Int {
        let next = nextNameCounter
        if FileNamePattern.usesCounter(settings.fileNamePattern) { update { $0.nameCounter = next } }
        return next
    }

    /// A free path for a new capture, under the user's name pattern and format.
    func nextCaptureURL() -> URL {
        SnapNaming.nextFreeURL(root: capturesDirectory, date: Date(), pattern: settings.fileNamePattern,
                               ext: SnapNaming.fileExtension(for: settings.imageFormat), counter: takeNameCounter())
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        try? FileManager.default.createDirectory(at: paths.dataDirectory, withIntermediateDirectories: true)
        Log.file = paths.logFile
        settings = AppSettings.load(from: paths.settingsFile)
        CaptureLook.use(settings.captureTheme)
        L.use(settings.language)
        useMinimalLook(settings.minimalMode)
        Theme.registerFonts()
        NSApp.appearance = NSAppearance(named: .darkAqua)
        if MoveToApplications.offerIfNeeded() { return }
        buildMainMenu()

        capture = CaptureController(app: self)
        recorder = Recorder(app: self)
        scrolling = ScrollingCapture(app: self)
        statusItem = StatusItemController(app: self)
        flyout = FlyoutPanel(app: self)
        editCard = makeEditCard()

        try? FileManager.default.createDirectory(at: capturesDirectory, withIntermediateDirectories: true)
        refreshRecent()
        // Re-apply the takeover: the live switch ends at logout, and macOS updates can reset it.
        if settings.takeOverSystemShortcut { SystemShortcuts.setBuiltInShortcuts(enabled: false) }
        registerHotkeys()
        ScreenGrabber.shared.prewarm()
        Log.info("Cometsnap \(Bundle.main.shortVersion) started")

        if !settings.snapCountSeeded { seedSnapCount() }
        // A new season can start while Cometsnap runs.
        Timer.scheduledTimer(withTimeInterval: 3600, repeats: true) { [weak self] _ in self?.statusItem.refreshIcon() }

        updater = Updater(app: self)
        updater.start()

        if !settings.firstRunDone { showWelcome() }
    }

    func applicationWillTerminate(_ notification: Notification) {
        if recorder?.isRecording == true { recorder.stop() }
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        toggleFlyout()
        return false
    }

    // MARK: settings

    func update(_ change: (inout AppSettings) -> Void) {
        let old = settings
        change(&settings)
        settings.save(to: paths.settingsFile)
        CaptureLook.use(settings.captureTheme)
        if old.takeOverSystemShortcut != settings.takeOverSystemShortcut {
            SystemShortcuts.setBuiltInShortcuts(enabled: !settings.takeOverSystemShortcut)
            registerHotkeys()
        } else if old.hotkeys != settings.hotkeys {
            registerHotkeys()
            statusItem.refreshIcon()
        }
        if old.seasonalLooks != settings.seasonalLooks { statusItem.refreshIcon() }
        if old.capturesFolder != settings.capturesFolder {
            try? FileManager.default.createDirectory(at: capturesDirectory, withIntermediateDirectories: true)
            capturesChanged()
        }
    }

    private func makeEditCard() -> EditCard {
        let card = EditCard()
        card.onEdit = { [weak self] url, image, scale in self?.openEditor(url: url, image: image, scale: scale) }
        card.onOpen = { [weak self] url in self?.openTrimmer(url) }
        card.onText = { [weak self] image, scale in self?.copyText(image, scale: scale, from: nil) }
        card.onCopyCode = { text in Clipboard.copyText(text) }
        card.onOpenLink = { link in if let safe = CodeLinks.linkOf(link), let url = URL(string: safe) { NSWorkspace.shared.open(url) } }
        card.onShowText = { [weak self] text in self?.showText(text) }
        card.onStyle = { [weak self] url, raw, scale in self?.styleOneShot(url: url, raw: raw, scale: scale) }
        return card
    }

    /// The ✨ button of the Copied card: styles this one capture, copies it and saves it beside
    /// the original ("name-styled.png"), which stays untouched.
    func styleOneShot(url: URL?, raw: CGImage, scale: CGFloat) {
        let settings = self.settings
        let style = settings.snapStyle
        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            guard let styled = SnapStyler.apply(raw, style: style, scale: Double(scale)) else { return }
            var target: URL?
            var failure: Error?
            if let url {
                if settings.styleOnExport {
                    target = url // the saved file is styled already
                } else {
                    let t = StyledFiles.styledURL(url)
                    do { try PNG.writeImage(styled, to: t); target = t } catch { failure = error }
                }
            }
            DispatchQueue.main.async {
                guard let self else { return }
                Clipboard.copy(styled, scale: scale)
                if target != nil && !settings.styleOnExport { self.capturesChanged() }
                self.editCard.showStyled(raw: raw, styled: styled, url: target, copied: true)
                if let failure { self.report(failure) }
            }
        }
    }

    /// A new language applies right away: the panel, the card and Settings are rebuilt.
    /// Open editors keep theirs until they close.
    func languageChanged() {
        L.use(settings.language)
        Log.info("language: \(L.language)")
        rebuildShell()
    }

    /// Minimal mode on or off, right away: plain colors, fonts and wording, no animations or
    /// celebrations, and the neon outline in the menu bar. Open editors keep their look until they close.
    func minimalChanged() {
        useMinimalLook(settings.minimalMode)
        Log.info("minimal mode: \(settings.minimalMode)")
        rebuildShell()
    }

    private func useMinimalLook(_ on: Bool) {
        L.plain = on
        Theme.minimal = on
        AnnotationRenderer.plainSteps = on
    }

    /// Rebuilds the panel, the Copied card and Settings (after a language or look change).
    private func rebuildShell() {
        flyout.hide()
        flyout = FlyoutPanel(app: self)
        editCard.orderOut(nil)
        editCard = makeEditCard()
        if let old = settingsWindow {
            let origin = old.frame.origin
            settingsWindow = SettingsWindow(app: self)
            settingsWindow?.setFrameOrigin(origin)
            settingsWindow?.reload()
            settingsWindow?.makeKeyAndOrderFront(nil)
            old.orderOut(nil)
            DispatchQueue.main.asyncAfter(deadline: .now() + 1) { _ = old } // let its last event finish
        }
        statusItem.refreshIcon()
    }

    func registerHotkeys() {
        let hk = HotkeyCenter.shared
        hk.unregisterAll()
        let region: () -> Void = { [weak self] in
            guard let self else { return }
            if self.recorder.isRecording { self.recorder.stop() } else { self.capture.startRegion() }
        }
        hk.register(settings.hotkey(.capture), action: region)
        hk.register(.captureF13, action: region)
        if settings.takeOverSystemShortcut {
            // Give macOS a moment to release the shortcut after the change.
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.8) { [weak self] in
                hk.register(.captureCmdShift4, action: region)
                hk.register(.fullscreenCmdShift3, action: { self?.capture.captureFullscreen() })
                hk.register(.panelCmdShift5, action: { self?.toggleFlyout() })
            }
        }
        let video: () -> Void = { [weak self] in self?.recorder.toggleRegion(format: .mp4) }
        let gif: () -> Void = { [weak self] in self?.recorder.toggleRegion(format: .gif) }
        hk.register(settings.hotkey(.video), action: video)
        hk.register(.videoShiftF13, action: video)
        hk.register(settings.hotkey(.gif), action: gif)
        hk.register(.gifCtrlShiftF13, action: gif)
        hk.register(settings.hotkey(.text), action: { [weak self] in self?.capture.startTextCapture() })
        hk.register(settings.hotkey(.scrolling), action: { [weak self] in self?.scrolling.start() })
        hk.register(settings.hotkey(.color), action: { [weak self] in self?.capture.startColorPicker() })
        hk.register(settings.hotkey(.qr), action: { [weak self] in self?.capture.startQrCapture() })
    }

    // MARK: copy text (OCR)

    /// Reads the text in an image with Vision and puts it on the clipboard; the card shows what was found.
    func copyText(_ image: CGImage, scale: CGFloat, from rect: CGRect?) {
        guard !reading else { return }
        reading = true
        let card = settings.showEditCard ? editCard : nil
        card?.showReading(image: image, scale: scale)
        Task { @MainActor in
            defer { self.reading = false }
            do {
                let outcome = try await TextReader.read(image)
                Log.info("ocr: \(outcome.lines) lines, \(outcome.text.count) characters")
                if outcome.found { Clipboard.copyText(outcome.text) }
                if let card { card.showText(outcome.text, lines: outcome.lines) }
                if outcome.found, let rect, self.settings.cometAnimation, self.settings.playful {
                    CometFlight.fly(from: rect, to: self.statusItem.buttonFrame, image: image)
                }
            } catch {
                card?.orderOut(nil)
                self.report(error)
            }
        }
    }

    // MARK: scan a QR code

    /// Finds a QR code (or barcode) in an image with Vision, offline, and copies what it holds.
    /// A web link gets an "Open link" button on the card; it is never opened on its own.
    func scanCode(_ image: CGImage, scale: CGFloat, from rect: CGRect?) {
        guard !reading else { return }
        reading = true
        let card = settings.showEditCard ? editCard : nil
        card?.showScanning(image: image, scale: scale)
        Task { @MainActor in
            defer { self.reading = false }
            do {
                let codes = try await CodeReader.read(image)
                Log.info("qr: \(codes.count) code(s)")
                let text = codes.isEmpty ? nil : codes.map(\.text).joined(separator: "\n")
                if let text { Clipboard.copyText(text) }
                if let card {
                    card.showCode(text, format: codes.first?.format, link: CodeLinks.linkOf(codes.first?.text))
                } else if let text {
                    Log.info("qr copied: \(text.prefix(40))")
                }
                if text != nil, let rect, self.settings.cometAnimation, self.settings.playful {
                    CometFlight.fly(from: rect, to: self.statusItem.buttonFrame, image: image)
                }
            } catch {
                card?.orderOut(nil)
                self.report(error)
            }
        }
    }

    func showText(_ text: String) {
        let w = TextWindow(text: text)
        textWindows.append(w)
        NotificationCenter.default.addObserver(forName: NSWindow.willCloseNotification, object: w, queue: .main) { [weak self] _ in
            DispatchQueue.main.async { self?.textWindows.removeAll { $0 === w } }
        }
        NSApp.activate()
        w.makeKeyAndOrderFront(nil)
    }

    // MARK: captures

    func refreshRecent() {
        let root = capturesDirectory
        DispatchQueue.global(qos: .userInitiated).async {
            let items = RecentCaptures.scan(root: root)
            DispatchQueue.main.async {
                self.recentItems = items
                self.flyout.markDirty()
            }
        }
    }

    func capturesChanged() { refreshRecent() }

    // MARK: playful touches

    /// Counts a snap; round numbers and the first snap of a month get a tiny celebration.
    func countSnap() {
        var event: SnapEvent?
        update { event = SnapMilestones.record(&$0, now: Date()) }
        guard settings.celebrations, settings.playful, let event else { return }
        var delay: TimeInterval = 0.9 // after the comet has landed
        if let month = event.finishedMonth {
            let n = SnapMilestones.formatted(month.count)
            celebrate(after: delay, meteors: 14, title: month.count == 1 ? L.t("You captured 1 snap") : L.f("You captured {0} snaps", n),
                      subtitle: L.f("in {0}. New month, new snaps!", month.title))
            delay += 3.4
        }
        if let n = event.milestone {
            celebrate(after: delay, meteors: 22, title: "✦ " + SnapMilestones.title(n), subtitle: L.t("Thanks for snapping with Cometsnap."))
        }
    }

    /// A small meteor shower above the corner where the Copied card sits. Never during a capture.
    private func celebrate(after delay: TimeInterval, meteors: Int, title: String, subtitle: String, tries: Int = 0) {
        DispatchQueue.main.asyncAfter(deadline: .now() + delay) { [weak self] in
            guard let self else { return }
            if self.capture.isBusy || self.recorder.isRecording {
                if tries < 20 { self.celebrate(after: 1, meteors: meteors, title: title, subtitle: subtitle, tries: tries + 1) }
                return
            }
            let vf = NSScreen.underMouse.visibleFrame
            let area = CGRect(x: vf.maxX - 392, y: vf.minY + 112, width: 380, height: 250)
            MeteorShower.play(over: area, meteors: meteors, duration: 3, title: title, subtitle: subtitle)
        }
    }

    /// ↑ ↑ ↓ ↓ ← → ← → B A in the menu bar panel.
    func meteorShowerEasterEgg() {
        guard !capture.isBusy else { return }
        guard settings.playful else { return }
        Log.info("Konami code: meteor shower")
        let vf = NSScreen.underMouse.visibleFrame
        MeteorShower.play(over: vf, meteors: 70, duration: 3.6, title: "☄ " + L.t("METEOR SHOWER") + " ☄",
                          subtitle: L.t("You found the secret. Make a wish!"), captionAtBottom: false)
    }

    /// First run with milestones: start from the snaps already in the captures folder, silently.
    private func seedSnapCount() {
        let root = capturesDirectory
        DispatchQueue.global(qos: .utility).async { [weak self] in
            var dates: [Date] = []
            let fm = FileManager.default
            if let e = fm.enumerator(at: root, includingPropertiesForKeys: [.contentModificationDateKey], options: [.skipsHiddenFiles]) {
                for case let u as URL in e where MediaKind.of(u) == .image && u.lastPathComponent.hasPrefix(SnapNaming.snapPrefix) {
                    dates.append((try? u.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate) ?? Date())
                }
            }
            DispatchQueue.main.async {
                self?.update { SnapMilestones.seed(&$0, existing: dates, now: Date()) }
            }
        }
    }

    func open(_ url: URL) {
        if MediaKind.of(url) == .image { openEditor(url: url) } else { NSWorkspace.shared.open(url) }
    }

    func openCapturesFolder() {
        try? FileManager.default.createDirectory(at: capturesDirectory, withIntermediateDirectories: true)
        NSWorkspace.shared.open(capturesDirectory)
    }

    func openEditor(url: URL?, image: CGImage? = nil, scale: CGFloat? = nil) {
        if let url, let existing = editors.first(where: { $0.url == url }) {
            NSApp.activate()
            existing.makeKeyAndOrderFront(nil)
            return
        }
        let e = EditorWindow(app: self, url: url, image: image, scale: scale)
        editors.append(e)
        e.present()
    }

    func editorClosed(_ e: EditorWindow) {
        editors.removeAll { $0 === e }
    }

    /// Opens a recording (MP4 or GIF) in the trimmer.
    func openTrimmer(_ url: URL) {
        hidePanels()
        if let existing = trimmers.first(where: { $0.url == url }) {
            NSApp.activate()
            existing.makeKeyAndOrderFront(nil)
            return
        }
        Task { @MainActor in
            guard let t = await TrimWindow.open(app: self, url: url) else { return }
            self.trimmers.append(t)
            t.present()
        }
    }

    func trimmerClosed(_ t: TrimWindow) {
        trimmers.removeAll { $0 === t }
    }

    // MARK: panels

    func toggleFlyout() {
        flyout.toggle(near: statusItem.buttonFrame)
    }

    func hidePanels() {
        flyout?.hide()
    }

    /// The newest capture, unstyled, and its scale: the Style studio can preview on it.
    var lastRawCapture: (CGImage, CGFloat)?
    private var styleStudio: StyleStudioWindow?

    /// The Style studio (one at a time): builds the share-ready look with a live preview.
    func showStyleStudio() {
        hidePanels()
        if styleStudio == nil || styleStudio?.isVisible == false {
            styleStudio = StyleStudioWindow(app: self)
            styleStudio?.onChange = { [weak self] in self?.settingsWindow?.reload() }
        }
        NSApp.activate()
        styleStudio?.makeKeyAndOrderFront(nil)
    }

    private var qrMaker: QrMakerWindow?

    /// The QR code maker (one at a time).
    func showQrMaker() {
        hidePanels()
        if qrMaker == nil || qrMaker?.isVisible == false { qrMaker = QrMakerWindow(app: self) }
        NSApp.activate()
        qrMaker?.makeKeyAndOrderFront(nil)
    }

    func showSettings() {
        hidePanels()
        if settingsWindow == nil { settingsWindow = SettingsWindow(app: self) }
        settingsWindow?.reload()
        NSApp.activate()
        settingsWindow?.makeKeyAndOrderFront(nil)
    }

    func showWelcome() {
        if welcome == nil { welcome = WelcomeWindow(app: self) }
        NSApp.activate()
        welcome?.center()
        welcome?.makeKeyAndOrderFront(nil)
    }

    func welcomeDone() {
        welcome?.orderOut(nil)
        welcome = nil
    }

    func showAbout() {
        hidePanels()
        NSApp.activate()
        let credits = NSAttributedString(string: L.t("Free, fun and snappy screenshots and recordings.") + "\n" + L.t("MIT licensed") + " · github.com/mike-risky/cometsnap",
                                         attributes: [.font: Theme.ui(11), .foregroundColor: NSColor.secondaryLabelColor])
        NSApp.orderFrontStandardAboutPanel(options: [.credits: credits, .applicationIcon: Theme.logo])
    }

    // MARK: errors and permission

    func report(_ error: Error) {
        if let ce = error as? CaptureError, case .noPermission = ce { showPermissionHelp(); return }
        Log.info("error: \(error.localizedDescription)")
        NSApp.activate()
        let a = NSAlert()
        a.messageText = L.t("Cometsnap hit a snag")
        a.informativeText = error.localizedDescription
        a.runModal()
    }

    func showPermissionHelp() {
        hidePanels()
        NSApp.activate()
        let a = NSAlert()
        a.icon = Theme.logo
        a.messageText = L.t("Allow Cometsnap to see your screen")
        a.informativeText = L.t("macOS asks once. In System Settings › Privacy & Security › Screen & System Audio Recording, turn on Cometsnap. macOS then asks to quit and reopen it: click “Quit & Reopen”.")
        a.addButton(withTitle: L.t("Open System Settings"))
        a.addButton(withTitle: L.t("Later"))
        if a.runModal() == .alertFirstButtonReturn { ScreenGrabber.requestPermission() }
    }

    func relaunch() {
        let path = Bundle.main.bundlePath
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/sh")
        p.arguments = ["-c", "sleep 1; /usr/bin/open \"\(path)\""]
        try? p.run()
        NSApp.terminate(nil)
    }

    // MARK: menu (not shown for a menu bar app, but gives text fields and the editor their shortcuts)

    private func buildMainMenu() {
        let main = NSMenu()
        let appItem = NSMenuItem()
        let appMenu = NSMenu()
        appMenu.addItem(withTitle: "About Cometsnap", action: #selector(aboutAction), keyEquivalent: "").target = self
        appMenu.addItem(withTitle: "Settings…", action: #selector(settingsAction), keyEquivalent: ",").target = self
        appMenu.addItem(.separator())
        appMenu.addItem(withTitle: "Quit Cometsnap", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        appItem.submenu = appMenu
        main.addItem(appItem)

        let editItem = NSMenuItem()
        let edit = NSMenu(title: "Edit")
        edit.addItem(withTitle: "Undo", action: Selector(("undo:")), keyEquivalent: "z")
        let redo = edit.addItem(withTitle: "Redo", action: Selector(("redo:")), keyEquivalent: "z")
        redo.keyEquivalentModifierMask = [.command, .shift]
        edit.addItem(.separator())
        edit.addItem(withTitle: "Cut", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        edit.addItem(withTitle: "Copy", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        edit.addItem(withTitle: "Paste", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        edit.addItem(withTitle: "Select All", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        editItem.submenu = edit
        main.addItem(editItem)

        let windowItem = NSMenuItem()
        let window = NSMenu(title: "Window")
        window.addItem(withTitle: "Close", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w")
        windowItem.submenu = window
        main.addItem(windowItem)
        NSApp.mainMenu = main
    }

    @objc private func aboutAction() { showAbout() }
    @objc private func settingsAction() { showSettings() }
}

extension EditorWindow {
    @objc func undo(_ sender: Any?) { canvas.undo() }
    @objc func redo(_ sender: Any?) { canvas.redo() }
    @objc func copy(_ sender: Any?) { performCopyAndClose() }
}

extension Bundle {
    var shortVersion: String { infoDictionary?["CFBundleShortVersionString"] as? String ?? "dev" }
}
