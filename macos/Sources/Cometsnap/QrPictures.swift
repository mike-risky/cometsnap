import AppKit
import CometsnapCore
import CoreImage
import CoreText

/// The macOS side of the QR code maker: the squares (Core Image's QR generator), logos as pixels
/// (built-in icons, the Cometsnap logo, a picture file), the caption drawn with the system font,
/// PNG data. The shapes, colors and SVG come from QrArt in CometsnapCore, shared with Windows and Linux.
enum QrPictures {
    private static var cache: [String: QrLogoPixels] = [:]
    private static let ciContext = CIContext(options: [.useSoftwareRenderer: false])

    // MARK: encoding

    /// The squares for `text`, or nil when it's empty or too long for one QR code.
    static func encode(_ text: String, _ ecc: String) -> QrMatrix? {
        let data = Data(text.utf8)
        guard !data.isEmpty, data.count <= 2900, let filter = CIFilter(name: "CIQRCodeGenerator") else { return nil }
        filter.setValue(data, forKey: "inputMessage")
        filter.setValue(["L", "M", "Q", "H"].contains(ecc) ? ecc : "M", forKey: "inputCorrectionLevel")
        guard let out = filter.outputImage, let cg = ciContext.createCGImage(out, from: out.extent) else { return nil }
        let w = cg.width, h = cg.height
        var gray = [UInt8](repeating: 255, count: w * h)
        let drawn: Bool = gray.withUnsafeMutableBytes { buf in
            guard let ctx = CGContext(data: buf.baseAddress, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w,
                                      space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue) else { return false }
            ctx.interpolationQuality = .none
            ctx.draw(cg, in: CGRect(x: 0, y: 0, width: w, height: h))
            return true
        }
        guard drawn else { return nil }
        // The generator adds a margin: the symbol is the box around the dark squares (the three
        // finder patterns sit in its corners, so the box is the whole symbol).
        var minX = w, minY = h, maxX = -1, maxY = -1
        for y in 0..<h {
            for x in 0..<w where gray[y * w + x] < 128 {
                minX = min(minX, x); maxX = max(maxX, x)
                minY = min(minY, y); maxY = max(maxY, y)
            }
        }
        guard maxX >= minX, maxY >= minY else { return nil }
        let n = maxX - minX + 1
        guard n == maxY - minY + 1, n >= 21 else { return nil }
        var dark = [Bool](repeating: false, count: n * n)
        // CGContext rows start at the top of the picture here (bitmap memory order).
        for y in 0..<n {
            for x in 0..<n { dark[y * n + x] = gray[(minY + y) * w + minX + x] < 128 }
        }
        return QrMatrix(size: n, dark: dark)
    }

    // MARK: logos

    /// The logo the design asks for, or nil (none, or the picture can't be read).
    static func logo(_ design: QrDesign) -> QrLogoPixels? {
        let d = design.normalized()
        switch d.logoKind {
        case "icon":
            guard let icon = QrIcons.find(d.logoIcon) else { return nil }
            return cached("icon:" + icon.id) { iconPixels(icon.path) }
        case "cometsnap":
            return cached("cometsnap") {
                guard let url = Bundle.main.url(forResource: "cometsnap-512", withExtension: "png")
                        ?? Bundle.main.url(forResource: "cometsnap-256", withExtension: "png"),
                      let img = NSImage(contentsOf: url) else { return nil }
                return pixels(img, maxSide: 512)
            }
        case "file":
            let path = d.logoFile
            guard FileManager.default.fileExists(atPath: path) else { return nil }
            let stamp = ((try? FileManager.default.attributesOfItem(atPath: path)[.modificationDate]) as? Date)?.timeIntervalSince1970 ?? 0
            return cached("file:\(path):\(stamp)") {
                guard let img = NSImage(contentsOfFile: path) else { return nil }
                return pixels(img, maxSide: 1400)
            }
        default:
            return nil
        }
    }

    /// What the SVG gets for the middle: an icon's path, or the picture as PNG.
    static func svgLogo(_ design: QrDesign) -> QrArt.SvgLogo? {
        let d = design.normalized()
        if d.logoKind == "icon", let icon = QrIcons.find(d.logoIcon) {
            return QrArt.SvgLogo(iconPath: icon.path, pngBase64: nil, width: 24, height: 24)
        }
        guard let px = logo(d) else { return nil }
        let svg = QrArt.logoForSvg(d, px)
        guard let cg = image(StyledPixels(width: svg.width, height: svg.height, bgra: svg.bgra)), let png = PNG.data(cg) else { return nil }
        return QrArt.SvgLogo(iconPath: nil, pngBase64: png.base64EncodedString(), width: svg.width, height: svg.height)
    }

    private static func cached(_ key: String, _ make: () -> QrLogoPixels?) -> QrLogoPixels? {
        if let hit = cache[key] { return hit }
        guard let made = make() else { return nil }
        if cache.count > 24 { cache.removeAll() }
        cache[key] = made
        return made
    }

    /// A built-in icon (24 x 24 path) drawn black on see-through, 512 px.
    private static func iconPixels(_ path: String) -> QrLogoPixels? {
        let size = 512
        return draw(size, size) { ctx in
            // SVG paths point down; Core Graphics points up.
            ctx.translateBy(x: 0, y: CGFloat(size))
            ctx.scaleBy(x: CGFloat(size) / 24, y: -CGFloat(size) / 24)
            ctx.addPath(QrIconPath.parse(path))
            ctx.setFillColor(CGColor(red: 0, green: 0, blue: 0, alpha: 1))
            ctx.fillPath(using: .winding)
        }
    }

    /// Straight-alpha BGRA pixels of a picture, shrunk so its longest side is at most `maxSide`.
    static func pixels(_ img: NSImage, maxSide: Int) -> QrLogoPixels? {
        var rect = CGRect(origin: .zero, size: img.size)
        guard let cg = img.cgImage(forProposedRect: &rect, context: nil, hints: nil) else { return nil }
        return pixels(cg, maxSide: maxSide)
    }

    static func pixels(_ cg: CGImage, maxSide: Int = .max) -> QrLogoPixels? {
        let k = min(1, Double(maxSide) / Double(max(cg.width, cg.height)))
        let w = max(1, Int((Double(cg.width) * k).rounded())), h = max(1, Int((Double(cg.height) * k).rounded()))
        return draw(w, h) { ctx in
            ctx.interpolationQuality = .high
            ctx.draw(cg, in: CGRect(x: 0, y: 0, width: w, height: h))
        }
    }

    /// Draws into a w x h BGRA canvas and reads it back as straight alpha.
    private static func draw(_ w: Int, _ h: Int, _ body: (CGContext) -> Void) -> QrLogoPixels? {
        var px = [UInt8](repeating: 0, count: w * h * 4)
        let info = CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue
        let ok: Bool = px.withUnsafeMutableBytes { buf in
            guard let ctx = CGContext(data: buf.baseAddress, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
                                      space: CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB(), bitmapInfo: info) else { return false }
            body(ctx)
            return true
        }
        guard ok else { return nil }
        var i = 0
        while i < px.count {
            let a = Int(px[i + 3])
            if a != 0 && a != 255 {
                px[i] = UInt8(min(255, Int(px[i]) * 255 / a))
                px[i + 1] = UInt8(min(255, Int(px[i + 1]) * 255 / a))
                px[i + 2] = UInt8(min(255, Int(px[i + 2]) * 255 / a))
            }
            i += 4
        }
        return QrLogoPixels(bgra: px, width: w, height: h)
    }

    // MARK: pictures

    static func image(_ p: StyledPixels) -> CGImage? {
        SnapStyler.makeImage(p, space: CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB())
    }

    /// The finished picture: the code from QrArt.render plus the caption text.
    static func finish(_ pixels: StyledPixels, _ layout: QrArt.Layout, _ design: QrDesign) -> CGImage? {
        guard let base = image(pixels) else { return nil }
        let d = design.normalized()
        guard d.hasFrame, !d.frameText.isEmpty else { return base }
        let w = pixels.width, h = pixels.height
        let info = CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue
        guard let ctx = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
                                  space: CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB(), bitmapInfo: info) else { return base }
        ctx.draw(base, in: CGRect(x: 0, y: 0, width: w, height: h))
        let m = layout.module
        let c = layout.caption
        let color = NSColor(hex: StyleColors.parse(d.frameTextColor, 0xFFFFFF))
        func text(_ size: Double) -> NSAttributedString {
            NSAttributedString(string: d.frameText, attributes: [
                .font: NSFont.systemFont(ofSize: CGFloat(max(1, size)), weight: .bold),
                .foregroundColor: color,
                NSAttributedString.Key(kCTForegroundColorAttributeName as String): color.cgColor,
            ])
        }
        let size = QrArt.fitFont(layout, d.frameText) * m
        var t = text(size)
        // Real fonts differ from the estimate: shrink until it truly fits.
        let room = c.w * m * 0.9
        if t.size().width > room { t = text(size * room / Double(t.size().width)) }
        let line = CTLineCreateWithAttributedString(t as CFAttributedString)
        var ascent: CGFloat = 0, descent: CGFloat = 0, leading: CGFloat = 0
        let lineWidth = CTLineGetTypographicBounds(line, &ascent, &descent, &leading)
        // Caption centre, y measured from the top in squares -> Core Graphics y from the bottom.
        let cx = c.cx * m, cy = Double(h) - c.cy * m
        ctx.textMatrix = .identity
        ctx.textPosition = CGPoint(x: cx - lineWidth / 2, y: cy - Double(ascent - descent) / 2)
        CTLineDraw(line, ctx)
        return ctx.makeImage() ?? base
    }

    /// The picture on white, the way a see-through PNG is usually shown: for the scan check.
    static func onWhite(_ image: CGImage) -> CGImage? {
        let w = image.width, h = image.height
        guard let ctx = CGContext(data: nil, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
                                  space: CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB(),
                                  bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) else { return nil }
        ctx.setFillColor(CGColor(red: 1, green: 1, blue: 1, alpha: 1))
        ctx.fill(CGRect(x: 0, y: 0, width: w, height: h))
        ctx.draw(image, in: CGRect(x: 0, y: 0, width: w, height: h))
        return ctx.makeImage()
    }
}

/// Turns the built-in icons' SVG paths (absolute M, L, H, V, C, Z only) into a CGPath.
enum QrIconPath {
    static func parse(_ d: String) -> CGPath {
        let path = CGMutablePath()
        var tokens: [String] = []
        var number = ""
        func flush() { if !number.isEmpty { tokens.append(number); number = "" } }
        for ch in d {
            if "MLHVCZmlhvcz".contains(ch) {
                flush(); tokens.append(String(ch))
            } else if ch == "-" {
                // A minus starts a new number, unless it follows an exponent.
                if let last = number.last, last == "e" || last == "E" { number.append(ch) } else { flush(); number.append(ch) }
            } else if ch == "." {
                if number.contains(".") && !number.contains("e") { flush() }
                number.append(ch)
            } else if ch.isNumber || ch == "e" || ch == "E" {
                number.append(ch)
            } else {
                flush()
            }
        }
        flush()

        var i = 0
        var cmd: Character = "M"
        var cur = CGPoint.zero
        func num() -> CGFloat? {
            guard i < tokens.count, let v = Double(tokens[i]) else { return nil }
            i += 1
            return CGFloat(v)
        }
        while i < tokens.count {
            if let c = tokens[i].first, tokens[i].count == 1, "MLHVCZmlhvcz".contains(c) {
                cmd = Character(c.uppercased())
                i += 1
                if cmd == "Z" { path.closeSubpath(); continue }
            }
            switch cmd {
            case "M":
                guard let x = num(), let y = num() else { return path }
                cur = CGPoint(x: x, y: y)
                path.move(to: cur)
                cmd = "L" // more pairs after a move are lines
            case "L":
                guard let x = num(), let y = num() else { return path }
                cur = CGPoint(x: x, y: y)
                path.addLine(to: cur)
            case "H":
                guard let x = num() else { return path }
                cur = CGPoint(x: x, y: cur.y)
                path.addLine(to: cur)
            case "V":
                guard let y = num() else { return path }
                cur = CGPoint(x: cur.x, y: y)
                path.addLine(to: cur)
            case "C":
                guard let x1 = num(), let y1 = num(), let x2 = num(), let y2 = num(), let x = num(), let y = num() else { return path }
                cur = CGPoint(x: x, y: y)
                path.addCurve(to: cur, control1: CGPoint(x: x1, y: y1), control2: CGPoint(x: x2, y: y2))
            default:
                i += 1
            }
        }
        return path
    }
}
