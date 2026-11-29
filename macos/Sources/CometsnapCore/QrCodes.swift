import Foundation

// The QR code maker's model and drawing. A line-by-line port of src/Cometsnap.Core/QrCodes
// (QrDesign.cs, QrContent.cs, QrMatrix.cs, QrArt.cs), so a code looks the same on every platform.
// The squares themselves come from Core Image on the Mac (see the app's QrMaker.swift).

/// Everything about how a QR code looks. Shapes and modes are plain ids; colors are "#RRGGBB".
public struct QrDesign: Codable, Equatable {
    public var dotShape = "rounded"
    /// Dot size in percent of a square (60 to 100).
    public var dotScale = 100
    public var eyeFrameShape = "rounded"
    public var eyeBallShape = "rounded"
    /// "solid", "linear" or "radial".
    public var fillMode = "solid"
    public var color = "#07113A"
    public var color2 = "#3D6BFF"
    public var gradientAngle = 45
    public var customEyeColors = false
    public var eyeFrameColor = "#E2553A"
    public var eyeBallColor = "#07113A"
    /// "color", "gradient" or "none".
    public var backgroundMode = "color"
    public var background = "#FFFFFF"
    public var background2 = "#DCE4FF"
    public var backgroundRadius = 0
    public var quietZone = 3
    /// "none", "icon", "cometsnap" or "file".
    public var logoKind = "none"
    public var logoIcon = "link"
    public var logoFile = ""
    public var logoSize = 22
    /// "original", "color" or "match".
    public var logoColorMode = "match"
    public var logoColor = "#3D6BFF"
    /// "none", "square", "rounded" or "circle".
    public var logoPlate = "rounded"
    public var logoPadding = 14
    public var clearBehindLogo = true
    /// "none", "box", "banner" or "pill".
    public var frameKind = "none"
    public var frameColor = "#07113A"
    public var frameText = "SCAN ME"
    public var frameTextColor = "#FFFFFF"
    /// "auto", "L", "M", "Q" or "H".
    public var errorCorrection = "auto"

    public init() {}

    enum CodingKeys: String, CodingKey {
        case dotShape, dotScale, eyeFrameShape, eyeBallShape, fillMode, color, color2, gradientAngle, customEyeColors, eyeFrameColor,
             eyeBallColor, backgroundMode, background, background2, backgroundRadius, quietZone, logoKind, logoIcon, logoFile, logoSize,
             logoColorMode, logoColor, logoPlate, logoPadding, clearBehindLogo, frameKind, frameColor, frameText, frameTextColor, errorCorrection
    }

    /// Tolerant: a missing or odd field keeps its default.
    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        let d = QrDesign()
        func int(_ k: CodingKeys, _ v: Int) -> Int { ((try? c.decodeIfPresent(Int.self, forKey: k)) ?? nil) ?? v }
        func bool(_ k: CodingKeys, _ v: Bool) -> Bool { ((try? c.decodeIfPresent(Bool.self, forKey: k)) ?? nil) ?? v }
        func str(_ k: CodingKeys, _ v: String) -> String { ((try? c.decodeIfPresent(String.self, forKey: k)) ?? nil) ?? v }
        dotShape = str(.dotShape, d.dotShape)
        dotScale = int(.dotScale, d.dotScale)
        eyeFrameShape = str(.eyeFrameShape, d.eyeFrameShape)
        eyeBallShape = str(.eyeBallShape, d.eyeBallShape)
        fillMode = str(.fillMode, d.fillMode)
        color = str(.color, d.color)
        color2 = str(.color2, d.color2)
        gradientAngle = int(.gradientAngle, d.gradientAngle)
        customEyeColors = bool(.customEyeColors, d.customEyeColors)
        eyeFrameColor = str(.eyeFrameColor, d.eyeFrameColor)
        eyeBallColor = str(.eyeBallColor, d.eyeBallColor)
        backgroundMode = str(.backgroundMode, d.backgroundMode)
        background = str(.background, d.background)
        background2 = str(.background2, d.background2)
        backgroundRadius = int(.backgroundRadius, d.backgroundRadius)
        quietZone = int(.quietZone, d.quietZone)
        logoKind = str(.logoKind, d.logoKind)
        logoIcon = str(.logoIcon, d.logoIcon)
        logoFile = str(.logoFile, d.logoFile)
        logoSize = int(.logoSize, d.logoSize)
        logoColorMode = str(.logoColorMode, d.logoColorMode)
        logoColor = str(.logoColor, d.logoColor)
        logoPlate = str(.logoPlate, d.logoPlate)
        logoPadding = int(.logoPadding, d.logoPadding)
        clearBehindLogo = bool(.clearBehindLogo, d.clearBehindLogo)
        frameKind = str(.frameKind, d.frameKind)
        frameColor = str(.frameColor, d.frameColor)
        frameText = str(.frameText, d.frameText)
        frameTextColor = str(.frameTextColor, d.frameTextColor)
        errorCorrection = str(.errorCorrection, d.errorCorrection)
    }

    public func normalized() -> QrDesign {
        func clamp(_ v: Int, _ lo: Int, _ hi: Int) -> Int { min(hi, max(lo, v)) }
        func pick(_ v: String, _ allowed: [String], _ fallback: String) -> String { allowed.contains(v) ? v : fallback }
        var d = self
        d.dotShape = pick(d.dotShape, QrShapes.dots, "square")
        d.dotScale = clamp(d.dotScale, 60, 100)
        d.eyeFrameShape = pick(d.eyeFrameShape, QrShapes.eyeFrames, "square")
        d.eyeBallShape = pick(d.eyeBallShape, QrShapes.eyeBalls, "square")
        d.fillMode = pick(d.fillMode, ["solid", "linear", "radial"], "solid")
        d.color = StyleColors.normalize(d.color, "#000000")
        d.color2 = StyleColors.normalize(d.color2, "#3D6BFF")
        d.gradientAngle = ((d.gradientAngle % 360) + 360) % 360
        d.eyeFrameColor = StyleColors.normalize(d.eyeFrameColor, d.color)
        d.eyeBallColor = StyleColors.normalize(d.eyeBallColor, d.color)
        d.backgroundMode = pick(d.backgroundMode, ["color", "gradient", "none"], "color")
        d.background = StyleColors.normalize(d.background, "#FFFFFF")
        d.background2 = StyleColors.normalize(d.background2, "#FFFFFF")
        d.backgroundRadius = clamp(d.backgroundRadius, 0, 50)
        d.quietZone = clamp(d.quietZone, 0, 10)
        d.logoKind = pick(d.logoKind, ["none", "icon", "cometsnap", "file"], "none")
        if QrIcons.find(d.logoIcon) == nil { d.logoIcon = "link" }
        d.logoSize = clamp(d.logoSize, 10, 30)
        d.logoColorMode = pick(d.logoColorMode, ["original", "color", "match"], "original")
        if d.logoKind == "icon" && d.logoColorMode == "original" { d.logoColorMode = "match" }
        d.logoColor = StyleColors.normalize(d.logoColor, d.color)
        d.logoPlate = pick(d.logoPlate, ["none", "square", "rounded", "circle"], "none")
        d.logoPadding = clamp(d.logoPadding, 0, 40)
        d.frameKind = pick(d.frameKind, ["none", "box", "banner", "pill"], "none")
        d.frameColor = StyleColors.normalize(d.frameColor, "#000000")
        d.frameTextColor = StyleColors.normalize(d.frameTextColor, "#FFFFFF")
        d.frameText = d.frameText.trimmingCharacters(in: .whitespacesAndNewlines)
        if d.frameText.count > 40 { d.frameText = String(d.frameText.prefix(40)) }
        d.errorCorrection = pick(d.errorCorrection, ["auto", "L", "M", "Q", "H"], "auto")
        return d
    }

    /// The error correction the code is made with: a logo hides squares, so it needs the strongest.
    public var effectiveErrorCorrection: String {
        ["L", "M", "Q", "H"].contains(errorCorrection) ? errorCorrection : (logoKind == "none" ? "M" : "H")
    }

    public var hasFrame: Bool { frameKind != "none" }
}

public enum QrShapes {
    public static let dots = ["square", "rounded", "dots", "fluid", "classy", "diamond", "lines", "stars"]
    public static let eyeFrames = ["square", "rounded", "circle", "leaf", "soft", "dots"]
    public static let eyeBalls = ["square", "rounded", "circle", "leaf", "diamond", "octagon"]
}

public enum QrPresets {
    public static let all: [(id: String, name: String)] = [
        ("classic", "Classic"), ("soft", "Soft"), ("comet", "Comet"), ("sunset", "Sunset"),
        ("neon", "Neon"), ("ocean", "Ocean"), ("candy", "Candy"), ("ink", "Ink"),
    ]

    /// The preset, keeping the logo and caption of the current design.
    public static func apply(_ id: String, to current: QrDesign) -> QrDesign {
        var d = get(id)
        d.logoKind = current.logoKind
        d.logoIcon = current.logoIcon
        d.logoFile = current.logoFile
        d.logoSize = current.logoSize
        d.frameText = current.frameText
        if current.frameKind != "none" && d.frameKind == "none" { d.frameKind = current.frameKind }
        return d
    }

    public static func get(_ id: String) -> QrDesign {
        var d = QrDesign()
        switch id {
        case "classic":
            d.dotShape = "square"; d.eyeFrameShape = "square"; d.eyeBallShape = "square"; d.color = "#000000"; d.logoPlate = "square"; d.frameColor = "#000000"
        case "soft":
            d.dotShape = "dots"; d.eyeFrameShape = "soft"; d.eyeBallShape = "circle"; d.color = "#2B2F3A"; d.logoPlate = "circle"; d.frameColor = "#2B2F3A"
        case "comet":
            d.dotShape = "fluid"; d.eyeFrameShape = "leaf"; d.eyeBallShape = "leaf"; d.fillMode = "linear"; d.color = "#07113A"; d.color2 = "#3D6BFF"
            d.gradientAngle = 45; d.customEyeColors = true; d.eyeFrameColor = "#E2553A"; d.eyeBallColor = "#07113A"; d.frameColor = "#07113A"
        case "sunset":
            d.dotShape = "classy"; d.eyeFrameShape = "rounded"; d.eyeBallShape = "rounded"; d.fillMode = "linear"; d.color = "#E2553A"; d.color2 = "#7B5CFF"
            d.gradientAngle = 90; d.background = "#FFF8EC"; d.frameColor = "#E2553A"
        case "neon":
            d.dotShape = "dots"; d.dotScale = 85; d.eyeFrameShape = "circle"; d.eyeBallShape = "circle"; d.fillMode = "linear"; d.color = "#00E5FF"; d.color2 = "#FF2BD6"
            d.gradientAngle = 135; d.background = "#0B0B1E"; d.backgroundRadius = 8; d.logoColorMode = "match"; d.frameColor = "#FF2BD6"
        case "ocean":
            d.dotShape = "rounded"; d.eyeFrameShape = "rounded"; d.eyeBallShape = "circle"; d.fillMode = "radial"; d.color = "#0A6E8A"; d.color2 = "#062A4A"
            d.backgroundMode = "gradient"; d.background = "#FFFFFF"; d.background2 = "#D9F4FF"; d.backgroundRadius = 10; d.frameColor = "#062A4A"
        case "candy":
            d.dotShape = "dots"; d.eyeFrameShape = "soft"; d.eyeBallShape = "octagon"; d.color = "#C2187A"; d.customEyeColors = true
            d.eyeFrameColor = "#7B5CFF"; d.eyeBallColor = "#E2553A"; d.background = "#FFF0F7"; d.backgroundRadius = 12; d.frameColor = "#C2187A"
        case "ink":
            d.dotShape = "lines"; d.eyeFrameShape = "square"; d.eyeBallShape = "square"; d.color = "#111111"; d.logoPlate = "none"; d.frameColor = "#111111"
        default: break
        }
        return d
    }
}

/// What a QR code says: a link or text, Wi-Fi, a contact card, an email, a text message, a call, a place.
public struct QrContent: Codable, Equatable {
    public static let kinds = ["text", "wifi", "contact", "email", "sms", "phone", "location"]

    public var kind = "text"
    public var text = ""
    public var wifiName = ""
    public var wifiPassword = ""
    public var wifiSecurity = "WPA"
    public var wifiHidden = false
    public var firstName = ""
    public var lastName = ""
    public var organization = ""
    public var jobTitle = ""
    public var phone = ""
    public var email = ""
    public var website = ""
    public var address = ""
    public var emailTo = ""
    public var emailSubject = ""
    public var emailBody = ""
    public var phoneNumber = ""
    public var smsBody = ""
    public var latitude = ""
    public var longitude = ""

    public init() {}

    enum CodingKeys: String, CodingKey {
        case kind, text, wifiName, wifiPassword, wifiSecurity, wifiHidden, firstName, lastName, organization, jobTitle, phone, email,
             website, address, emailTo, emailSubject, emailBody, phoneNumber, smsBody, latitude, longitude
    }

    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        func s(_ k: CodingKeys, _ v: String = "") -> String { ((try? c.decodeIfPresent(String.self, forKey: k)) ?? nil) ?? v }
        kind = s(.kind, "text")
        text = s(.text); wifiName = s(.wifiName); wifiPassword = s(.wifiPassword); wifiSecurity = s(.wifiSecurity, "WPA")
        wifiHidden = ((try? c.decodeIfPresent(Bool.self, forKey: .wifiHidden)) ?? nil) ?? false
        firstName = s(.firstName); lastName = s(.lastName); organization = s(.organization); jobTitle = s(.jobTitle)
        phone = s(.phone); email = s(.email); website = s(.website); address = s(.address)
        emailTo = s(.emailTo); emailSubject = s(.emailSubject); emailBody = s(.emailBody)
        phoneNumber = s(.phoneNumber); smsBody = s(.smsBody); latitude = s(.latitude); longitude = s(.longitude)
    }

    private static func trim(_ s: String) -> String { s.trimmingCharacters(in: .whitespacesAndNewlines) }

    /// The text that goes into the code; empty when there is nothing to encode yet.
    public func payload() -> String {
        switch kind {
        case "wifi":
            if Self.trim(wifiName).isEmpty { return "" }
            let sec = (wifiSecurity == "WEP" || wifiSecurity == "nopass") ? wifiSecurity : "WPA"
            var s = "WIFI:T:\(sec);S:\(Self.wifiEscape(wifiName));"
            if sec != "nopass" && !wifiPassword.isEmpty { s += "P:\(Self.wifiEscape(wifiPassword));" }
            if wifiHidden { s += "H:true;" }
            return s + ";"
        case "contact":
            if Self.trim(firstName + lastName + organization + phone + email + website).isEmpty { return "" }
            var s = "BEGIN:VCARD\nVERSION:3.0\n"
            s += "N:\(Self.cardEscape(Self.trim(lastName)));\(Self.cardEscape(Self.trim(firstName)));;;\n"
            let full = Self.trim("\(Self.trim(firstName)) \(Self.trim(lastName))")
            s += "FN:\(Self.cardEscape(full.isEmpty ? Self.trim(organization) : full))\n"
            func line(_ key: String, _ v: String) { if !Self.trim(v).isEmpty { s += "\(key):\(Self.cardEscape(Self.trim(v)))\n" } }
            line("ORG", organization)
            line("TITLE", jobTitle)
            line("TEL;TYPE=CELL", phone)
            line("EMAIL", email)
            line("URL", website)
            if !Self.trim(address).isEmpty { s += "ADR:;;\(Self.cardEscape(Self.trim(address)));;;;\n" }
            return s + "END:VCARD"
        case "email":
            if Self.trim(emailTo).isEmpty { return "" }
            var q: [String] = []
            if !emailSubject.isEmpty { q.append("subject=" + Self.escapeData(emailSubject)) }
            if !emailBody.isEmpty { q.append("body=" + Self.escapeData(emailBody)) }
            return "mailto:" + Self.trim(emailTo) + (q.isEmpty ? "" : "?" + q.joined(separator: "&"))
        case "sms":
            let n = Self.cleanNumber(phoneNumber)
            if n.isEmpty { return "" }
            return smsBody.isEmpty ? "SMSTO:\(n)" : "SMSTO:\(n):\(smsBody)"
        case "phone":
            let n = Self.cleanNumber(phoneNumber)
            return n.isEmpty ? "" : "tel:" + n
        case "location":
            guard let lat = Self.coordinate(latitude, 90), let lon = Self.coordinate(longitude, 180) else { return "" }
            return "geo:\(Self.short(lat)),\(Self.short(lon))"
        default:
            return Self.trim(text).isEmpty ? "" : text
        }
    }

    public static func wifiEscape(_ s: String) -> String {
        var out = ""
        for ch in s {
            if "\\;,:\"".contains(ch) { out.append("\\") }
            out.append(ch)
        }
        return out
    }

    public static func cardEscape(_ s: String) -> String {
        s.replacingOccurrences(of: "\\", with: "\\\\").replacingOccurrences(of: ";", with: "\\;").replacingOccurrences(of: ",", with: "\\,")
            .replacingOccurrences(of: "\r\n", with: "\\n").replacingOccurrences(of: "\n", with: "\\n")
    }

    public static func cleanNumber(_ s: String) -> String {
        var out = ""
        for ch in trim(s) {
            if ch.isASCII && ch.isNumber { out.append(ch) } else if ch == "+" && out.isEmpty { out.append(ch) }
        }
        return out
    }

    /// Same as .NET's Uri.EscapeDataString: only letters, digits and -._~ stay as they are.
    static func escapeData(_ s: String) -> String {
        var allowed = CharacterSet()
        allowed.insert(charactersIn: "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~")
        return s.addingPercentEncoding(withAllowedCharacters: allowed) ?? s
    }

    static func coordinate(_ s: String, _ limit: Double) -> Double? {
        guard let v = Double(trim(s).replacingOccurrences(of: ",", with: ".")), abs(v) <= limit else { return nil }
        return v
    }

    /// Up to 6 decimals, no trailing zeros ("46.2044").
    static func short(_ v: Double) -> String {
        var s = String(format: "%.6f", v)
        while s.hasSuffix("0") { s.removeLast() }
        if s.hasSuffix(".") { s.removeLast() }
        return s == "-0" ? "0" : s
    }
}

/// The squares of a QR code: size x size, true = dark.
public struct QrMatrix {
    public let size: Int
    let dark: [Bool]

    public init?(size: Int, dark: [Bool]) {
        guard size >= 21, dark.count == size * size else { return nil }
        self.size = size
        self.dark = dark
    }

    public subscript(x: Int, y: Int) -> Bool { x >= 0 && y >= 0 && x < size && y < size && dark[y * size + x] }

    public func eyeAt(_ x: Int, _ y: Int) -> Int {
        if y < 7 && x < 7 { return 0 }
        if y < 7 && x >= size - 7 { return 1 }
        if x < 7 && y >= size - 7 { return 2 }
        return -1
    }

    public func eyeOrigin(_ eye: Int) -> (x: Int, y: Int) {
        switch eye {
        case 1: return (size - 7, 0)
        case 2: return (0, size - 7)
        default: return (0, 0)
        }
    }
}

/// A picture for the middle of a code: BGRA, straight alpha.
public struct QrLogoPixels {
    public let bgra: [UInt8]
    public let width: Int
    public let height: Int
    public init(bgra: [UInt8], width: Int, height: Int) { self.bgra = bgra; self.width = width; self.height = height }
}

public enum QrArt {
    public struct Rect: Equatable {
        public let x, y, w, h: Double
        public var cx: Double { x + w / 2 }
        public var cy: Double { y + h / 2 }
    }

    public struct Layout {
        public let width, height, module: Double
        public let tileX, tileY, tile, tileRadius: Double
        public let codeX, codeY: Double
        public let count: Int
        public let caption: Rect
        public let captionFontSize: Double
        public var pixelWidth: Int { Int((width * module).rounded()) }
        public var pixelHeight: Int { Int((height * module).rounded()) }
    }

    public static func measure(_ m: QrMatrix, _ design: QrDesign, width: Double) -> Layout {
        let d = design.normalized()
        let n = m.size
        let tile = Double(n) + 2 * Double(d.quietZone)
        let tileR = tile / 2 * Double(d.backgroundRadius) / 100
        let cap = max(4.0, tile * 0.17)
        var w = tile, h = tile, tx = 0.0, ty = 0.0
        var caption = Rect(x: 0, y: 0, w: 0, h: 0)
        var font = 0.0
        switch d.frameKind {
        case "box":
            let b = max(1.0, tile * 0.035)
            w = tile + 2 * b
            h = tile + 2 * b + cap - b
            tx = b; ty = b
            caption = Rect(x: b, y: b + tile, w: tile, h: cap - b)
            font = caption.h * 0.5
        case "banner":
            h = tile + cap
            caption = Rect(x: 0, y: tile, w: tile, h: cap)
            font = cap * 0.42
        case "pill":
            let gap = cap * 0.25, ph = cap * 0.85, pw = tile * 0.72
            h = tile + gap + ph
            caption = Rect(x: (tile - pw) / 2, y: tile + gap, w: pw, h: ph)
            font = ph * 0.44
        default: break
        }
        return Layout(width: w, height: h, module: width / w, tileX: tx, tileY: ty, tile: tile, tileRadius: tileR,
                      codeX: tx + Double(d.quietZone), codeY: ty + Double(d.quietZone), count: n, caption: caption, captionFontSize: font)
    }

    // MARK: paints

    struct Paint {
        var c1: UInt32 = 0, c2: UInt32 = 0
        var mode = 0
        var x0 = 0.0, y0 = 0.0, dx = 1.0, dy = 0.0, len = 1.0, cx = 0.0, cy = 0.0, radius = 1.0

        static func solid(_ c: UInt32) -> Paint { Paint(c1: c, c2: c) }

        static func make(_ mode: String, _ c1: UInt32, _ c2: UInt32, _ angle: Double, _ x: Double, _ y: Double, _ w: Double, _ h: Double) -> Paint {
            var p = Paint(c1: c1, c2: c2)
            p.mode = mode == "linear" ? 1 : mode == "radial" ? 2 : 0
            if c1 == c2 { p.mode = 0 }
            let a = angle * .pi / 180
            p.dx = cos(a); p.dy = sin(a)
            p.cx = x + w / 2; p.cy = y + h / 2
            p.len = w / 2 * abs(p.dx) + h / 2 * abs(p.dy)
            p.x0 = p.cx - p.dx * p.len
            p.y0 = p.cy - p.dy * p.len
            p.radius = (w * w + h * h).squareRoot() / 2
            return p
        }

        func at(_ x: Double, _ y: Double) -> UInt32 {
            if mode == 0 { return c1 }
            let t: Double
            if mode == 1 { t = min(1, max(0, ((x - x0) * dx + (y - y0) * dy) / (2 * len))) }
            else { t = min(1, max(0, ((x - cx) * (x - cx) + (y - cy) * (y - cy)).squareRoot() / radius)) }
            func mix(_ sh: UInt32) -> UInt32 {
                let a = Double((c1 >> sh) & 0xFF), b = Double((c2 >> sh) & 0xFF)
                return UInt32((a * (1 - t) + b * t).rounded()) << sh
            }
            return mix(16) | mix(8) | mix(0)
        }
    }

    final class Scene {
        let d: QrDesign
        let m: QrMatrix
        let l: Layout
        let fill, frameFill, ballFill, back, plate, framePaint: Paint
        var hidden: [Bool]
        let hasLogo: Bool
        var logoBox = Rect(x: 0, y: 0, w: 0, h: 0)
        var plateBox = Rect(x: 0, y: 0, w: 0, h: 0)
        var plateRadius = 0.0

        init(_ m: QrMatrix, _ design: QrDesign, width: Double, hasLogo: Bool) {
            let d = design.normalized()
            let l = QrArt.measure(m, d, width: width)
            self.d = d; self.m = m; self.l = l
            let c1 = StyleColors.parse(d.color, 0)
            let c2 = StyleColors.parse(d.color2, c1)
            fill = Paint.make(d.fillMode, c1, c2, Double(d.gradientAngle), l.codeX, l.codeY, Double(l.count), Double(l.count))
            back = Paint.make(d.backgroundMode == "gradient" ? "linear" : "solid", StyleColors.parse(d.background, 0xFFFFFF),
                              StyleColors.parse(d.background2, 0xFFFFFF), 90, l.tileX, l.tileY, l.tile, l.tile)
            frameFill = d.customEyeColors ? .solid(StyleColors.parse(d.eyeFrameColor, c1)) : fill
            ballFill = d.customEyeColors ? .solid(StyleColors.parse(d.eyeBallColor, c1)) : fill
            plate = d.backgroundMode == "gradient" ? back : .solid(StyleColors.parse(d.background, 0xFFFFFF))
            framePaint = .solid(StyleColors.parse(d.frameColor, 0))
            hidden = Array(repeating: false, count: m.size * m.size)
            self.hasLogo = hasLogo && d.logoKind != "none"
            guard self.hasLogo else { return }
            let side = Double(m.size) * Double(d.logoSize) / 100
            let cx = l.codeX + Double(m.size) / 2, cy = l.codeY + Double(m.size) / 2
            logoBox = Rect(x: cx - side / 2, y: cy - side / 2, w: side, h: side)
            var pad = d.logoPlate == "none" ? 0 : side * Double(d.logoPadding) / 100
            if d.logoPlate == "circle" { pad += side * 0.08 }
            plateBox = Rect(x: cx - side / 2 - pad, y: cy - side / 2 - pad, w: side + 2 * pad, h: side + 2 * pad)
            plateRadius = d.logoPlate == "circle" ? plateBox.w / 2 : d.logoPlate == "rounded" ? plateBox.w * 0.22 : 0
            if d.clearBehindLogo || d.logoPlate != "none" {
                let clear = d.logoPlate == "none" ? logoBox : plateBox
                let air = 0.15
                for y in 0..<m.size {
                    for x in 0..<m.size where m.eyeAt(x, y) < 0 {
                        let x0 = l.codeX + Double(x), y0 = l.codeY + Double(y)
                        let hit: Bool
                        if d.logoPlate == "circle" {
                            let nx = min(x0 + 1, max(x0, clear.cx)) - clear.cx
                            let ny = min(y0 + 1, max(y0, clear.cy)) - clear.cy
                            hit = nx * nx + ny * ny < (clear.w / 2 + air) * (clear.w / 2 + air)
                        } else {
                            hit = x0 + 1 > clear.x - air && x0 < clear.x + clear.w + air && y0 + 1 > clear.y - air && y0 < clear.y + clear.h + air
                        }
                        hidden[y * m.size + x] = hit
                    }
                }
            }
        }
    }

    // MARK: shapes

    struct Radii {
        var tl = 0.0, tr = 0.0, br = 0.0, bl = 0.0
        static func all(_ r: Double) -> Radii { Radii(tl: r, tr: r, br: r, bl: r) }
        func scaled(_ k: Double) -> Radii { Radii(tl: tl * k, tr: tr * k, br: br * k, bl: bl * k) }
    }

    static func inRoundRect(_ x: Double, _ y: Double, _ rx: Double, _ ry: Double, _ w: Double, _ h: Double, _ r: Radii) -> Bool {
        let lx = x - rx, ly = y - ry
        if lx < 0 || ly < 0 || lx > w || ly > h { return false }
        func corner(_ dx: Double, _ dy: Double, _ rad: Double) -> Bool { dx * dx + dy * dy <= rad * rad }
        if r.tl > 0 && lx < r.tl && ly < r.tl { return corner(lx - r.tl, ly - r.tl, r.tl) }
        if r.tr > 0 && lx > w - r.tr && ly < r.tr { return corner(lx - (w - r.tr), ly - r.tr, r.tr) }
        if r.br > 0 && lx > w - r.br && ly > h - r.br { return corner(lx - (w - r.br), ly - (h - r.br), r.br) }
        if r.bl > 0 && lx < r.bl && ly > h - r.bl { return corner(lx - r.bl, ly - (h - r.bl), r.bl) }
        return true
    }

    static func inPolygon(_ x: Double, _ y: Double, _ pts: [Double], _ ox: Double, _ oy: Double, _ scale: Double) -> Bool {
        var inside = false
        let n = pts.count / 2
        var j = n - 1
        for i in 0..<n {
            let xi = ox + pts[2 * i] * scale, yi = oy + pts[2 * i + 1] * scale
            let xj = ox + pts[2 * j] * scale, yj = oy + pts[2 * j + 1] * scale
            if (yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi { inside.toggle() }
            j = i
        }
        return inside
    }

    static let diamondPts: [Double] = [0.5, 0, 1, 0.5, 0.5, 1, 0, 0.5]
    static let sparklePts: [Double] = [0.5, 0, 0.66, 0.34, 1, 0.5, 0.66, 0.66, 0.5, 1, 0.34, 0.66, 0, 0.5, 0.34, 0.34]
    static let octagonPts: [Double] = [0.3, 0, 0.7, 0, 1, 0.3, 1, 0.7, 0.7, 1, 0.3, 1, 0, 0.7, 0, 0.3]

    /// kind: 0 round rect, 1 circle, 2 diamond, 3 sparkle.
    struct DotShape {
        let kind: Int
        let x, y, w, h: Double
        let r: Radii
    }

    static func isHidden(_ s: Scene, _ x: Int, _ y: Int) -> Bool {
        x >= 0 && y >= 0 && x < s.m.size && y < s.m.size && s.hidden[y * s.m.size + x]
    }

    static func isBall(_ s: Scene, _ x: Int, _ y: Int) -> Bool {
        let e = s.m.eyeAt(x, y)
        if e < 0 { return false }
        let o = s.m.eyeOrigin(e)
        return (2...4).contains(x - o.x) && (2...4).contains(y - o.y)
    }

    static func dot(_ s: Scene, _ x: Int, _ y: Int, _ shape: String) -> DotShape {
        let ox = s.l.codeX + Double(x), oy = s.l.codeY + Double(y)
        let k = Double(s.d.dotScale) / 100
        let inset = (1 - k) / 2
        func n(_ dx: Int, _ dy: Int) -> Bool { s.m[x + dx, y + dy] && !isHidden(s, x + dx, y + dy) && !isBall(s, x + dx, y + dy) }
        switch shape {
        case "rounded": return DotShape(kind: 0, x: ox + inset, y: oy + inset, w: k, h: k, r: .all(0.32 * k))
        case "dots": return DotShape(kind: 1, x: ox + inset, y: oy + inset, w: k, h: k, r: Radii())
        case "diamond": return DotShape(kind: 2, x: ox + inset, y: oy + inset, w: k, h: k, r: Radii())
        case "stars": return DotShape(kind: 3, x: ox + inset, y: oy + inset, w: k, h: k, r: Radii())
        case "fluid":
            let l = n(-1, 0), r = n(1, 0), t = n(0, -1), b = n(0, 1)
            return DotShape(kind: 0, x: ox, y: oy, w: 1, h: 1, r: Radii(tl: !l && !t ? 0.5 : 0, tr: !r && !t ? 0.5 : 0, br: !r && !b ? 0.5 : 0, bl: !l && !b ? 0.5 : 0))
        case "classy":
            let l = n(-1, 0), r = n(1, 0), t = n(0, -1), b = n(0, 1)
            return DotShape(kind: 0, x: ox, y: oy, w: 1, h: 1, r: Radii(tl: !l && !t ? 0.5 : 0, tr: 0, br: !r && !b ? 0.5 : 0, bl: 0))
        case "lines":
            let t = n(0, -1), b = n(0, 1)
            let lw = 0.78 * k
            return DotShape(kind: 0, x: ox + (1 - lw) / 2, y: oy, w: lw, h: 1, r: Radii(tl: t ? 0 : lw / 2, tr: t ? 0 : lw / 2, br: b ? 0 : lw / 2, bl: b ? 0 : lw / 2))
        default: return DotShape(kind: 0, x: ox + inset, y: oy + inset, w: k, h: k, r: Radii())
        }
    }

    static func drawsDot(_ s: Scene, _ x: Int, _ y: Int) -> Bool {
        if !s.m[x, y] || s.hidden[y * s.m.size + x] { return false }
        if s.m.eyeAt(x, y) < 0 { return true }
        return s.d.eyeFrameShape == "dots" && !isBall(s, x, y)
    }

    static func inDot(_ d: DotShape, _ x: Double, _ y: Double) -> Bool {
        switch d.kind {
        case 1:
            let dx = x - d.x - d.w / 2, dy = y - d.y - d.h / 2
            return dx * dx + dy * dy <= d.w * d.w / 4
        case 2: return inPolygon(x, y, diamondPts, d.x, d.y, d.w)
        case 3: return inPolygon(x, y, sparklePts, d.x, d.y, d.w)
        default: return inRoundRect(x, y, d.x, d.y, d.w, d.h, d.r)
        }
    }

    static func leaf(_ eye: Int, _ r: Double) -> Radii { eye == 0 ? Radii(tl: r, tr: 0, br: r, bl: 0) : Radii(tl: 0, tr: r, br: 0, bl: r) }

    static func eyeFrame(_ shape: String, _ eye: Int) -> (kind: Int, outer: Radii, inner: Radii) {
        switch shape {
        case "rounded": return (0, .all(1.6), .all(0.9))
        case "soft": return (0, .all(2.8), .all(1.9))
        case "circle": return (1, Radii(), Radii())
        case "leaf": return (0, leaf(eye, 3.0), leaf(eye, 2.0))
        default: return (0, Radii(), Radii())
        }
    }

    static func inEyeFrame(_ s: Scene, _ eye: Int, _ x: Double, _ y: Double) -> Bool {
        let o = s.m.eyeOrigin(eye)
        let ox = s.l.codeX + Double(o.x), oy = s.l.codeY + Double(o.y)
        let f = eyeFrame(s.d.eyeFrameShape, eye)
        if f.kind == 1 {
            let dx = x - ox - 3.5, dy = y - oy - 3.5
            let dd = dx * dx + dy * dy
            return dd <= 3.5 * 3.5 && dd >= 2.5 * 2.5
        }
        return inRoundRect(x, y, ox, oy, 7, 7, f.outer) && !inRoundRect(x, y, ox + 1, oy + 1, 5, 5, f.inner)
    }

    static func inEyeBall(_ s: Scene, _ eye: Int, _ x: Double, _ y: Double) -> Bool {
        let o = s.m.eyeOrigin(eye)
        let ox = s.l.codeX + Double(o.x) + 2, oy = s.l.codeY + Double(o.y) + 2
        switch s.d.eyeBallShape {
        case "rounded": return inRoundRect(x, y, ox, oy, 3, 3, .all(0.8))
        case "circle":
            let dx = x - ox - 1.5, dy = y - oy - 1.5
            return dx * dx + dy * dy <= 1.5 * 1.5
        case "leaf": return inRoundRect(x, y, ox, oy, 3, 3, leaf(eye, 1.5))
        case "diamond": return inPolygon(x, y, diamondPts, ox - 0.35, oy - 0.35, 3.7)
        case "octagon": return inPolygon(x, y, octagonPts, ox, oy, 3)
        default: return inRoundRect(x, y, ox, oy, 3, 3, Radii())
        }
    }

    static func inPlate(_ s: Scene, _ x: Double, _ y: Double) -> Bool {
        let p = s.plateBox
        if s.d.logoPlate == "circle" { return (x - p.cx) * (x - p.cx) + (y - p.cy) * (y - p.cy) <= p.w * p.w / 4 }
        return inRoundRect(x, y, p.x, p.y, p.w, p.h, .all(s.plateRadius))
    }

    static func inFrame(_ s: Scene, _ x: Double, _ y: Double) -> Bool {
        let l = s.l
        switch s.d.frameKind {
        case "box": return inRoundRect(x, y, 0, 0, l.width, l.height, .all(l.tileRadius + l.tileX))
        case "banner":
            let r = l.tileRadius
            let br = max(r, l.caption.h * 0.18)
            return inRoundRect(x, y, 0, l.tile - max(r, 0.5), l.tile, l.height - l.tile + max(r, 0.5), Radii(tl: 0, tr: 0, br: br, bl: br))
        case "pill": return inRoundRect(x, y, l.caption.x, l.caption.y, l.caption.w, l.caption.h, .all(l.caption.h / 2))
        default: return false
        }
    }

    /// The color at one point as 0xAARRGGBB; 0 = nothing.
    static func sample(_ s: Scene, _ x: Double, _ y: Double) -> UInt32 {
        let l = s.l
        if s.hasLogo && s.d.logoPlate != "none" && inPlate(s, x, y) { return 0xFF000000 | s.plate.at(x, y) }
        let cx = Int((x - l.codeX).rounded(.down)), cy = Int((y - l.codeY).rounded(.down))
        let n = s.m.size
        if cx >= 0 && cy >= 0 && cx < n && cy < n {
            let eye = s.m.eyeAt(cx, cy)
            if eye >= 0 {
                if inEyeBall(s, eye, x, y) { return 0xFF000000 | s.ballFill.at(x, y) }
                if s.d.eyeFrameShape != "dots" && inEyeFrame(s, eye, x, y) { return 0xFF000000 | s.frameFill.at(x, y) }
            }
            if drawsDot(s, cx, cy) && inDot(dot(s, cx, cy, s.d.dotShape), x, y) {
                return 0xFF000000 | (eye >= 0 ? s.frameFill : s.fill).at(x, y)
            }
        }
        if s.d.backgroundMode != "none" && inRoundRect(x, y, l.tileX, l.tileY, l.tile, l.tile, .all(l.tileRadius)) {
            return 0xFF000000 | s.back.at(x, y)
        }
        if s.d.frameKind != "none" && inFrame(s, x, y) { return 0xFF000000 | s.framePaint.at(x, y) }
        return 0
    }

    // MARK: pixels

    /// Draws the code `width` pixels wide (the height follows the frame).
    public static func render(_ m: QrMatrix, _ design: QrDesign, width: Int, logo: QrLogoPixels? = nil) -> (pixels: StyledPixels, layout: Layout) {
        let width = min(8192, max(64, width))
        let s = Scene(m, design, width: Double(width), hasLogo: logo != nil)
        let l = s.l
        let pw = l.pixelWidth, ph = l.pixelHeight
        var dst = [UInt8](repeating: 0, count: pw * ph * 4)
        let unit = 1 / l.module
        let k = l.module >= 12 ? 3 : 4
        let weight = 1.0 / Double(k * k)
        dst.withUnsafeMutableBufferPointer { buf in
            let base = buf.baseAddress!
            DispatchQueue.concurrentPerform(iterations: ph) { py in
                for px in 0..<pw {
                    var r = 0.0, g = 0.0, b = 0.0, a = 0.0
                    for sy in 0..<k {
                        let y = (Double(py) + (Double(sy) + 0.5) / Double(k)) * unit
                        for sx in 0..<k {
                            let x = (Double(px) + (Double(sx) + 0.5) / Double(k)) * unit
                            let c = sample(s, x, y)
                            if c == 0 { continue }
                            r += Double((c >> 16) & 0xFF); g += Double((c >> 8) & 0xFF); b += Double(c & 0xFF); a += 1
                        }
                    }
                    if a == 0 { continue }
                    let i = (py * pw + px) * 4
                    base[i] = UInt8((b / a).rounded())
                    base[i + 1] = UInt8((g / a).rounded())
                    base[i + 2] = UInt8((r / a).rounded())
                    base[i + 3] = UInt8(min(255, (a * weight * 255).rounded()))
                }
            }
        }
        if s.hasLogo, let logo { drawLogo(s, &dst, pw, ph, logo) }
        return (StyledPixels(width: pw, height: ph, bgra: dst), l)
    }

    static func drawLogo(_ s: Scene, _ dst: inout [UInt8], _ pw: Int, _ ph: Int, _ logo: QrLogoPixels) {
        let mod = s.l.module
        let box = s.logoBox
        let f = fit(logo.width, logo.height, box.x * mod, box.y * mod, box.w * mod, box.h * mod)
        let tw = max(1, Int(f.w.rounded())), th = max(1, Int(f.h.rounded()))
        let scaled = resample(logo.bgra, logo.width, logo.height, tw, th)
        let x0 = Int(f.x.rounded()), y0 = Int(f.y.rounded())
        let mode = s.d.logoColorMode
        let tint = StyleColors.parse(s.d.logoColor, 0)
        for y in 0..<th {
            let dy = y0 + y
            if dy < 0 || dy >= ph { continue }
            for x in 0..<tw {
                let dx = x0 + x
                if dx < 0 || dx >= pw { continue }
                let si = (y * tw + x) * 4
                let sa = Double(scaled[si + 3]) / 255
                if sa <= 0 { continue }
                var sb = Double(scaled[si]), sg = Double(scaled[si + 1]), sr = Double(scaled[si + 2])
                if mode != "original" {
                    let c = mode == "color" ? tint : s.fill.at((Double(dx) + 0.5) / mod, (Double(dy) + 0.5) / mod)
                    sr = Double((c >> 16) & 0xFF); sg = Double((c >> 8) & 0xFF); sb = Double(c & 0xFF)
                }
                let di = (dy * pw + dx) * 4
                let da = Double(dst[di + 3]) / 255
                let oa = sa + da * (1 - sa)
                if oa <= 0 { continue }
                dst[di] = UInt8(min(255, ((sb * sa + Double(dst[di]) * da * (1 - sa)) / oa).rounded()))
                dst[di + 1] = UInt8(min(255, ((sg * sa + Double(dst[di + 1]) * da * (1 - sa)) / oa).rounded()))
                dst[di + 2] = UInt8(min(255, ((sr * sa + Double(dst[di + 2]) * da * (1 - sa)) / oa).rounded()))
                dst[di + 3] = UInt8(min(255, (oa * 255).rounded()))
            }
        }
    }

    public static func fit(_ w: Int, _ h: Int, _ bx: Double, _ by: Double, _ bw: Double, _ bh: Double) -> (x: Double, y: Double, w: Double, h: Double) {
        let k = min(bw / Double(max(1, w)), bh / Double(max(1, h)))
        let fw = Double(w) * k, fh = Double(h) * k
        return (bx + (bw - fw) / 2, by + (bh - fh) / 2, fw, fh)
    }

    /// Resizes straight-alpha BGRA: averages areas when shrinking, bilinear when growing.
    public static func resample(_ src: [UInt8], _ sw: Int, _ sh: Int, _ tw: Int, _ th: Int) -> [UInt8] {
        var dst = [UInt8](repeating: 0, count: tw * th * 4)
        let kx = Double(sw) / Double(tw), ky = Double(sh) / Double(th)
        for y in 0..<th {
            for x in 0..<tw {
                var r = 0.0, g = 0.0, b = 0.0, a = 0.0, wsum = 0.0
                func acc(_ sx: Int, _ sy: Int, _ w: Double) {
                    if w <= 0 { return }
                    let i = (sy * sw + sx) * 4
                    let al = Double(src[i + 3]) * w
                    b += Double(src[i]) * al; g += Double(src[i + 1]) * al; r += Double(src[i + 2]) * al; a += al; wsum += w
                }
                if kx > 1 || ky > 1 {
                    let x0 = Double(x) * kx, x1 = x0 + kx, y0 = Double(y) * ky, y1 = y0 + ky
                    var yy = Int(y0)
                    while yy < min(sh, Int(y1.rounded(.up))) {
                        let wy = min(y1, Double(yy + 1)) - max(y0, Double(yy))
                        var xx = Int(x0)
                        while xx < min(sw, Int(x1.rounded(.up))) {
                            acc(xx, yy, (min(x1, Double(xx + 1)) - max(x0, Double(xx))) * wy)
                            xx += 1
                        }
                        yy += 1
                    }
                } else {
                    let fx = min(Double(sw - 1), max(0, (Double(x) + 0.5) * kx - 0.5))
                    let fy = min(Double(sh - 1), max(0, (Double(y) + 0.5) * ky - 0.5))
                    let ix = Int(fx), iy = Int(fy)
                    let ix1 = min(sw - 1, ix + 1), iy1 = min(sh - 1, iy + 1)
                    let tx = fx - Double(ix), ty = fy - Double(iy)
                    acc(ix, iy, (1 - tx) * (1 - ty)); acc(ix1, iy, tx * (1 - ty))
                    acc(ix, iy1, (1 - tx) * ty); acc(ix1, iy1, tx * ty)
                }
                let o = (y * tw + x) * 4
                if wsum <= 0 || a <= 0 { continue }
                dst[o] = UInt8(min(255, (b / a).rounded()))
                dst[o + 1] = UInt8(min(255, (g / a).rounded()))
                dst[o + 2] = UInt8(min(255, (r / a).rounded()))
                dst[o + 3] = UInt8(min(255, max(0, (a / wsum).rounded())))
            }
        }
        return dst
    }

    /// The logo picture as it goes into an SVG: at most `max` pixels, white when the design recolors it (a mask).
    public static func logoForSvg(_ design: QrDesign, _ logo: QrLogoPixels, max maxSide: Int = 512) -> QrLogoPixels {
        let k = min(1.0, Double(maxSide) / Double(max(logo.width, logo.height)))
        let w = max(1, Int((Double(logo.width) * k).rounded())), h = max(1, Int((Double(logo.height) * k).rounded()))
        var px = k < 1 ? resample(logo.bgra, logo.width, logo.height, w, h) : logo.bgra
        if design.normalized().logoColorMode != "original" {
            var i = 0
            while i < px.count { px[i] = 255; px[i + 1] = 255; px[i + 2] = 255; i += 4 }
        }
        return QrLogoPixels(bgra: px, width: w, height: h)
    }

    /// Caption font size (in squares), shrunk when a long text would not fit.
    public static func fitFont(_ l: Layout, _ text: String) -> Double {
        if text.isEmpty { return l.captionFontSize }
        let room = l.caption.w * 0.88
        let needed = Double(text.count) * 0.62 * l.captionFontSize
        return needed <= room ? l.captionFontSize : l.captionFontSize * room / needed
    }

    // MARK: SVG

    public struct SvgLogo {
        public let iconPath: String?
        public let pngBase64: String?
        public let width: Int
        public let height: Int
        public init(iconPath: String?, pngBase64: String?, width: Int, height: Int) {
            self.iconPath = iconPath; self.pngBase64 = pngBase64; self.width = width; self.height = height
        }
    }

    public static func svg(_ m: QrMatrix, _ design: QrDesign, width: Int, logo: SvgLogo? = nil,
                           fontFamily: String = "-apple-system, Helvetica Neue, Helvetica, Arial, sans-serif") -> String {
        let U = 10.0
        let s = Scene(m, design, width: 1, hasLogo: logo != nil)
        let l = s.l, d = s.d
        let w = l.width * U, h = l.height * U
        let heightPx = (Double(width) * l.height / l.width).rounded()
        var sb = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
        sb += "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"\(width)\" height=\"\(num(heightPx))\" viewBox=\"0 0 \(num(w)) \(num(h))\">\n"
        sb += "<defs>\n"
        var defs = ""
        let fill = paintRef(&defs, "qrFill", s.fill, U)
        let frameFill = d.customEyeColors ? StyleColors.hex(s.frameFill.c1) : fill
        let ballFill = d.customEyeColors ? StyleColors.hex(s.ballFill.c1) : fill
        let back = paintRef(&defs, "qrBack", s.back, U)
        sb += defs + "</defs>\n"

        if d.frameKind != "none" {
            let frame = StyleColors.hex(s.framePaint.c1)
            switch d.frameKind {
            case "box":
                sb += "<path fill=\"\(frame)\" d=\"\(roundRectPath(0, 0, w, h, .all((l.tileRadius + l.tileX) * U)))\"/>\n"
            case "banner":
                let r = l.tileRadius * U
                let top = max(r, 0.5 * U)
                let br = max(r, l.caption.h * 0.18 * U)
                sb += "<path fill=\"\(frame)\" d=\"\(roundRectPath(0, l.tile * U - top, l.tile * U, h - l.tile * U + top, Radii(tl: 0, tr: 0, br: br, bl: br)))\"/>\n"
            case "pill":
                sb += "<path fill=\"\(frame)\" d=\"\(roundRectPath(l.caption.x * U, l.caption.y * U, l.caption.w * U, l.caption.h * U, .all(l.caption.h * U / 2)))\"/>\n"
            default: break
            }
        }
        if d.backgroundMode != "none" {
            sb += "<path fill=\"\(back)\" d=\"\(roundRectPath(l.tileX * U, l.tileY * U, l.tile * U, l.tile * U, .all(l.tileRadius * U)))\"/>\n"
        }

        var dots = "", eyeDots = ""
        let n = m.size
        let merge = d.dotShape == "square" && d.dotScale == 100
        for y in 0..<n {
            var x = 0
            while x < n {
                defer { x += 1 }
                if !drawsDot(s, x, y) { continue }
                let isEye = m.eyeAt(x, y) >= 0
                if merge && !isEye {
                    var run = 1
                    while x + run < n && m.eyeAt(x + run, y) < 0 && drawsDot(s, x + run, y) { run += 1 }
                    dots += roundRectPath((l.codeX + Double(x)) * U, (l.codeY + Double(y)) * U, Double(run) * U, U, Radii())
                    x += run - 1
                    continue
                }
                let p = dotPath(dot(s, x, y, d.dotShape), U)
                if isEye { eyeDots += p } else { dots += p }
            }
        }
        if !dots.isEmpty { sb += "<path fill=\"\(fill)\" d=\"\(dots)\"/>\n" }
        if !eyeDots.isEmpty { sb += "<path fill=\"\(frameFill)\" d=\"\(eyeDots)\"/>\n" }

        var frames = "", balls = ""
        for e in 0..<3 {
            let o = m.eyeOrigin(e)
            let ox = (l.codeX + Double(o.x)) * U, oy = (l.codeY + Double(o.y)) * U
            if d.eyeFrameShape != "dots" {
                let f = eyeFrame(d.eyeFrameShape, e)
                if f.kind == 1 {
                    frames += circlePath(ox + 3.5 * U, oy + 3.5 * U, 3.5 * U)
                    frames += circlePath(ox + 3.5 * U, oy + 3.5 * U, 2.5 * U)
                } else {
                    frames += roundRectPath(ox, oy, 7 * U, 7 * U, f.outer.scaled(U))
                    frames += roundRectPath(ox + U, oy + U, 5 * U, 5 * U, f.inner.scaled(U))
                }
            }
            let bx = ox + 2 * U, by = oy + 2 * U
            switch d.eyeBallShape {
            case "rounded": balls += roundRectPath(bx, by, 3 * U, 3 * U, .all(0.8 * U))
            case "circle": balls += circlePath(bx + 1.5 * U, by + 1.5 * U, 1.5 * U)
            case "leaf": balls += roundRectPath(bx, by, 3 * U, 3 * U, leaf(e, 1.5 * U))
            case "diamond": balls += polygonPath(diamondPts, bx - 0.35 * U, by - 0.35 * U, 3.7 * U)
            case "octagon": balls += polygonPath(octagonPts, bx, by, 3 * U)
            default: balls += roundRectPath(bx, by, 3 * U, 3 * U, Radii())
            }
        }
        if !frames.isEmpty { sb += "<path fill=\"\(frameFill)\" fill-rule=\"evenodd\" d=\"\(frames)\"/>\n" }
        sb += "<path fill=\"\(ballFill)\" d=\"\(balls)\"/>\n"

        if s.hasLogo, let logo {
            if d.logoPlate != "none" {
                let p = s.plateBox
                let plate = d.backgroundMode == "gradient" ? back : StyleColors.hex(s.plate.c1)
                if d.logoPlate == "circle" {
                    sb += "<path fill=\"\(plate)\" d=\"\(circlePath(p.cx * U, p.cy * U, p.w / 2 * U))\"/>\n"
                } else {
                    sb += "<path fill=\"\(plate)\" d=\"\(roundRectPath(p.x * U, p.y * U, p.w * U, p.h * U, .all(s.plateRadius * U)))\"/>\n"
                }
            }
            let b = s.logoBox
            let f = fit(max(1, logo.width), max(1, logo.height), b.x * U, b.y * U, b.w * U, b.h * U)
            if let icon = logo.iconPath, !icon.isEmpty {
                let color = d.logoColorMode == "color" ? StyleColors.normalize(d.logoColor, "#000000") : fill
                sb += "<path fill=\"\(color)\" transform=\"translate(\(num(f.x)) \(num(f.y))) scale(\(num(f.w / 24)))\" d=\"\(icon)\"/>\n"
            } else if let png = logo.pngBase64, !png.isEmpty {
                let image = "<image x=\"\(num(f.x))\" y=\"\(num(f.y))\" width=\"\(num(f.w))\" height=\"\(num(f.h))\" preserveAspectRatio=\"xMidYMid meet\" href=\"data:image/png;base64,\(png)\" xlink:href=\"data:image/png;base64,\(png)\"/>"
                if d.logoColorMode == "original" {
                    sb += image + "\n"
                } else {
                    let color = d.logoColorMode == "color" ? StyleColors.normalize(d.logoColor, "#000000") : fill
                    sb += "<mask id=\"qrLogo\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"\(num(w))\" height=\"\(num(h))\">\(image)</mask>\n"
                    sb += "<rect x=\"\(num(f.x))\" y=\"\(num(f.y))\" width=\"\(num(f.w))\" height=\"\(num(f.h))\" fill=\"\(color)\" mask=\"url(#qrLogo)\"/>\n"
                }
            }
        }

        if d.frameKind != "none" && !d.frameText.isEmpty {
            let c = l.caption
            let textColor = StyleColors.hex(StyleColors.parse(d.frameTextColor, 0xFFFFFF))
            sb += "<text x=\"\(num(c.cx * U))\" y=\"\(num(c.cy * U))\" text-anchor=\"middle\" dominant-baseline=\"central\" font-family=\"\(xml(fontFamily))\" font-weight=\"700\" font-size=\"\(num(fitFont(l, d.frameText) * U))\" fill=\"\(textColor)\">\(xml(d.frameText))</text>\n"
        }
        sb += "</svg>\n"
        return sb
    }

    static func paintRef(_ defs: inout String, _ id: String, _ p: Paint, _ u: Double) -> String {
        if p.mode == 0 { return StyleColors.hex(p.c1) }
        if p.mode == 1 {
            defs += "<linearGradient id=\"\(id)\" gradientUnits=\"userSpaceOnUse\" x1=\"\(num(p.x0 * u))\" y1=\"\(num(p.y0 * u))\" x2=\"\(num((p.x0 + 2 * p.len * p.dx) * u))\" y2=\"\(num((p.y0 + 2 * p.len * p.dy) * u))\">"
        } else {
            defs += "<radialGradient id=\"\(id)\" gradientUnits=\"userSpaceOnUse\" cx=\"\(num(p.cx * u))\" cy=\"\(num(p.cy * u))\" r=\"\(num(p.radius * u))\">"
        }
        defs += "<stop offset=\"0\" stop-color=\"\(StyleColors.hex(p.c1))\"/><stop offset=\"1\" stop-color=\"\(StyleColors.hex(p.c2))\"/>"
        defs += p.mode == 1 ? "</linearGradient>\n" : "</radialGradient>\n"
        return "url(#\(id))"
    }

    static func dotPath(_ d: DotShape, _ u: Double) -> String {
        switch d.kind {
        case 1: return circlePath((d.x + d.w / 2) * u, (d.y + d.h / 2) * u, d.w / 2 * u)
        case 2: return polygonPath(diamondPts, d.x * u, d.y * u, d.w * u)
        case 3: return polygonPath(sparklePts, d.x * u, d.y * u, d.w * u)
        default: return roundRectPath(d.x * u, d.y * u, d.w * u, d.h * u, d.r.scaled(u))
        }
    }

    static func roundRectPath(_ x: Double, _ y: Double, _ w: Double, _ h: Double, _ r: Radii) -> String {
        var s = "M\(num(x + r.tl)) \(num(y))H\(num(x + w - r.tr))"
        if r.tr > 0 { s += "A\(num(r.tr)) \(num(r.tr)) 0 0 1 \(num(x + w)) \(num(y + r.tr))" }
        s += "V\(num(y + h - r.br))"
        if r.br > 0 { s += "A\(num(r.br)) \(num(r.br)) 0 0 1 \(num(x + w - r.br)) \(num(y + h))" }
        s += "H\(num(x + r.bl))"
        if r.bl > 0 { s += "A\(num(r.bl)) \(num(r.bl)) 0 0 1 \(num(x)) \(num(y + h - r.bl))" }
        s += "V\(num(y + r.tl))"
        if r.tl > 0 { s += "A\(num(r.tl)) \(num(r.tl)) 0 0 1 \(num(x + r.tl)) \(num(y))" }
        return s + "Z"
    }

    static func circlePath(_ cx: Double, _ cy: Double, _ r: Double) -> String {
        "M\(num(cx - r)) \(num(cy))A\(num(r)) \(num(r)) 0 1 0 \(num(cx + r)) \(num(cy))A\(num(r)) \(num(r)) 0 1 0 \(num(cx - r)) \(num(cy))Z"
    }

    static func polygonPath(_ pts: [Double], _ ox: Double, _ oy: Double, _ scale: Double) -> String {
        var s = ""
        for i in 0..<(pts.count / 2) {
            s += (i == 0 ? "M" : "L") + num(ox + pts[2 * i] * scale) + " " + num(oy + pts[2 * i + 1] * scale)
        }
        return s + "Z"
    }

    /// Up to 2 decimals, no trailing zeros, no "-0" (same as the C# "0.##").
    static func num(_ v: Double) -> String {
        var r = (v * 100).rounded() / 100
        if r == 0 { r = 0 }
        if r == r.rounded() && abs(r) < 1e15 { return String(Int(r)) }
        var s = String(format: "%.2f", r)
        while s.hasSuffix("0") { s.removeLast() }
        if s.hasSuffix(".") { s.removeLast() }
        return s
    }

    static func xml(_ s: String) -> String {
        s.replacingOccurrences(of: "&", with: "&amp;").replacingOccurrences(of: "<", with: "&lt;")
            .replacingOccurrences(of: ">", with: "&gt;").replacingOccurrences(of: "\"", with: "&quot;")
    }
}
