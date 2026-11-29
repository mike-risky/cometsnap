import XCTest
@testable import CometsnapCore

final class QrCodeTests: XCTestCase {
    /// A made-up 25 x 25 code: three finder patterns and a checker of dots. Enough to draw.
    private func sample() -> QrMatrix {
        let n = 25
        var dark = [Bool](repeating: false, count: n * n)
        for y in 0..<n {
            for x in 0..<n { dark[y * n + x] = (x * 7 + y * 3) % 5 < 2 }
        }
        for (ox, oy) in [(0, 0), (n - 7, 0), (0, n - 7)] {
            for y in -1...7 {
                for x in -1...7 {
                    let px = ox + x, py = oy + y
                    guard px >= 0, py >= 0, px < n, py < n else { continue }
                    let ring = max(abs(x - 3), abs(y - 3))
                    dark[py * n + px] = x >= 0 && y >= 0 && x <= 6 && y <= 6 && ring != 2
                }
            }
        }
        return QrMatrix(size: n, dark: dark)!
    }

    func testFinderPatternsAreFound() {
        let m = sample()
        XCTAssertEqual(m.eyeAt(3, 3), 0)
        XCTAssertEqual(m.eyeAt(m.size - 2, 1), 1)
        XCTAssertEqual(m.eyeAt(2, m.size - 1), 2)
        XCTAssertEqual(m.eyeAt(12, 12), -1)
        XCTAssertNil(QrMatrix(size: 3, dark: [true]))
    }

    func testEveryShapeAndPresetDraws() {
        let m = sample()
        var designs = QrPresets.all.map { QrPresets.get($0.id) }
        designs += QrShapes.dots.map { var d = QrDesign(); d.dotShape = $0; return d }
        designs += QrShapes.eyeFrames.map { var d = QrDesign(); d.eyeFrameShape = $0; return d }
        designs += QrShapes.eyeBalls.map { var d = QrDesign(); d.eyeBallShape = $0; return d }
        for d in designs {
            let (px, _) = QrArt.render(m, d, width: 200)
            XCTAssertEqual(px.width, 200)
            XCTAssertEqual(px.bgra.count, px.width * px.height * 4)
            // The top-left corner of the top-left eye is ink, the quiet zone is background.
            let l = QrArt.measure(m, d, width: 200)
            let eye = Int((l.codeX + 3) * l.module) * 4 + Int((l.codeY + 3) * l.module) * px.width * 4
            let quiet = Int(l.module) * 4 + Int(l.module) * px.width * 4
            XCTAssertNotEqual(Array(px.bgra[eye..<eye + 4]), Array(px.bgra[quiet..<quiet + 4]), "design \(d.dotShape)/\(d.eyeFrameShape)/\(d.eyeBallShape)")
        }
    }

    func testFramesAddRoomForTheCaptionBelow() {
        let m = sample()
        for kind in ["box", "banner", "pill"] {
            var d = QrDesign()
            d.frameKind = kind
            let (px, l) = QrArt.render(m, d, width: 400)
            XCTAssertEqual(px.width, 400)
            XCTAssertGreaterThan(px.height, px.width)
            XCTAssertGreaterThanOrEqual(l.caption.y, l.tileY + l.tile - 0.01)
        }
    }

    func testALogoAsksForTheStrongestErrorCorrection() {
        XCTAssertEqual(QrDesign().effectiveErrorCorrection, "M")
        var d = QrDesign()
        d.logoKind = "icon"
        XCTAssertEqual(d.effectiveErrorCorrection, "H")
        d.errorCorrection = "L"
        XCTAssertEqual(d.effectiveErrorCorrection, "L")
    }

    func testALogoIsDrawnInTheMiddle() {
        let m = sample()
        var d = QrDesign()
        d.logoKind = "file"
        d.logoColorMode = "original"
        let red = QrLogoPixels(bgra: (0..<(32 * 32)).flatMap { _ -> [UInt8] in [0, 0, 255, 255] }, width: 32, height: 32)
        let (px, _) = QrArt.render(m, d, width: 300, logo: red)
        let c = (px.height / 2 * px.width + px.width / 2) * 4
        XCTAssertEqual(Array(px.bgra[c..<c + 4]), [0, 0, 255, 255])
    }

    func testSvgIsValidXmlWithGradientLogoAndCaption() throws {
        var d = QrPresets.get("comet")
        d.logoKind = "icon"
        d.frameKind = "pill"
        d.frameText = "Scan <me> & go"
        let svg = QrArt.svg(sample(), d, width: 512, logo: QrArt.SvgLogo(iconPath: QrIcons.find("rocket")!.path, pngBase64: nil, width: 24, height: 24))
        let parser = XMLParser(data: Data(svg.utf8))
        let collect = Collect()
        parser.delegate = collect
        XCTAssertTrue(parser.parse(), "\(parser.parserError.map { "\($0)" } ?? "")")
        XCTAssertEqual(collect.rootWidth, "512")
        XCTAssertTrue(collect.names.contains("linearGradient"))
        XCTAssertTrue(collect.texts.contains("Scan <me> & go"))
        XCTAssertFalse(svg.contains("NaN"))
    }

    private final class Collect: NSObject, XMLParserDelegate {
        var names: Set<String> = []
        var texts: [String] = []
        var rootWidth: String?
        private var inText = false
        func parser(_ parser: XMLParser, didStartElement name: String, namespaceURI: String?, qualifiedName: String?, attributes: [String: String] = [:]) {
            names.insert(name)
            if name == "svg" { rootWidth = attributes["width"] }
            if name == "text" { inText = true; texts.append("") }
        }
        func parser(_ parser: XMLParser, didEndElement name: String, namespaceURI: String?, qualifiedName: String?) {
            if name == "text" { inText = false }
        }
        func parser(_ parser: XMLParser, foundCharacters string: String) {
            if inText, !texts.isEmpty { texts[texts.count - 1] += string }
        }
    }

    func testWifiCodesEscapeSpecialCharacters() {
        var c = QrContent()
        c.kind = "wifi"; c.wifiName = "Home;Net"; c.wifiPassword = "p:a\\ss"; c.wifiSecurity = "WPA"
        XCTAssertEqual(c.payload(), #"WIFI:T:WPA;S:Home\;Net;P:p\:a\\ss;;"#)
        c.wifiSecurity = "nopass"
        c.wifiHidden = true
        XCTAssertEqual(c.payload(), #"WIFI:T:nopass;S:Home\;Net;H:true;;"#)
        var empty = QrContent()
        empty.kind = "wifi"
        XCTAssertEqual(empty.payload(), "")
    }

    func testOtherKindsMakeTheFormatsPhonesKnow() {
        var c = QrContent()
        c.kind = "phone"; c.phoneNumber = "+41 79 123 45 67"
        XCTAssertEqual(c.payload(), "tel:+41791234567")
        c = QrContent(); c.kind = "sms"; c.phoneNumber = "079 123 45 67"; c.smsBody = "Hi there"
        XCTAssertEqual(c.payload(), "SMSTO:0791234567:Hi there")
        c = QrContent(); c.kind = "email"; c.emailTo = "me@example.com"; c.emailSubject = "Hello you"
        XCTAssertEqual(c.payload(), "mailto:me@example.com?subject=Hello%20you")
        c = QrContent(); c.kind = "location"; c.latitude = "46,2044"; c.longitude = "6.1432"
        XCTAssertEqual(c.payload(), "geo:46.2044,6.1432")
        c.latitude = "123"
        XCTAssertEqual(c.payload(), "")
        c = QrContent(); c.kind = "contact"; c.firstName = "Ada"; c.lastName = "Lovelace"; c.organization = "Engines, Ltd"; c.phone = "+44 20"
        let card = c.payload()
        XCTAssertTrue(card.hasPrefix("BEGIN:VCARD\nVERSION:3.0\nN:Lovelace;Ada;;;\nFN:Ada Lovelace\nORG:Engines\\, Ltd\nTEL;TYPE=CELL:+44 20\n"), card)
        XCTAssertTrue(card.hasSuffix("END:VCARD"))
    }

    func testOddSettingsAreBroughtBackInRange() {
        var d = QrDesign()
        d.dotShape = "blob"; d.logoSize = 90; d.quietZone = -3; d.fillMode = "plaid"; d.color = "nope"; d.gradientAngle = -90
        d.frameText = String(repeating: "a", count: 80)
        let n = d.normalized()
        XCTAssertEqual(n.dotShape, "square")
        XCTAssertEqual(n.logoSize, 30)
        XCTAssertEqual(n.quietZone, 0)
        XCTAssertEqual(n.fillMode, "solid")
        XCTAssertEqual(n.color, "#000000")
        XCTAssertEqual(n.gradientAngle, 270)
        XCTAssertEqual(n.frameText.count, 40)
    }

    func testSettingsKeepTheQrMaker() throws {
        var s = AppSettings()
        s.qrDesign.dotShape = "stars"
        s.qrContent.kind = "wifi"
        s.qrContent.wifiName = "Home"
        s.qrExportSize = 2048
        let back = try JSONDecoder().decode(AppSettings.self, from: JSONEncoder().encode(s))
        XCTAssertEqual(back.qrDesign, s.qrDesign)
        XCTAssertEqual(back.qrContent, s.qrContent)
        XCTAssertEqual(back.qrExportSize, 2048)
        let old = try JSONDecoder().decode(AppSettings.self, from: Data(#"{"qrDesign":{"dotShape":"dots","bogus":1}}"#.utf8))
        XCTAssertEqual(old.qrDesign.dotShape, "dots")
        XCTAssertEqual(old.qrDesign.color, QrDesign().color)
        XCTAssertEqual(old.qrExportSize, 1024)
    }

    func testEveryBuiltInIconIsASimplePath() {
        let allowed = CharacterSet(charactersIn: "MLHVCZ0123456789.- ,e")
        for icon in QrIcons.all {
            XCTAssertTrue(icon.path.unicodeScalars.allSatisfy { allowed.contains($0) }, icon.id)
        }
        XCTAssertEqual(Set(QrIcons.all.map(\.id)).count, QrIcons.all.count)
    }
}
