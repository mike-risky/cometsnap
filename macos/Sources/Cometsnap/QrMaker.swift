import AppKit
import CometsnapCore
import UniformTypeIdentifiers

/// The QR code maker: what the code says (a link, Wi-Fi, a contact card...), then its whole look
/// (dot and eye shapes, colors and gradients, a logo in the middle, a frame with a caption), with a
/// big live preview that is scan-checked as you go. Copy, save as PNG or SVG, or drag it out.
/// Everything is kept for next time. Same controls as the Windows and Linux windows.
final class QrMakerWindow: NSWindow {
    private unowned let app: AppController
    private var design: QrDesign
    private var content: QrContent
    private var exportSize: Int
    private let preview = QrDragImageView()
    private let check = NSTextField(wrappingLabelWithString: "")
    private let note = NSTextField(wrappingLabelWithString: "")
    private let controls = NSStackView()
    private var version = 0
    private var pending: DispatchWorkItem?
    private var empty = false
    private var prefilled: String?
    /// Keeps the closure targets of the controls alive (AppKit holds targets weakly).
    private var targets: [AnyObject] = []

    private let contentBody = QrMakerWindow.column()
    private let colorBody = QrMakerWindow.column()
    private let backBody = QrMakerWindow.column()
    private let logoBody = QrMakerWindow.column()
    private let frameBody = QrMakerWindow.column()

    init(app: AppController) {
        self.app = app
        design = app.settings.qrDesign
        content = app.settings.qrContent
        exportSize = app.settings.qrExportSize
        super.init(contentRect: CGRect(x: 0, y: 0, width: 1120, height: 800), styleMask: [.titled, .closable, .resizable, .miniaturizable],
                   backing: .buffered, defer: false)
        if design.frameText == "SCAN ME" { design.frameText = L.t("SCAN ME") }
        prefillFromClipboard()
        title = L.t("QR code maker")
        appearance = NSAppearance(named: .darkAqua)
        backgroundColor = Theme.night
        isReleasedWhenClosed = false
        minSize = NSSize(width: 820, height: 560)
        center()
        build()
        render()
    }

    /// A link on the clipboard is most likely what the code should say: start with it.
    private func prefillFromClipboard() {
        guard let raw = NSPasteboard.general.string(forType: .string) else { return }
        let text = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty, text.count <= 2000, !text.contains("\n"),
              let url = URL(string: text), url.scheme == "http" || url.scheme == "https", url.host != nil else { return }
        if content.kind == "text" && content.text == text { return }
        content.kind = "text"
        content.text = text
        prefilled = text
    }

    // MARK: layout

    private func build() {
        let heading = NSTextField(labelWithString: L.t("QR code maker").uppercased())
        heading.font = Theme.display(24)
        heading.textColor = Theme.yellow
        let intro = Self.hint(L.t("Type what the code should say, then make it yours. The preview is scan-checked as you go. Everything is kept for next time."), width: 560)

        preview.imageScaling = .scaleProportionallyUpOrDown
        preview.translatesAutoresizingMaskIntoConstraints = false
        preview.toolTip = L.t("Drag the code into any app")
        preview.onDrag = { [weak self] event in self?.dragCode(event) }
        let frame = QrCheckerView()
        frame.translatesAutoresizingMaskIntoConstraints = false
        frame.addSubview(preview)
        NSLayoutConstraint.activate([
            preview.leadingAnchor.constraint(equalTo: frame.leadingAnchor, constant: 28),
            preview.trailingAnchor.constraint(equalTo: frame.trailingAnchor, constant: -28),
            preview.topAnchor.constraint(equalTo: frame.topAnchor, constant: 28),
            preview.bottomAnchor.constraint(equalTo: frame.bottomAnchor, constant: -28),
        ])

        check.font = Theme.ui(13, .medium)
        check.preferredMaxLayoutWidth = 560
        note.font = Theme.ui(12)
        note.textColor = Theme.muted
        note.preferredMaxLayoutWidth = 560

        let actions = NSStackView(views: [
            actionButton(L.t("Copy"), primary: true, tip: L.t("Copy the picture (⌘C)")) { [weak self] in self?.copyPng() },
            actionButton(L.t("Save PNG…"), primary: false, tip: L.t("Save as a picture (⌘S)")) { [weak self] in self?.save("png") },
            actionButton(L.t("Save SVG…"), primary: false, tip: L.t("Sharp at any size: for print and design apps")) { [weak self] in self?.save("svg") },
            actionButton(L.t("Copy SVG"), primary: false, tip: L.t("Copy the SVG code (Figma, web pages)")) { [weak self] in self?.copySvg() },
        ])
        actions.spacing = 8

        let sizeLabel = NSTextField(labelWithString: L.t("PNG size"))
        sizeLabel.font = Theme.ui(12)
        sizeLabel.textColor = Theme.muted
        var sizeChips: [(QrChip, Int)] = []
        for px in [512, 1024, 2048, 4096] {
            let chip = QrChip(title: "\(px) px") { [weak self] in
                guard let self else { return }
                self.exportSize = px
                sizeChips.forEach { $0.0.selected = $0.1 == px }
                self.app.update { $0.qrExportSize = px }
            }
            chip.selected = exportSize == px
            sizeChips.append((chip, px))
        }
        let sizes = NSStackView(views: [sizeLabel] + sizeChips.map { $0.0 })
        sizes.spacing = 6

        let left = NSStackView(views: [heading, intro, frame, check, note, actions, sizes])
        left.orientation = .vertical
        left.alignment = .leading
        left.spacing = 8
        left.setCustomSpacing(14, after: intro)
        left.setCustomSpacing(12, after: note)
        left.edgeInsets = NSEdgeInsets(top: 22, left: 24, bottom: 22, right: 24)
        left.translatesAutoresizingMaskIntoConstraints = false
        frame.widthAnchor.constraint(equalTo: left.widthAnchor, constant: -48).isActive = true
        frame.setContentHuggingPriority(.defaultLow, for: .vertical)
        frame.setContentCompressionResistancePriority(.defaultLow, for: .vertical)

        controls.orientation = .vertical
        controls.alignment = .leading
        controls.spacing = 8
        controls.edgeInsets = NSEdgeInsets(top: 18, left: 20, bottom: 28, right: 20)
        controls.translatesAutoresizingMaskIntoConstraints = false
        let scroll = NSScrollView()
        scroll.drawsBackground = true
        scroll.backgroundColor = Theme.surface
        scroll.hasVerticalScroller = true
        scroll.translatesAutoresizingMaskIntoConstraints = false
        let doc = FlippedView()
        doc.translatesAutoresizingMaskIntoConstraints = false
        doc.addSubview(controls)
        scroll.documentView = doc
        NSLayoutConstraint.activate([
            controls.leadingAnchor.constraint(equalTo: doc.leadingAnchor),
            controls.trailingAnchor.constraint(equalTo: doc.trailingAnchor),
            controls.topAnchor.constraint(equalTo: doc.topAnchor),
            controls.bottomAnchor.constraint(equalTo: doc.bottomAnchor),
            doc.widthAnchor.constraint(equalTo: scroll.contentView.widthAnchor),
        ])

        let root = NSView()
        root.addSubview(left)
        root.addSubview(scroll)
        NSLayoutConstraint.activate([
            left.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            left.topAnchor.constraint(equalTo: root.topAnchor),
            left.bottomAnchor.constraint(equalTo: root.bottomAnchor),
            left.trailingAnchor.constraint(equalTo: scroll.leadingAnchor),
            scroll.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            scroll.topAnchor.constraint(equalTo: root.topAnchor),
            scroll.bottomAnchor.constraint(equalTo: root.bottomAnchor),
            scroll.widthAnchor.constraint(equalToConstant: 470),
        ])
        contentView = root
        buildControls()
    }

    private func actionButton(_ title: String, primary: Bool, tip: String, _ click: @escaping () -> Void) -> NSView {
        let b = SpaceButton(title: title, symbol: nil, fill: primary ? Theme.terracotta : nil, fontSize: 13, tip: tip)
        b.onClick = click
        b.translatesAutoresizingMaskIntoConstraints = false
        b.heightAnchor.constraint(equalToConstant: 34).isActive = true
        b.widthAnchor.constraint(greaterThanOrEqualToConstant: b.fittingSize.width + 24).isActive = true
        return b
    }

    // MARK: names (written out so the translation check sees them)

    static func kindName(_ kind: String) -> String {
        switch kind {
        case "wifi": return L.t("Wi-Fi")
        case "contact": return L.t("Contact card")
        case "email": return L.t("Email")
        case "sms": return L.t("Text message")
        case "phone": return L.t("Phone call")
        case "location": return L.t("Location")
        default: return L.t("Link or text")
        }
    }

    static func shapeName(_ id: String) -> String {
        switch id {
        case "square": return L.t("Square")
        case "rounded": return L.t("Rounded")
        case "dots": return L.t("Dots")
        case "fluid": return L.t("Fluid")
        case "classy": return L.t("Classy")
        case "diamond": return L.t("Diamond")
        case "lines": return L.t("Lines")
        case "stars": return L.t("Sparkles")
        case "circle": return L.t("Circle")
        case "leaf": return L.t("Leaf")
        case "soft": return L.t("Soft")
        case "octagon": return L.t("Octagon")
        default: return id
        }
    }

    static func presetName(_ id: String) -> String {
        switch id {
        case "classic": return L.t("Classic")
        case "soft": return L.t("Soft")
        case "comet": return L.t("Comet")
        case "sunset": return L.t("Sunset")
        case "neon": return L.t("Neon")
        case "ocean": return L.t("Ocean")
        case "candy": return L.t("Candy")
        case "ink": return L.t("Ink")
        default: return id
        }
    }

    static func iconName(_ icon: QrIcon) -> String {
        if QrIcons.isBrand(icon.id) { return icon.name }
        switch icon.id {
        case "link": return L.t("Link")
        case "web": return L.t("Website")
        case "wifi": return L.t("Wi-Fi")
        case "email": return L.t("Email")
        case "phone": return L.t("Phone")
        case "chat": return L.t("Message")
        case "location": return L.t("Location")
        case "heart": return L.t("Heart")
        case "star": return L.t("Star")
        case "play": return L.t("Video")
        case "music": return L.t("Music")
        case "camera": return L.t("Camera")
        case "shop": return L.t("Shop")
        case "calendar": return L.t("Calendar")
        case "person": return L.t("Contact")
        case "ticket": return L.t("Ticket")
        case "gift": return L.t("Gift")
        case "coffee": return L.t("Coffee")
        case "food": return L.t("Food")
        case "home": return L.t("Home")
        case "rocket": return L.t("Rocket")
        default: return icon.name
        }
    }

    // MARK: controls

    private func buildControls() {
        controls.arrangedSubviews.forEach { $0.removeFromSuperview() }
        targets.removeAll()

        add(section(L.t("What's in it")))
        add(contentBody)
        buildContent()

        add(section(L.t("Start from")))
        add(Self.hint(L.t("A starting point. Then change anything below. Your logo and caption stay.")))
        add(flow(QrPresets.all.map { p in
            QrChip(title: Self.presetName(p.id)) { [weak self] in
                guard let self else { return }
                self.design = QrPresets.apply(p.id, to: self.design)
                self.buildControls()
                self.changed()
            }
        }))

        add(section(L.t("Dots")))
        add(tiles(QrShapes.dots, design.dotShape, showEye: false, set: { $0.dotShape = $1 }) { id in
            var d = QrDesign(); d.dotShape = id; d.eyeFrameShape = "square"; d.eyeBallShape = "square"; return d
        })
        add(slider(L.t("Dot size"), 60, 100, design.dotScale, unit: "%") { $0.dotScale = $1 })

        add(section(L.t("Corner eyes")))
        add(Self.hint(L.t("The three big squares phones look for first. Outer frame:")))
        add(tiles(QrShapes.eyeFrames, design.eyeFrameShape, showEye: true, set: { $0.eyeFrameShape = $1 }) { id in
            var d = QrDesign(); d.eyeFrameShape = id; d.eyeBallShape = "square"; d.dotShape = "square"; return d
        })
        add(Self.hint(L.t("Center:")))
        add(tiles(QrShapes.eyeBalls, design.eyeBallShape, showEye: true, set: { $0.eyeBallShape = $1 }) { id in
            var d = QrDesign(); d.eyeBallShape = id; d.eyeFrameShape = "square"; d.dotShape = "square"; return d
        })

        add(section(L.t("Colors")))
        add(colorBody)
        buildColors()

        add(section(L.t("Background")))
        add(backBody)
        buildBack()

        add(section(L.t("Logo in the middle")))
        add(logoBody)
        buildLogo()

        add(section(L.t("Frame and caption")))
        add(frameBody)
        buildFrame()

        add(section(L.t("Error correction")))
        var eccChips: [(QrChip, String)] = []
        for (id, name) in [("auto", L.t("Automatic")), ("L", "L 7%"), ("M", "M 15%"), ("Q", "Q 25%"), ("H", "H 30%")] {
            let chip = QrChip(title: name) { [weak self] in
                guard let self else { return }
                self.design.errorCorrection = id
                eccChips.forEach { $0.0.selected = $0.1 == id }
                self.changed()
            }
            chip.selected = design.errorCorrection == id
            eccChips.append((chip, id))
        }
        add(flow(eccChips.map { $0.0 }))
        add(Self.hint(L.t("How much of the code can be hidden or damaged and still scan. Higher means more dots. Automatic picks H with a logo, M without.")))
    }

    /// Chips that set one value and rebuild a part of the controls.
    private func choice(_ options: [(String, String)], _ current: String, rebuild: @escaping () -> Void, _ set: @escaping (String) -> Void) -> NSView {
        flow(options.map { id, name in
            let chip = QrChip(title: name) { [weak self] in
                set(id)
                rebuild()
                self?.changed()
            }
            chip.selected = current == id
            return chip
        })
    }

    private func buildContent() {
        let body = contentBody
        body.arrangedSubviews.forEach { $0.removeFromSuperview() }
        let rebuild: () -> Void = { [weak self] in self?.buildContent() }
        body.addArrangedSubview(choice(QrContent.kinds.map { ($0, Self.kindName($0)) }, content.kind, rebuild: rebuild) { [weak self] in self?.content.kind = $0 })
        func field(_ title: String, _ value: String, multiline: Bool = false, focus: Bool = false, _ set: @escaping (inout QrContent, String) -> Void) {
            body.addArrangedSubview(textField(title, value, multiline: multiline, focus: focus) { [weak self] v in
                guard let self else { return }
                set(&self.content, v)
            })
        }
        let c = content
        switch c.kind {
        case "wifi":
            field(L.t("Network name"), c.wifiName) { $0.wifiName = $1 }
            body.addArrangedSubview(indented(choice([("WPA", "WPA / WPA2 / WPA3"), ("WEP", "WEP"), ("nopass", L.t("No password"))], c.wifiSecurity, rebuild: rebuild) { [weak self] in self?.content.wifiSecurity = $0 }))
            if c.wifiSecurity != "nopass" { field(L.t("Password"), c.wifiPassword) { $0.wifiPassword = $1 } }
            body.addArrangedSubview(toggle(L.t("Hidden network"), c.wifiHidden) { [weak self] in self?.content.wifiHidden = $0 })
            body.addArrangedSubview(Self.hint(L.t("Phones join the network when they scan it. No typing.")))
        case "contact":
            field(L.t("First name"), c.firstName) { $0.firstName = $1 }
            field(L.t("Last name"), c.lastName) { $0.lastName = $1 }
            field(L.t("Company"), c.organization) { $0.organization = $1 }
            field(L.t("Job title"), c.jobTitle) { $0.jobTitle = $1 }
            field(L.t("Phone"), c.phone) { $0.phone = $1 }
            field(L.t("Email"), c.email) { $0.email = $1 }
            field(L.t("Website"), c.website) { $0.website = $1 }
            field(L.t("Address"), c.address) { $0.address = $1 }
            body.addArrangedSubview(Self.hint(L.t("Phones offer to save the contact when they scan it.")))
        case "email":
            field(L.t("To"), c.emailTo) { $0.emailTo = $1 }
            field(L.t("Subject"), c.emailSubject) { $0.emailSubject = $1 }
            field(L.t("Message"), c.emailBody, multiline: true) { $0.emailBody = $1 }
        case "sms":
            field(L.t("Phone number"), c.phoneNumber) { $0.phoneNumber = $1 }
            field(L.t("Message"), c.smsBody, multiline: true) { $0.smsBody = $1 }
        case "phone":
            field(L.t("Phone number"), c.phoneNumber) { $0.phoneNumber = $1 }
        case "location":
            field(L.t("Latitude"), c.latitude) { $0.latitude = $1 }
            field(L.t("Longitude"), c.longitude) { $0.longitude = $1 }
            body.addArrangedSubview(Self.hint(L.t("For example 46.2044 and 6.1432. Opens in the phone's map app.")))
        default:
            field("", c.text, multiline: true, focus: true) { $0.text = $1 }
            body.addArrangedSubview(Self.hint(L.t("A link opens in the browser when scanned. Any other text is shown as is.")))
        }
    }

    private func buildColors() {
        let body = colorBody
        body.arrangedSubviews.forEach { $0.removeFromSuperview() }
        let rebuild: () -> Void = { [weak self] in self?.buildColors() }
        let d = design
        body.addArrangedSubview(choice([("solid", L.t("One color")), ("linear", L.t("Gradient")), ("radial", L.t("Radial gradient"))], d.fillMode, rebuild: rebuild) { [weak self] in self?.design.fillMode = $0 })
        body.addArrangedSubview(colorRow(d.fillMode == "solid" ? L.t("Color") : L.t("First color"), d.color) { $0.color = $1 })
        if d.fillMode != "solid" { body.addArrangedSubview(colorRow(L.t("Second color"), d.color2) { $0.color2 = $1 }) }
        if d.fillMode == "linear" { body.addArrangedSubview(slider(L.t("Angle"), 0, 359, d.gradientAngle, unit: "°") { $0.gradientAngle = $1 }) }
        body.addArrangedSubview(Self.hint(L.t("Dark on light scans best. Keep the gradient's colors both dark enough.")))
        body.addArrangedSubview(toggle(L.t("Eyes in their own colors"), d.customEyeColors) { [weak self] on in
            self?.design.customEyeColors = on
            self?.buildColors()
        })
        if d.customEyeColors {
            body.addArrangedSubview(colorRow(L.t("Frame"), d.eyeFrameColor) { $0.eyeFrameColor = $1 })
            body.addArrangedSubview(colorRow(L.t("Center"), d.eyeBallColor) { $0.eyeBallColor = $1 })
        }
    }

    private func buildBack() {
        let body = backBody
        body.arrangedSubviews.forEach { $0.removeFromSuperview() }
        let rebuild: () -> Void = { [weak self] in self?.buildBack() }
        let d = design
        body.addArrangedSubview(choice([("color", L.t("Color")), ("gradient", L.t("Gradient")), ("none", L.t("See-through"))], d.backgroundMode, rebuild: rebuild) { [weak self] in self?.design.backgroundMode = $0 })
        if d.backgroundMode != "none" {
            body.addArrangedSubview(colorRow(d.backgroundMode == "gradient" ? L.t("Top color") : L.t("Color"), d.background) { $0.background = $1 })
        }
        if d.backgroundMode == "gradient" { body.addArrangedSubview(colorRow(L.t("Bottom color"), d.background2) { $0.background2 = $1 }) }
        if d.backgroundMode == "none" { body.addArrangedSubview(Self.hint(L.t("PNG and SVG keep it see-through. Put it on a light surface so it scans."))) }
        body.addArrangedSubview(slider(L.t("Rounded corners"), 0, 50, d.backgroundRadius, unit: "%") { $0.backgroundRadius = $1 })
        body.addArrangedSubview(slider(L.t("Margin"), 0, 10, d.quietZone, unit: L.t("sq.")) { $0.quietZone = $1 })
        body.addArrangedSubview(Self.hint(L.t("Scanners like an empty margin around the code (3 or 4 squares).")))
    }

    private func buildLogo() {
        let body = logoBody
        body.arrangedSubviews.forEach { $0.removeFromSuperview() }
        let rebuild: () -> Void = { [weak self] in self?.buildLogo() }
        let d = design
        var tiles: [NSView] = []
        tiles.append(logoTile(text: "∅", tip: L.t("No logo"), selected: d.logoKind == "none") { [weak self] in
            self?.design.logoKind = "none"; rebuild(); self?.changed()
        })
        tiles.append(logoTile(image: Theme.logo, tip: "Cometsnap", selected: d.logoKind == "cometsnap") { [weak self] in
            guard let self else { return }
            self.design.logoKind = "cometsnap"
            if self.design.logoColorMode == "match" { self.design.logoColorMode = "original" }
            rebuild(); self.changed()
        })
        tiles.append(logoTile(symbol: "photo", tip: L.t("Your picture…"), selected: d.logoKind == "file") { [weak self] in self?.pickPicture() })
        for icon in QrIcons.all {
            tiles.append(logoTile(image: Self.glyph(icon.path), tip: Self.iconName(icon), selected: d.logoKind == "icon" && d.logoIcon == icon.id) { [weak self] in
                guard let self else { return }
                self.design.logoKind = "icon"
                self.design.logoIcon = icon.id
                if self.design.logoColorMode == "original" { self.design.logoColorMode = "match" }
                rebuild(); self.changed()
            })
        }
        body.addArrangedSubview(flow(tiles, spacing: 6))
        if d.logoKind == "file" {
            body.addArrangedSubview(Self.hint(FileManager.default.fileExists(atPath: d.logoFile)
                ? (d.logoFile as NSString).lastPathComponent : L.t("Pick a PNG, JPG, BMP or GIF file.")))
        }
        guard d.logoKind != "none" else { return }

        body.addArrangedSubview(slider(L.t("Size"), 10, 30, d.logoSize, unit: "%") { $0.logoSize = $1 })
        var modes: [(String, String)] = []
        if d.logoKind != "icon" { modes.append(("original", L.t("Original colors"))) }
        modes.append(("match", L.t("Like the code")))
        modes.append(("color", L.t("One color")))
        body.addArrangedSubview(choice(modes, d.normalized().logoColorMode, rebuild: rebuild) { [weak self] in self?.design.logoColorMode = $0 })
        if d.normalized().logoColorMode == "color" { body.addArrangedSubview(colorRow(L.t("Logo color"), d.logoColor) { $0.logoColor = $1 }) }

        let plateTitle = NSTextField(labelWithString: L.t("Plate behind the logo"))
        plateTitle.font = Theme.ui(13)
        plateTitle.textColor = .white
        body.addArrangedSubview(plateTitle)
        body.addArrangedSubview(choice([("none", L.t("None")), ("square", L.t("Square")), ("rounded", L.t("Rounded")), ("circle", L.t("Circle"))], d.logoPlate, rebuild: rebuild) { [weak self] in self?.design.logoPlate = $0 })
        if d.logoPlate != "none" {
            body.addArrangedSubview(slider(L.t("Space around"), 0, 40, d.logoPadding, unit: "%") { $0.logoPadding = $1 })
        } else {
            body.addArrangedSubview(toggle(L.t("Clear the dots behind it"), d.clearBehindLogo) { [weak self] in self?.design.clearBehindLogo = $0 })
        }
        body.addArrangedSubview(Self.hint(L.t("A logo hides some dots: the code then uses the strongest error correction so it still scans.")))
    }

    private func buildFrame() {
        let body = frameBody
        body.arrangedSubviews.forEach { $0.removeFromSuperview() }
        let rebuild: () -> Void = { [weak self] in self?.buildFrame() }
        let d = design
        body.addArrangedSubview(choice([("none", L.t("None")), ("box", L.t("Box")), ("banner", L.t("Banner")), ("pill", L.t("Pill"))], d.frameKind, rebuild: rebuild) { [weak self] in self?.design.frameKind = $0 })
        guard d.frameKind != "none" else { return }
        body.addArrangedSubview(textField(L.t("Caption"), d.frameText) { [weak self] in self?.design.frameText = $0 })
        let ideas = [L.t("SCAN ME"), L.t("Free Wi-Fi"), L.t("Menu"), L.t("Follow us"), L.t("Pay here")].map { text in
            QrChip(title: text) { [weak self] in
                self?.design.frameText = text
                rebuild()
                self?.changed()
            }
        }
        body.addArrangedSubview(indented(flow(ideas)))
        body.addArrangedSubview(colorRow(L.t("Frame color"), d.frameColor) { $0.frameColor = $1 })
        body.addArrangedSubview(colorRow(L.t("Text color"), d.frameTextColor) { $0.frameTextColor = $1 })
    }

    // MARK: building blocks

    private func add(_ v: NSView) { controls.addArrangedSubview(v) }

    private static func column() -> NSStackView {
        let s = NSStackView()
        s.orientation = .vertical
        s.alignment = .leading
        s.spacing = 8
        return s
    }

    private func section(_ text: String) -> NSView {
        let t = NSTextField(labelWithString: text.uppercased())
        t.font = Theme.heading(13)
        t.textColor = Theme.muted
        let wrap = NSStackView(views: [t])
        wrap.edgeInsets = NSEdgeInsets(top: 12, left: 0, bottom: 0, right: 0)
        return wrap
    }

    static func hint(_ text: String, width: CGFloat = 420) -> NSTextField {
        let h = NSTextField(wrappingLabelWithString: text)
        h.font = Theme.ui(11)
        h.textColor = Theme.muted
        h.preferredMaxLayoutWidth = width
        return h
    }

    /// Lays views out in rows that wrap, like a flow of chips.
    private func flow(_ views: [NSView], width: CGFloat = 425, spacing: CGFloat = 6) -> NSView {
        let rows = Self.column()
        rows.spacing = spacing
        var row: [NSView] = []
        var used: CGFloat = 0
        func push() {
            guard !row.isEmpty else { return }
            let r = NSStackView(views: row)
            r.spacing = spacing
            rows.addArrangedSubview(r)
            row = []
            used = 0
        }
        for v in views {
            let w = v.fittingSize.width
            if !row.isEmpty && used + spacing + w > width { push() }
            used += (row.isEmpty ? 0 : spacing) + w
            row.append(v)
        }
        push()
        return rows
    }

    private func indented(_ v: NSView) -> NSView {
        let pad = NSView()
        pad.translatesAutoresizingMaskIntoConstraints = false
        pad.widthAnchor.constraint(equalToConstant: 104).isActive = true
        let row = NSStackView(views: [pad, v])
        row.alignment = .top
        row.spacing = 8
        return row
    }

    /// An on/off chip.
    private func toggle(_ title: String, _ value: Bool, _ set: @escaping (Bool) -> Void) -> NSView {
        var on = value
        let chip = QrChip(title: (on ? "✓ " : "") + title) {}
        chip.onClick = { [weak self, weak chip] in
            on.toggle()
            chip?.setLabel((on ? "✓ " : "") + title)
            chip?.selected = on
            set(on)
            self?.changed()
        }
        chip.selected = on
        return chip
    }

    /// A labelled text box; every keystroke updates the code.
    private func textField(_ title: String, _ value: String, multiline: Bool = false, focus: Bool = false, _ set: @escaping (String) -> Void) -> NSView {
        let field = NSTextField(string: value)
        field.font = Theme.ui(13)
        field.translatesAutoresizingMaskIntoConstraints = false
        if multiline {
            field.usesSingleLineMode = false
            field.cell?.wraps = true
            field.cell?.isScrollable = false
            field.lineBreakMode = .byWordWrapping
            field.heightAnchor.constraint(equalToConstant: 72).isActive = true
        }
        field.widthAnchor.constraint(equalToConstant: title.isEmpty ? 425 : 313).isActive = true
        let watcher = QrFieldWatcher(multiline: multiline) { [weak self] text in
            set(text)
            self?.changed()
        }
        field.delegate = watcher
        targets.append(watcher)
        if focus { DispatchQueue.main.async { [weak self, weak field] in if let field { self?.makeFirstResponder(field) } } }
        guard !title.isEmpty else { return field }
        let label = NSTextField(labelWithString: title)
        label.font = Theme.ui(12)
        label.textColor = .white
        label.lineBreakMode = .byTruncatingTail
        label.toolTip = title
        label.translatesAutoresizingMaskIntoConstraints = false
        label.widthAnchor.constraint(equalToConstant: 104).isActive = true
        let row = NSStackView(views: [label, field])
        row.spacing = 8
        row.alignment = multiline ? .top : .centerY
        return row
    }

    /// A labelled slider with a number box: drag, or type any value in range.
    private func slider(_ title: String, _ lo: Int, _ hi: Int, _ value: Int, unit: String,
                        _ set: @escaping (inout QrDesign, Int) -> Void) -> NSView {
        let label = NSTextField(labelWithString: title)
        label.font = Theme.ui(12)
        label.textColor = .white
        label.lineBreakMode = .byTruncatingTail
        label.widthAnchor.constraint(equalToConstant: 104).isActive = true
        let s = NSSlider(value: Double(value), minValue: Double(lo), maxValue: Double(hi), target: nil, action: nil)
        s.isContinuous = true
        s.widthAnchor.constraint(equalToConstant: 190).isActive = true
        let field = NSTextField(string: "\(value)")
        field.alignment = .right
        field.font = Theme.ui(12)
        field.widthAnchor.constraint(equalToConstant: 48).isActive = true
        let formatter = NumberFormatter()
        formatter.minimum = NSNumber(value: lo)
        formatter.maximum = NSNumber(value: hi)
        formatter.allowsFloats = false
        field.formatter = formatter
        let u = NSTextField(labelWithString: unit)
        u.font = Theme.ui(11)
        u.textColor = Theme.muted
        let apply: (Int) -> Void = { [weak self] n in
            guard let self else { return }
            set(&self.design, min(hi, max(lo, n)))
            self.changed()
        }
        let sliderTarget = BlockTarget { [weak s, weak field] in
            guard let s, let field else { return }
            let n = Int(s.doubleValue.rounded())
            field.stringValue = "\(n)"
            apply(n)
        }
        let fieldTarget = BlockTarget { [weak s, weak field] in
            guard let s, let field, let n = Int(field.stringValue) else { return }
            let v = min(hi, max(lo, n))
            s.doubleValue = Double(v)
            field.stringValue = "\(v)"
            apply(v)
        }
        s.target = sliderTarget; s.action = #selector(BlockTarget.fire)
        field.target = fieldTarget; field.action = #selector(BlockTarget.fire)
        let row = NSStackView(views: [label, s, field, u])
        row.spacing = 8
        targets += [sliderTarget, fieldTarget]
        return row
    }

    /// A color: the macOS color well (every color there is), a hex box and quick palette dots.
    private func colorRow(_ title: String, _ value: String, _ set: @escaping (inout QrDesign, String) -> Void) -> NSView {
        let label = NSTextField(labelWithString: title)
        label.font = Theme.ui(12)
        label.textColor = .white
        label.widthAnchor.constraint(equalToConstant: 104).isActive = true
        let well = NSColorWell()
        well.widthAnchor.constraint(equalToConstant: 44).isActive = true
        well.heightAnchor.constraint(equalToConstant: 24).isActive = true
        well.color = NSColor(hex: StyleColors.parse(value, 0xFFFFFF))
        well.toolTip = L.t("Any color")
        let field = NSTextField(string: StyleColors.normalize(value, "#FFFFFF"))
        field.font = NSFont.monospacedSystemFont(ofSize: 12, weight: .regular)
        field.widthAnchor.constraint(equalToConstant: 80).isActive = true

        let apply: (String) -> Void = { [weak self, weak well, weak field] text in
            guard let self, let rgb = StyleColors.tryParse(text) else { return }
            let hex = StyleColors.hex(rgb)
            field?.stringValue = hex
            well?.color = NSColor(hex: rgb)
            set(&self.design, hex)
            self.changed()
        }
        let wellTarget = BlockTarget { [weak well] in
            guard let c = well?.color.usingColorSpace(.sRGB) else { return }
            func b(_ v: CGFloat) -> UInt32 { UInt32(min(255, max(0, (v * 255).rounded()))) }
            apply(StyleColors.hex(b(c.redComponent) << 16 | b(c.greenComponent) << 8 | b(c.blueComponent)))
        }
        let fieldTarget = BlockTarget { [weak field] in
            guard let field else { return }
            if StyleColors.tryParse(field.stringValue) != nil { apply(field.stringValue) }
        }
        well.target = wellTarget; well.action = #selector(BlockTarget.fire)
        field.target = fieldTarget; field.action = #selector(BlockTarget.fire)

        var dotTargets: [BlockTarget] = []
        let dots: [NSView] = StyleColors.palette.map { hex in
            let t = BlockTarget { apply(hex) }
            dotTargets.append(t)
            let b = NSButton(image: Self.dot(NSColor(hex: StyleColors.parse(hex, 0))), target: t, action: #selector(BlockTarget.fire))
            b.isBordered = false
            b.toolTip = hex
            return b
        }
        let top = NSStackView(views: [label, well, field])
        top.spacing = 8
        let indent = NSView()
        indent.widthAnchor.constraint(equalToConstant: 104).isActive = true
        let palette = NSStackView(views: [indent] + dots)
        palette.spacing = 5
        let stack = NSStackView(views: [top, palette])
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 6
        targets += [wellTarget, fieldTarget] + dotTargets
        return stack
    }

    private static func dot(_ color: NSColor) -> NSImage {
        NSImage(size: NSSize(width: 18, height: 18), flipped: false) { r in
            color.setFill()
            let p = NSBezierPath(ovalIn: r.insetBy(dx: 1, dy: 1))
            p.fill()
            NSColor(white: 1, alpha: 0.35).setStroke()
            p.lineWidth = 1
            p.stroke()
            return true
        }
    }

    /// A built-in icon as a small white picture for its tile.
    private static func glyph(_ path: String) -> NSImage {
        NSImage(size: NSSize(width: 22, height: 22), flipped: true) { r in
            guard let ctx = NSGraphicsContext.current?.cgContext else { return false }
            ctx.scaleBy(x: r.width / 24, y: r.height / 24)
            ctx.addPath(QrIconPath.parse(path))
            ctx.setFillColor(NSColor.white.cgColor)
            ctx.fillPath(using: .winding)
            return true
        }
    }

    private static var tileMatrix: QrMatrix?

    /// A row of picture tiles, one per shape, drawn by the real renderer on a little sample code.
    private func tiles(_ ids: [String], _ current: String, showEye: Bool, set: @escaping (inout QrDesign, String) -> Void,
                       sample: (String) -> QrDesign) -> NSView {
        if Self.tileMatrix == nil { Self.tileMatrix = QrPictures.encode("COMETSNAP", "L") }
        var all: [(QrShapeTile, String)] = []
        for id in ids {
            var image: NSImage?
            if let m = Self.tileMatrix {
                var d = sample(id)
                d.color = "#EEF1FF"
                d.backgroundMode = "none"
                d.quietZone = 1
                let (px, l) = QrArt.render(m, d, width: 230)
                // The top-left corner: an eye, or a patch of dots next to it.
                let s = l.module
                let crop = showEye ? CGRect(x: 0, y: 0, width: s * 9, height: s * 9) : CGRect(x: s * 8, y: s * 8, width: s * 9, height: s * 9)
                if let cg = QrPictures.image(px)?.cropping(to: crop.integral) {
                    image = NSImage(cgImage: cg, size: NSSize(width: 46, height: 46))
                }
            }
            let tile = QrShapeTile(image: image, title: Self.shapeName(id)) { [weak self] in
                guard let self else { return }
                set(&self.design, id)
                all.forEach { $0.0.selected = $0.1 == id }
                self.changed()
            }
            tile.selected = id == current
            all.append((tile, id))
        }
        return flow(all.map { $0.0 }, spacing: 8)
    }

    private func logoTile(text: String? = nil, image: NSImage? = nil, symbol: String? = nil, tip: String, selected: Bool,
                          _ click: @escaping () -> Void) -> NSView {
        let tile = QrLogoTile(click)
        tile.toolTip = tip
        tile.selected = selected
        if let text {
            let t = NSTextField(labelWithString: text)
            t.font = Theme.ui(18)
            t.textColor = Theme.muted
            tile.put(t)
        } else if let symbol, let img = NSImage(systemSymbolName: symbol, accessibilityDescription: tip) {
            let iv = NSImageView(image: img.withSymbolConfiguration(.init(pointSize: 17, weight: .medium)) ?? img)
            iv.contentTintColor = .white
            tile.put(iv)
        } else if let image {
            let iv = NSImageView(image: image)
            iv.imageScaling = .scaleProportionallyUpOrDown
            iv.translatesAutoresizingMaskIntoConstraints = false
            iv.widthAnchor.constraint(equalToConstant: 24).isActive = true
            iv.heightAnchor.constraint(equalToConstant: 24).isActive = true
            tile.put(iv)
        }
        return tile
    }

    private func pickPicture() {
        let panel = NSOpenPanel()
        panel.title = L.t("Pick a logo")
        panel.allowedContentTypes = [.png, .jpeg, .bmp, .gif, .tiff, .ico, .heic, .webP]
        panel.allowsMultipleSelection = false
        if FileManager.default.fileExists(atPath: design.logoFile) {
            panel.directoryURL = URL(fileURLWithPath: design.logoFile).deletingLastPathComponent()
        }
        panel.beginSheetModal(for: self) { [weak self] resp in
            guard let self else { return }
            guard resp == .OK, let url = panel.url else {
                if FileManager.default.fileExists(atPath: self.design.logoFile) {
                    self.design.logoKind = "file"
                    self.buildLogo()
                    self.changed()
                }
                return
            }
            self.design.logoFile = url.path
            self.design.logoKind = "file"
            self.design.logoColorMode = "original"
            self.buildControls()
            self.changed()
        }
    }

    // MARK: render

    /// Debounced: re-render and save a moment after the last change.
    private func changed() {
        pending?.cancel()
        let work = DispatchWorkItem { [weak self] in
            guard let self else { return }
            let d = self.design, c = self.content
            self.app.update { $0.qrDesign = d; $0.qrContent = c }
            self.render()
        }
        pending = work
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.06, execute: work)
    }

    override func close() {
        if let p = pending, !p.isCancelled { p.perform(); p.cancel() }
        super.close()
    }

    /// The text that goes in the code, the encoded squares, and whether it's a stand-in sample.
    private func encode(_ d: QrDesign) -> (matrix: QrMatrix?, payload: String, sample: Bool) {
        var payload = content.payload()
        let sample = payload.isEmpty
        if sample { payload = "https://cometsnap.com" }
        return (QrPictures.encode(payload, d.effectiveErrorCorrection), payload, sample)
    }

    /// Renders off the main thread, then scan-checks it; only the newest one is shown.
    private func render() {
        version += 1
        let v = version
        let d = design.normalized()
        let (encoded, payload, sample) = encode(d)
        empty = sample
        preview.alphaValue = sample ? 0.35 : 1
        guard let matrix = encoded else {
            preview.image = nil
            showCheck(false, L.t("Too much for one QR code. Make the text shorter (a QR code holds about 2,900 letters)."))
            note.stringValue = ""
            return
        }
        let logo = QrPictures.logo(d)
        if d.logoKind == "file" && logo == nil { note.stringValue = L.t("The picture can't be read. Pick a PNG, JPG, BMP or GIF file.") }
        let info = L.f("{0} x {0} squares · error correction {1}", "\(matrix.size)", d.effectiveErrorCorrection)
        let filled = prefilled != nil && content.kind == "text" && content.text == prefilled
        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            let (px, layout) = QrArt.render(matrix, d, width: 640, logo: logo)
            DispatchQueue.main.async {
                guard let self, v == self.version else { return }
                let image = QrPictures.finish(px, layout, d)
                self.preview.image = image.map { NSImage(cgImage: $0, size: NSSize(width: $0.width, height: $0.height)) }
                self.note.stringValue = sample ? L.t("Type something in \"What's in it\" to make your code.")
                    : filled ? L.t("Filled in with the link on your clipboard.") + " · " + info : info
                if sample { self.check.stringValue = ""; return }
                guard let image, let flat = QrPictures.onWhite(image) else { return }
                Task { [weak self] in
                    let codes = (try? await CodeReader.read(flat)) ?? []
                    await MainActor.run {
                        guard let self, v == self.version else { return }
                        let ok = codes.contains { $0.text == payload }
                        self.showCheck(ok, ok ? L.t("Scans fine")
                            : L.t("Hard to scan. Try more contrast, a smaller logo, plainer eyes or a higher error correction."))
                    }
                }
            }
        }
    }

    private func showCheck(_ ok: Bool, _ text: String) {
        check.stringValue = (ok ? "✓ " : "⚠ ") + text
        check.textColor = ok ? NSColor(hex: 0x34C759) : Theme.flame
    }

    // MARK: export

    /// The finished code at the export size, or nil (nothing typed yet, or too long).
    private func final() -> CGImage? {
        let d = design.normalized()
        let (encoded, _, sample) = encode(d)
        guard let matrix = encoded, !sample else {
            showCheck(false, sample ? L.t("Type something in \"What's in it\" first.") : L.t("Too much for one QR code. Make the text shorter (a QR code holds about 2,900 letters)."))
            return nil
        }
        let (px, layout) = QrArt.render(matrix, d, width: exportSize, logo: QrPictures.logo(d))
        return QrPictures.finish(px, layout, d)
    }

    private func finalSvg() -> String? {
        let d = design.normalized()
        let (encoded, _, sample) = encode(d)
        guard let matrix = encoded, !sample else { _ = final(); return nil }
        return QrArt.svg(matrix, d, width: exportSize, logo: QrPictures.svgLogo(d))
    }

    private func copyPng() {
        guard let image = final() else { return }
        Clipboard.copy(image, scale: 1)
        flash(L.t("Copied! Paste it anywhere."))
    }

    private func copySvg() {
        guard let svg = finalSvg() else { return }
        Clipboard.copyText(svg)
        flash(L.t("SVG code copied."))
    }

    private func save(_ kind: String) {
        if empty { _ = final(); return }
        let panel = NSSavePanel()
        panel.title = L.t("Save QR code")
        panel.allowedContentTypes = kind == "svg" ? [.svg] : [.png]
        panel.canCreateDirectories = true
        panel.directoryURL = app.capturesDirectory
        panel.nameFieldStringValue = suggestedName() + "." + kind
        panel.beginSheetModal(for: self) { [weak self] resp in
            guard let self, resp == .OK, let url = panel.url else { return }
            do {
                if kind == "svg" {
                    guard let svg = self.finalSvg() else { return }
                    try svg.write(to: url, atomically: true, encoding: .utf8)
                } else {
                    guard let image = self.final() else { return }
                    try PNG.write(image, to: url)
                }
                self.flash(L.f("Saved: {0}", url.lastPathComponent))
            } catch {
                Log.info("QR save failed: \(error.localizedDescription)")
                self.showCheck(false, L.t("Could not save the file.") + " " + error.localizedDescription)
            }
        }
    }

    private func dragCode(_ event: NSEvent) {
        guard !empty, let image = final(), let png = PNG.data(image) else { return }
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("Cometsnap", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let url = dir.appendingPathComponent(suggestedName() + ".png")
        do { try png.write(to: url, options: .atomic) } catch { return }
        let item = NSDraggingItem(pasteboardWriter: url as NSURL)
        let side = min(preview.bounds.width, preview.bounds.height, 180)
        let p = preview.convert(event.locationInWindow, from: nil)
        item.setDraggingFrame(CGRect(x: p.x - side / 2, y: p.y - side / 2, width: side, height: side),
                              contents: NSImage(cgImage: image, size: NSSize(width: side, height: side)))
        preview.beginDraggingSession(with: [item], event: event, source: preview)
    }

    /// "qr-cometsnap.com", "qr-wifi-HomeNet"... or a date.
    private func suggestedName() -> String {
        let c = content
        let part: String
        switch c.kind {
        case "wifi": part = "wifi-" + c.wifiName
        case "contact": part = (c.firstName + " " + c.lastName).trimmingCharacters(in: .whitespaces)
        case "email": part = c.emailTo
        case "sms", "phone": part = c.phoneNumber
        case "location": part = "location"
        default: part = URL(string: c.text.trimmingCharacters(in: .whitespacesAndNewlines))?.host ?? ""
        }
        let bad = CharacterSet(charactersIn: "/\\:*?\"<>|").union(.whitespacesAndNewlines)
        var clean = String(part.unicodeScalars.map { bad.contains($0) ? "-" : Character($0) })
            .trimmingCharacters(in: CharacterSet(charactersIn: "-"))
        if clean.count > 40 { clean = String(clean.prefix(40)) }
        if !clean.isEmpty { return "qr-" + clean }
        let f = DateFormatter()
        f.dateFormat = "yyyy-MM-dd-HHmmss"
        return "qr-" + f.string(from: Date())
    }

    private func flash(_ text: String) {
        showCheck(true, text)
        DispatchQueue.main.asyncAfter(deadline: .now() + 2.2) { [weak self] in self?.render() }
    }

    // MARK: keys

    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        let flags = event.modifierFlags.intersection(.deviceIndependentFlagsMask)
        if flags == .command, let key = event.charactersIgnoringModifiers?.lowercased() {
            if key == "s" { save("png"); return true }
            if key == "c", !(firstResponder is NSText) { copyPng(); return true }
        }
        return super.performKeyEquivalent(with: event)
    }

    override func cancelOperation(_ sender: Any?) { close() }
}

// MARK: - small views

/// Watches a text box: every keystroke goes to the closure. Return adds a line in a multi-line box.
private final class QrFieldWatcher: NSObject, NSTextFieldDelegate {
    private let multiline: Bool
    private let changed: (String) -> Void
    init(multiline: Bool, _ changed: @escaping (String) -> Void) { self.multiline = multiline; self.changed = changed }

    func controlTextDidChange(_ obj: Notification) {
        guard let field = obj.object as? NSTextField else { return }
        changed(field.stringValue)
    }

    func control(_ control: NSControl, textView: NSTextView, doCommandBy selector: Selector) -> Bool {
        guard multiline, selector == #selector(NSResponder.insertNewline(_:)) else { return false }
        textView.insertNewlineIgnoringFieldEditor(nil)
        return true
    }
}

/// A rounded pill button that can show as chosen.
final class QrChip: NSButton {
    var onClick: (() -> Void)?
    var selected = false { didSet { paint() } }

    convenience init(title: String, _ handler: @escaping () -> Void) {
        self.init(frame: .zero)
        onClick = handler
        isBordered = false
        wantsLayer = true
        layer?.cornerRadius = 13
        layer?.borderWidth = 1
        setButtonType(.momentaryChange)
        target = self
        action = #selector(clicked)
        setLabel(title)
        translatesAutoresizingMaskIntoConstraints = false
        heightAnchor.constraint(equalToConstant: 26).isActive = true
        paint()
    }

    func setLabel(_ text: String) {
        attributedTitle = NSAttributedString(string: text, attributes: [.font: Theme.ui(12, .medium), .foregroundColor: NSColor.white])
        invalidateIntrinsicContentSize()
    }

    override var intrinsicContentSize: NSSize {
        let s = attributedTitle.size()
        return NSSize(width: ceil(s.width) + 26, height: 26)
    }

    private func paint() {
        layer?.backgroundColor = (selected ? Theme.blue.withAlphaComponent(0.45) : Theme.night).cgColor
        layer?.borderColor = (selected ? Theme.blue : Theme.line).cgColor
    }

    @objc private func clicked() { onClick?() }
}

/// A shape choice: a little picture and its name.
private final class QrShapeTile: NSView {
    private let handler: () -> Void
    var selected = false { didSet { paint() } }

    init(image: NSImage?, title: String, _ handler: @escaping () -> Void) {
        self.handler = handler
        super.init(frame: .zero)
        wantsLayer = true
        layer?.cornerRadius = 10
        layer?.borderWidth = 2
        toolTip = title
        translatesAutoresizingMaskIntoConstraints = false
        widthAnchor.constraint(equalToConstant: 76).isActive = true
        heightAnchor.constraint(equalToConstant: 78).isActive = true
        let iv = NSImageView(image: image ?? NSImage())
        iv.imageScaling = .scaleProportionallyUpOrDown
        iv.translatesAutoresizingMaskIntoConstraints = false
        let label = NSTextField(labelWithString: title)
        label.font = Theme.ui(11)
        label.textColor = .white
        label.alignment = .center
        label.lineBreakMode = .byTruncatingTail
        label.translatesAutoresizingMaskIntoConstraints = false
        addSubview(iv)
        addSubview(label)
        NSLayoutConstraint.activate([
            iv.topAnchor.constraint(equalTo: topAnchor, constant: 7),
            iv.centerXAnchor.constraint(equalTo: centerXAnchor),
            iv.widthAnchor.constraint(equalToConstant: 44),
            iv.heightAnchor.constraint(equalToConstant: 44),
            label.topAnchor.constraint(equalTo: iv.bottomAnchor, constant: 4),
            label.leadingAnchor.constraint(equalTo: leadingAnchor, constant: 4),
            label.trailingAnchor.constraint(equalTo: trailingAnchor, constant: -4),
        ])
        paint()
    }

    required init?(coder: NSCoder) { fatalError() }

    override var fittingSize: NSSize { NSSize(width: 76, height: 78) }

    private func paint() {
        layer?.backgroundColor = (selected ? Theme.blue.withAlphaComponent(0.35) : Theme.night).cgColor
        layer?.borderColor = (selected ? Theme.blue : Theme.line).cgColor
    }

    override func mouseDown(with event: NSEvent) {}
    override func mouseUp(with event: NSEvent) {
        if bounds.contains(convert(event.locationInWindow, from: nil)) { handler() }
    }
    override func resetCursorRects() { addCursorRect(bounds, cursor: .pointingHand) }
}

/// A logo choice: a 40 x 40 square with an icon.
private final class QrLogoTile: NSView {
    private let handler: () -> Void
    var selected = false { didSet { paint() } }

    init(_ handler: @escaping () -> Void) {
        self.handler = handler
        super.init(frame: .zero)
        wantsLayer = true
        layer?.cornerRadius = 8
        layer?.borderWidth = 2
        translatesAutoresizingMaskIntoConstraints = false
        widthAnchor.constraint(equalToConstant: 40).isActive = true
        heightAnchor.constraint(equalToConstant: 40).isActive = true
        paint()
    }

    required init?(coder: NSCoder) { fatalError() }

    override var fittingSize: NSSize { NSSize(width: 40, height: 40) }

    func put(_ v: NSView) {
        v.translatesAutoresizingMaskIntoConstraints = false
        addSubview(v)
        v.centerXAnchor.constraint(equalTo: centerXAnchor).isActive = true
        v.centerYAnchor.constraint(equalTo: centerYAnchor).isActive = true
    }

    private func paint() {
        layer?.backgroundColor = (selected ? Theme.blue.withAlphaComponent(0.35) : Theme.night).cgColor
        layer?.borderColor = (selected ? Theme.blue : Theme.line).cgColor
    }

    override func mouseDown(with event: NSEvent) {}
    override func mouseUp(with event: NSEvent) {
        if bounds.contains(convert(event.locationInWindow, from: nil)) { handler() }
    }
    override func resetCursorRects() { addCursorRect(bounds, cursor: .pointingHand) }
}

/// The preview: drag it out to drop the code into any app.
final class QrDragImageView: NSImageView, NSDraggingSource {
    var onDrag: ((NSEvent) -> Void)?
    private var started = false

    override func mouseDown(with event: NSEvent) { started = false }
    override func mouseDragged(with event: NSEvent) {
        guard !started else { return }
        started = true
        onDrag?(event)
    }
    override func resetCursorRects() { addCursorRect(bounds, cursor: .openHand) }

    func draggingSession(_ session: NSDraggingSession, sourceOperationMaskFor context: NSDraggingContext) -> NSDragOperation { .copy }
}

/// A checkerboard behind the preview, so a see-through background shows as such.
private final class QrCheckerView: NSView {
    override func draw(_ dirtyRect: NSRect) {
        let path = NSBezierPath(roundedRect: bounds, xRadius: 12, yRadius: 12)
        path.addClip()
        Theme.surface.setFill()
        bounds.fill()
        NSColor(white: 1, alpha: 0.08).setFill()
        let cell: CGFloat = 8
        var y: CGFloat = 0
        var row = 0
        while y < bounds.height {
            var x: CGFloat = row % 2 == 0 ? 0 : cell
            while x < bounds.width {
                NSRect(x: x, y: y, width: cell, height: cell).fill()
                x += cell * 2
            }
            y += cell
            row += 1
        }
        Theme.line.setStroke()
        path.lineWidth = 1
        path.stroke()
    }
}
