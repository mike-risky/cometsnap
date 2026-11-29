using System.Xml.Linq;
using Cometsnap.Core.QrCodes;
using Cometsnap.Core.Scanning;

namespace Cometsnap.Core.Tests;

public class QrCodeTests
{
    private const string Link = "https://cometsnap.com/?from=qr";

    private static string? ScanBack(QrDesign design, QrLogoPixels? logo = null)
    {
        var m = QrEncoder.Encode(Link, design.Normalized().EffectiveErrorCorrection)!;
        var (px, _) = QrArt.Render(m, design, 480, logo);
        // On white, like a printed or shared code.
        var flat = new byte[px.Bgra.Length];
        for (var i = 0; i < flat.Length; i += 4)
        {
            var a = px.Bgra[i + 3] / 255.0;
            for (var c = 0; c < 3; c++) flat[i + c] = (byte)(px.Bgra[i + c] * a + 255 * (1 - a));
            flat[i + 3] = 255;
        }
        return CodeScanner.FindQr(flat, px.Width, px.Height, px.Width * 4)?.Text;
    }

    private static QrLogoPixels Disc()
    {
        const int w = 120;
        var b = new byte[w * w * 4];
        for (var y = 0; y < w; y++)
            for (var x = 0; x < w; x++)
                if ((x - 59.5) * (x - 59.5) + (y - 59.5) * (y - 59.5) < 55 * 55)
                    b[(y * w + x) * 4 + 2] = b[(y * w + x) * 4 + 3] = 255;
        return new QrLogoPixels(b, w, w);
    }

    public static IEnumerable<object[]> Presets() => QrPresets.All.Select(p => new object[] { p.Id });
    public static IEnumerable<object[]> DotShapes() => QrShapes.Dots.Select(s => new object[] { s });
    public static IEnumerable<object[]> FrameShapes() => QrShapes.EyeFrames.Select(s => new object[] { s });
    public static IEnumerable<object[]> BallShapes() => QrShapes.EyeBalls.Select(s => new object[] { s });

    [Theory, MemberData(nameof(Presets))]
    public void Every_preset_scans(string id) => Assert.Equal(Link, ScanBack(QrPresets.Get(id)));

    [Theory, MemberData(nameof(DotShapes))]
    public void Every_dot_shape_scans(string shape) => Assert.Equal(Link, ScanBack(new QrDesign { DotShape = shape }));

    [Theory, MemberData(nameof(FrameShapes))]
    public void Every_eye_frame_scans(string shape) => Assert.Equal(Link, ScanBack(new QrDesign { EyeFrameShape = shape }));

    [Theory, MemberData(nameof(BallShapes))]
    public void Every_eye_ball_scans(string shape) => Assert.Equal(Link, ScanBack(new QrDesign { EyeBallShape = shape }));

    [Theory]
    [InlineData("none")]
    [InlineData("square")]
    [InlineData("rounded")]
    [InlineData("circle")]
    public void A_logo_in_the_middle_still_scans(string plate) =>
        Assert.Equal(Link, ScanBack(new QrDesign { LogoKind = "file", LogoPlate = plate, LogoSize = 24, LogoColorMode = "original" }, Disc()));

    [Theory]
    [InlineData("box")]
    [InlineData("banner")]
    [InlineData("pill")]
    public void Frames_add_room_for_the_caption_below(string kind)
    {
        var m = QrEncoder.Encode(Link, 'M')!;
        var d = new QrDesign { FrameKind = kind };
        var (px, l) = QrArt.Render(m, d, 400);
        Assert.Equal(400, px.Width);
        Assert.True(px.Height > px.Width);
        Assert.True(l.Caption.Y >= l.TileY + l.Tile - 0.01);
        Assert.Equal(Link, ScanBack(d));
    }

    [Fact]
    public void A_logo_asks_for_the_strongest_error_correction()
    {
        Assert.Equal('M', new QrDesign().EffectiveErrorCorrection);
        Assert.Equal('H', new QrDesign { LogoKind = "icon" }.EffectiveErrorCorrection);
        Assert.Equal('L', new QrDesign { LogoKind = "icon", ErrorCorrection = "L" }.EffectiveErrorCorrection);
    }

    [Fact]
    public void Svg_is_valid_xml_with_gradients_logo_and_caption()
    {
        var m = QrEncoder.Encode(Link, 'H')!;
        var d = QrPresets.Get("comet");
        d.LogoKind = "icon";
        d.FrameKind = "pill";
        d.FrameText = "Scan <me> & go";
        var svg = QrArt.Svg(m, d, 512, new QrArt.SvgLogo(QrIcons.Find("rocket")!.Path, null, 24, 24));
        var doc = XDocument.Parse(svg);
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Equal("512", doc.Root!.Attribute("width")!.Value);
        Assert.NotEmpty(doc.Descendants(ns + "linearGradient"));
        Assert.Contains(doc.Descendants(ns + "text"), t => t.Value == "Scan <me> & go");
        Assert.DoesNotContain("NaN", svg);
    }

    [Fact]
    public void Too_much_text_gives_no_code() =>
        Assert.Null(QrEncoder.Encode(new string('x', 5000), 'M'));

    [Fact]
    public void Unicode_text_round_trips()
    {
        const string text = "Café ☕ 你好";
        var m = QrEncoder.Encode(text, 'M')!;
        var (px, _) = QrArt.Render(m, new QrDesign(), 400);
        Assert.Equal(text, CodeScanner.FindQr(px.Bgra, px.Width, px.Height, px.Width * 4)?.Text);
    }

    [Fact]
    public void Wifi_codes_escape_special_characters()
    {
        var c = new QrContent { Kind = "wifi", WifiName = "Home;Net", WifiPassword = "p:a\\ss", WifiSecurity = "WPA" };
        Assert.Equal(@"WIFI:T:WPA;S:Home\;Net;P:p\:a\\ss;;", c.Payload());
        c.WifiSecurity = "nopass";
        c.WifiHidden = true;
        Assert.Equal(@"WIFI:T:nopass;S:Home\;Net;H:true;;", c.Payload());
        Assert.Equal("", new QrContent { Kind = "wifi" }.Payload());
    }

    [Fact]
    public void Other_kinds_make_the_formats_phones_know()
    {
        Assert.Equal("tel:+41791234567", new QrContent { Kind = "phone", PhoneNumber = "+41 79 123 45 67" }.Payload());
        Assert.Equal("SMSTO:0791234567:Hi there", new QrContent { Kind = "sms", PhoneNumber = "079 123 45 67", SmsBody = "Hi there" }.Payload());
        Assert.Equal("mailto:me@example.com?subject=Hello%20you", new QrContent { Kind = "email", EmailTo = "me@example.com", EmailSubject = "Hello you" }.Payload());
        Assert.Equal("geo:46.2044,6.1432", new QrContent { Kind = "location", Latitude = "46,2044", Longitude = "6.1432" }.Payload());
        Assert.Equal("", new QrContent { Kind = "location", Latitude = "123", Longitude = "6" }.Payload());
        var card = new QrContent { Kind = "contact", FirstName = "Ada", LastName = "Lovelace", Organization = "Engines, Ltd", Phone = "+44 20" }.Payload();
        Assert.StartsWith("BEGIN:VCARD\nVERSION:3.0\nN:Lovelace;Ada;;;\nFN:Ada Lovelace\nORG:Engines\\, Ltd\nTEL;TYPE=CELL:+44 20\n", card);
        Assert.EndsWith("END:VCARD", card);
    }

    [Fact]
    public void Odd_settings_are_brought_back_in_range()
    {
        var d = new QrDesign { DotShape = "blob", LogoSize = 90, QuietZone = -3, FillMode = "plaid", Color = "nope", GradientAngle = -90, FrameText = new string('a', 80) }.Normalized();
        Assert.Equal("square", d.DotShape);
        Assert.Equal(30, d.LogoSize);
        Assert.Equal(0, d.QuietZone);
        Assert.Equal("solid", d.FillMode);
        Assert.Equal("#000000", d.Color);
        Assert.Equal(270, d.GradientAngle);
        Assert.Equal(40, d.FrameText.Length);
    }

    [Fact]
    public void Every_built_in_icon_is_a_simple_path()
    {
        foreach (var icon in QrIcons.All)
            Assert.Matches(@"^[MLHVCZ0-9.\- ,e]+$", icon.Path);
        Assert.Equal(QrIcons.All.Count, QrIcons.All.Select(i => i.Id).Distinct().Count());
    }
}
