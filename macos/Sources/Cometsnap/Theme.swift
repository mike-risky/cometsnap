import AppKit
import CoreText
import CometsnapCore

/// The "Electric" palette and the Bungee fonts (see assets/BRAND.md).
enum Theme {
    /// Minimal mode: a neutral graphite palette and the system font instead of the space look.
    /// Windows built after a switch pick up the new colors.
    static var minimal = false

    static var night: NSColor { minimal ? NSColor(hex: 0x14161A) : NSColor(hex: 0x07113A) }
    static var surface: NSColor { minimal ? NSColor(hex: 0x1E2126) : NSColor(hex: 0x0F1D57) }
    static var line: NSColor { minimal ? NSColor(hex: 0x343840) : NSColor(hex: 0x22348A) }
    static var blue: NSColor { minimal ? NSColor(hex: 0x4A8CFF) : NSColor(hex: 0x3D6BFF) }
    static var terracotta: NSColor { minimal ? NSColor(hex: 0x3A7BF0) : NSColor(hex: 0xE2553A) }
    static var flame: NSColor { minimal ? NSColor(hex: 0x6EA4FF) : NSColor(hex: 0xF09625) }
    static var yellow: NSColor { minimal ? NSColor(hex: 0xF2F3F5) : NSColor(hex: 0xFFD60A) }
    static let rock = NSColor(hex: 0x5E4C4A)
    static var text: NSColor { minimal ? NSColor(hex: 0xF2F3F5) : .white }
    static var muted: NSColor { minimal ? NSColor(hex: 0x9CA3AE) : NSColor(hex: 0xA9B6F0) }
    static let recordRed = NSColor(hex: 0xE5484D)
    static var hover: NSColor { minimal ? NSColor(hex: 0x2A2E35) : NSColor(hex: 0x1A2A70) }
    /// The neon outline of the comet (Minimal mode menu bar icon and panel mark).
    static let neon = NSColor(hex: 0x2EE6FF)

    private static var fontsRegistered = false

    /// Registers the bundled Bungee fonts for this process (once).
    static func registerFonts() {
        guard !fontsRegistered else { return }
        fontsRegistered = true
        guard let dir = Bundle.main.resourceURL?.appendingPathComponent("Fonts"),
              let files = try? FileManager.default.contentsOfDirectory(at: dir, includingPropertiesForKeys: nil) else { return }
        for f in files where f.pathExtension.lowercased() == "ttf" {
            CTFontManagerRegisterFontsForURL(f as CFURL, .process, nil)
        }
    }

    /// Bungee Shade, for big titles only (28 pt and up).
    static func display(_ size: CGFloat) -> NSFont {
        if minimal { return NSFont.systemFont(ofSize: size, weight: .semibold) }
        return NSFont(name: "BungeeShade-Regular", size: size) ?? NSFont.systemFont(ofSize: size, weight: .black)
    }

    /// Bungee, the solid sibling, for small headings and labels.
    static func heading(_ size: CGFloat) -> NSFont {
        if minimal { return NSFont.systemFont(ofSize: size, weight: .semibold) }
        return NSFont(name: "Bungee-Regular", size: size) ?? NSFont.systemFont(ofSize: size, weight: .heavy)
    }

    static func ui(_ size: CGFloat, _ weight: NSFont.Weight = .regular) -> NSFont {
        NSFont.systemFont(ofSize: size, weight: weight)
    }

    /// "COMET" in white and "SNAP" in yellow.
    static func wordmark(_ size: CGFloat, shade: Bool = true) -> NSAttributedString {
        let font = shade ? display(size) : heading(size)
        let s = NSMutableAttributedString(string: "COMET", attributes: [.font: font, .foregroundColor: NSColor.white])
        s.append(NSAttributedString(string: "SNAP", attributes: [.font: font, .foregroundColor: yellow]))
        return s
    }

    static var logo: NSImage {
        if let img = Bundle.main.image(forResource: "cometsnap-256") { return img }
        return NSImage(systemSymbolName: "sparkles", accessibilityDescription: "Cometsnap") ?? NSImage()
    }

    /// Menu bar icon, 18 pt, from the hand-tuned 20/40 px PNGs.
    static var menuBarIcon: NSImage { minimal ? neonComet(size: 18) : SeasonalArt.decorate(plainMenuBarIcon) }

    /// Minimal mode's logo: the comet as a thin neon outline (a round rock and its cone of a tail),
    /// drawn in 64×64 coordinates with y going down. Thicker lines at small sizes.
    static func neonComet(size: CGFloat) -> NSImage {
        NSImage(size: NSSize(width: size, height: size), flipped: true) { rect in
            guard let ctx = NSGraphicsContext.current?.cgContext else { return false }
            let k = rect.width / 64
            ctx.scaleBy(x: k, y: k)
            // Rock: center (24, 40), radius 12. Tail tip: (56, 8). The tail's two sides touch the rock.
            let outline = CGMutablePath()
            outline.move(to: CGPoint(x: 18.07, y: 29.57))
            outline.addLine(to: CGPoint(x: 56, y: 8))
            outline.addLine(to: CGPoint(x: 34.43, y: 45.93))
            outline.addArc(center: CGPoint(x: 24, y: 40), radius: 12, startAngle: 29.6 * .pi / 180, endAngle: 240.4 * .pi / 180, clockwise: false)
            outline.closeSubpath()
            let line = max(4.5, 72 / rect.width)
            ctx.setLineJoin(.round)
            ctx.setStrokeColor(neon.withAlphaComponent(0.32).cgColor)
            ctx.setLineWidth(line * 2.4)
            ctx.addPath(outline)
            ctx.strokePath()
            ctx.setStrokeColor(neon.cgColor)
            ctx.setLineWidth(line)
            ctx.addPath(outline)
            ctx.strokePath()
            if rect.width >= 24 {
                ctx.setLineWidth(line * 0.6)
                ctx.strokeEllipse(in: CGRect(x: 18.5, y: 36.5, width: 7, height: 7))
            }
            return true
        }
    }

    private static var plainMenuBarIcon: NSImage {
        let img = NSImage(size: NSSize(width: 18, height: 18))
        for name in ["cometsnap-20", "cometsnap-40"] {
            if let url = Bundle.main.url(forResource: name, withExtension: "png"), let rep = NSImageRep(contentsOf: url) {
                rep.size = NSSize(width: 18, height: 18)
                img.addRepresentation(rep)
            }
        }
        if img.representations.isEmpty {
            return NSImage(systemSymbolName: "camera.viewfinder", accessibilityDescription: "Cometsnap") ?? img
        }
        return img
    }

    /// The menu bar icon with a red dot at the bottom right (while recording).
    static func recordingIcon(dotVisible: Bool) -> NSImage {
        let base = menuBarIcon
        let img = NSImage(size: NSSize(width: 18, height: 18), flipped: false) { rect in
            base.draw(in: rect)
            if dotVisible {
                let dot = NSRect(x: rect.maxX - 8, y: 0, width: 8, height: 8)
                NSColor.white.setFill()
                NSBezierPath(ovalIn: dot.insetBy(dx: -1, dy: -1)).fill()
                recordRed.setFill()
                NSBezierPath(ovalIn: dot).fill()
            }
            return true
        }
        return img
    }
}

extension NSColor {
    convenience init(hex: UInt32, alpha: CGFloat = 1) {
        self.init(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255, green: CGFloat((hex >> 8) & 0xFF) / 255,
                  blue: CGFloat(hex & 0xFF) / 255, alpha: alpha)
    }
}

/// A flat rounded button in the Cometsnap style: icon + label, hover tint, tiny press bounce.
final class SpaceButton: NSView {
    var onClick: (() -> Void)?
    var onRightClick: ((NSEvent) -> Void)?
    private let fill: NSColor?
    private let stack = NSStackView()
    private var iconView: NSImageView?
    private var titleField: NSTextField?
    private let vertical: Bool
    private var hovering = false { didSet { updateColors() } }
    var active = false { didSet { updateColors() } }

    init(title: String, symbol: String?, fill: NSColor? = nil, vertical: Bool = false, fontSize: CGFloat = 13, tip: String? = nil) {
        self.fill = fill
        self.vertical = vertical
        super.init(frame: .zero)
        wantsLayer = true
        layer?.cornerRadius = 10
        layer?.borderWidth = fill == nil ? 1 : 0
        layer?.borderColor = Theme.line.cgColor
        toolTip = tip
        stack.orientation = vertical ? .vertical : .horizontal
        stack.spacing = vertical ? 5 : 7
        stack.alignment = .centerY
        if vertical { stack.alignment = .centerX }
        if let symbol, let img = NSImage(systemSymbolName: symbol, accessibilityDescription: title) {
            let conf = NSImage.SymbolConfiguration(pointSize: vertical ? 20 : 14, weight: .semibold)
            let iv = NSImageView(image: img.withSymbolConfiguration(conf) ?? img)
            iv.contentTintColor = .white
            stack.addArrangedSubview(iv)
            iconView = iv
        }
        if !title.isEmpty {
            let label = NSTextField(labelWithString: title)
            label.font = Theme.ui(fontSize, fill == nil ? .medium : .semibold)
            label.textColor = .white
            label.alignment = .center
            stack.addArrangedSubview(label)
            titleField = label
        }
        stack.translatesAutoresizingMaskIntoConstraints = false
        addSubview(stack)
        NSLayoutConstraint.activate([
            stack.centerXAnchor.constraint(equalTo: centerXAnchor),
            stack.centerYAnchor.constraint(equalTo: centerYAnchor),
            stack.leadingAnchor.constraint(greaterThanOrEqualTo: leadingAnchor, constant: 10),
            stack.trailingAnchor.constraint(lessThanOrEqualTo: trailingAnchor, constant: -10),
        ])
        updateColors()
    }

    required init?(coder: NSCoder) { fatalError() }

    /// Changes the label and icon in place (Play ↔ Pause, Edit ↔ Trim).
    func update(title: String, symbol: String) {
        titleField?.stringValue = title
        if let img = NSImage(systemSymbolName: symbol, accessibilityDescription: title) {
            let conf = NSImage.SymbolConfiguration(pointSize: vertical ? 20 : 14, weight: .semibold)
            iconView?.image = img.withSymbolConfiguration(conf) ?? img
        }
    }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        trackingAreas.forEach(removeTrackingArea)
        addTrackingArea(NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self))
    }

    override func mouseEntered(with event: NSEvent) { hovering = true }
    override func mouseExited(with event: NSEvent) { hovering = false }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func resetCursorRects() { addCursorRect(bounds, cursor: .pointingHand) }

    override func mouseDown(with event: NSEvent) { bounce() }

    override func mouseUp(with event: NSEvent) {
        let p = convert(event.locationInWindow, from: nil)
        if bounds.contains(p) { onClick?() }
    }

    override func rightMouseDown(with event: NSEvent) {
        if let onRightClick { onRightClick(event) } else { super.rightMouseDown(with: event) }
    }

    private func updateColors() {
        let base: NSColor
        if active { base = Theme.blue }
        else if let fill { base = hovering ? fill.blended(withFraction: 0.12, of: .white) ?? fill : fill }
        else { base = hovering ? Theme.hover : .clear }
        NSAnimationContext.runAnimationGroup { ctx in
            ctx.duration = 0.12
            ctx.allowsImplicitAnimation = true
            self.layer?.backgroundColor = base.cgColor
        }
    }

    private func bounce() {
        guard let layer else { return }
        // A quick dip in opacity: reads as a press and never fights AppKit's layer geometry.
        let anim = CAKeyframeAnimation(keyPath: "opacity")
        anim.values = [1, 0.65, 1]
        anim.keyTimes = [0, 0.35, 1]
        anim.duration = 0.18
        layer.add(anim, forKey: "bounce")
    }
}

/// Plain clickable text link.
final class LinkLabel: NSTextField {
    var onClick: (() -> Void)?

    convenience init(_ title: String, action: @escaping () -> Void) {
        self.init(labelWithString: title)
        font = Theme.ui(12, .medium)
        textColor = Theme.muted
        onClick = action
    }

    override func resetCursorRects() { addCursorRect(bounds, cursor: .pointingHand) }
    override func mouseDown(with event: NSEvent) {}
    override func mouseUp(with event: NSEvent) { onClick?() }
    override func mouseEntered(with event: NSEvent) { textColor = .white }
    override func mouseExited(with event: NSEvent) { textColor = Theme.muted }
    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        trackingAreas.forEach(removeTrackingArea)
        addTrackingArea(NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self))
    }
}

/// The capture screen's colors for the theme picked in Settings (CaptureThemes in the core).
enum CaptureLook {
    static private(set) var theme = CaptureThemes.all[0]
    static var accent: NSColor { NSColor(hex: theme.accent) }
    static var tag: NSColor { NSColor(hex: theme.tag) }
    static var tagText: NSColor { NSColor(hex: theme.tagText) }

    static func use(_ id: String) { theme = CaptureThemes.get(id) }

    static func name(_ t: CaptureTheme) -> String {
        switch t.id {
        case "blue": return L.t("Comet blue")
        case "yellow": return L.t("Sun yellow")
        case "terracotta": return L.t("Terracotta")
        case "orange": return L.t("Flame orange")
        case "stardust": return L.t("Stardust")
        default: return t.name
        }
    }
}
