using Cometsnap.Core.Styling;

namespace Cometsnap.Core.QrCodes;

/// <summary>
/// Everything about how a QR code looks, built by the user in the QR code maker: dot and corner
/// shapes, colors and gradients, the logo in the middle, the frame with a caption. Shapes and modes
/// are plain ids ("rounded", "circle"...) so the settings file reads the same on every platform
/// (the Mac has a line-by-line Swift port). Colors are "#RRGGBB".
/// </summary>
public sealed class QrDesign
{
    // ---- dots (every square of the code except the three corner eyes)
    /// <summary>One of <see cref="QrShapes.Dots"/>.</summary>
    public string DotShape { get; set; } = "rounded";
    /// <summary>Dot size in percent of a square (60 to 100). Smaller dots look airy; 100 touches.</summary>
    public int DotScale { get; set; } = 100;

    // ---- the three corner eyes: an outer frame and a ball inside
    /// <summary>One of <see cref="QrShapes.EyeFrames"/>.</summary>
    public string EyeFrameShape { get; set; } = "rounded";
    /// <summary>One of <see cref="QrShapes.EyeBalls"/>.</summary>
    public string EyeBallShape { get; set; } = "rounded";

    // ---- colors
    /// <summary>"solid", "linear" or "radial".</summary>
    public string FillMode { get; set; } = "solid";
    public string Color { get; set; } = "#07113A";
    public string Color2 { get; set; } = "#3D6BFF";
    /// <summary>Angle of a linear gradient in degrees: 0 = left to right, 90 = top to bottom.</summary>
    public int GradientAngle { get; set; } = 45;
    /// <summary>The eyes get their own colors instead of the dots' fill.</summary>
    public bool CustomEyeColors { get; set; }
    public string EyeFrameColor { get; set; } = "#E2553A";
    public string EyeBallColor { get; set; } = "#07113A";

    // ---- background
    /// <summary>"color", "gradient" or "none" (see-through PNG and SVG).</summary>
    public string BackgroundMode { get; set; } = "color";
    public string Background { get; set; } = "#FFFFFF";
    public string Background2 { get; set; } = "#DCE4FF";
    /// <summary>Corner radius of the background, in percent of its half size (0 to 50).</summary>
    public int BackgroundRadius { get; set; }
    /// <summary>The empty border around the code, in squares (scanners want about 4; 0 to 10).</summary>
    public int QuietZone { get; set; } = 3;

    // ---- logo in the middle
    /// <summary>"none", "icon" (a built-in one, <see cref="LogoIcon"/>), "cometsnap" or "file" (<see cref="LogoFile"/>).</summary>
    public string LogoKind { get; set; } = "none";
    /// <summary>Id of a built-in icon (<see cref="QrIcons"/>).</summary>
    public string LogoIcon { get; set; } = "link";
    /// <summary>Full path of a picture picked by the user.</summary>
    public string LogoFile { get; set; } = "";
    /// <summary>Logo width in percent of the code (10 to 30).</summary>
    public int LogoSize { get; set; } = 22;
    /// <summary>"original" (picture colors), "color" (one color, shape kept) or "match" (same fill as the dots).</summary>
    public string LogoColorMode { get; set; } = "match";
    public string LogoColor { get; set; } = "#3D6BFF";
    /// <summary>"none", "square", "rounded" or "circle": a plate in the background color behind the logo.</summary>
    public string LogoPlate { get; set; } = "rounded";
    /// <summary>Space between the logo and its plate, in percent of the logo (0 to 40).</summary>
    public int LogoPadding { get; set; } = 14;
    /// <summary>Removes the dots under the logo so it sits on a clean spot.</summary>
    public bool ClearBehindLogo { get; set; } = true;

    // ---- frame with a caption ("Scan me")
    /// <summary>"none", "box" (a border all around, caption below), "banner" (a solid band under the code) or "pill" (a rounded label under the code).</summary>
    public string FrameKind { get; set; } = "none";
    public string FrameColor { get; set; } = "#07113A";
    public string FrameText { get; set; } = "SCAN ME";
    public string FrameTextColor { get; set; } = "#FFFFFF";

    // ---- code
    /// <summary>"auto" (H with a logo, M without), or "L", "M", "Q", "H".</summary>
    public string ErrorCorrection { get; set; } = "auto";

    public QrDesign Clone() => (QrDesign)MemberwiseClone();

    /// <summary>Keeps every value in a sensible range (a hand-edited settings file can hold anything).</summary>
    public QrDesign Normalized()
    {
        var d = Clone();
        d.DotShape = Pick(d.DotShape, QrShapes.Dots, "square");
        d.DotScale = Math.Clamp(d.DotScale, 60, 100);
        d.EyeFrameShape = Pick(d.EyeFrameShape, QrShapes.EyeFrames, "square");
        d.EyeBallShape = Pick(d.EyeBallShape, QrShapes.EyeBalls, "square");
        d.FillMode = Pick(d.FillMode, ["solid", "linear", "radial"], "solid");
        d.Color = StyleColors.Normalize(d.Color, "#000000");
        d.Color2 = StyleColors.Normalize(d.Color2, "#3D6BFF");
        d.GradientAngle = ((d.GradientAngle % 360) + 360) % 360;
        d.EyeFrameColor = StyleColors.Normalize(d.EyeFrameColor, d.Color);
        d.EyeBallColor = StyleColors.Normalize(d.EyeBallColor, d.Color);
        d.BackgroundMode = Pick(d.BackgroundMode, ["color", "gradient", "none"], "color");
        d.Background = StyleColors.Normalize(d.Background, "#FFFFFF");
        d.Background2 = StyleColors.Normalize(d.Background2, "#FFFFFF");
        d.BackgroundRadius = Math.Clamp(d.BackgroundRadius, 0, 50);
        d.QuietZone = Math.Clamp(d.QuietZone, 0, 10);
        d.LogoKind = Pick(d.LogoKind, ["none", "icon", "cometsnap", "file"], "none");
        d.LogoIcon = QrIcons.Find(d.LogoIcon) is null ? "link" : d.LogoIcon;
        d.LogoFile ??= "";
        d.LogoSize = Math.Clamp(d.LogoSize, 10, 30);
        d.LogoColorMode = Pick(d.LogoColorMode, ["original", "color", "match"], "original");
        if (d.LogoKind == "icon" && d.LogoColorMode == "original") d.LogoColorMode = "match"; // icons are shapes: they take a color
        d.LogoColor = StyleColors.Normalize(d.LogoColor, d.Color);
        d.LogoPlate = Pick(d.LogoPlate, ["none", "square", "rounded", "circle"], "none");
        d.LogoPadding = Math.Clamp(d.LogoPadding, 0, 40);
        d.FrameKind = Pick(d.FrameKind, ["none", "box", "banner", "pill"], "none");
        d.FrameColor = StyleColors.Normalize(d.FrameColor, "#000000");
        d.FrameTextColor = StyleColors.Normalize(d.FrameTextColor, "#FFFFFF");
        d.FrameText = (d.FrameText ?? "").Trim();
        if (d.FrameText.Length > 40) d.FrameText = d.FrameText[..40];
        d.ErrorCorrection = Pick(d.ErrorCorrection, ["auto", "L", "M", "Q", "H"], "auto");
        return d;
    }

    /// <summary>The error correction the code is made with: a logo hides squares, so it needs the strongest.</summary>
    public char EffectiveErrorCorrection =>
        ErrorCorrection is "L" or "M" or "Q" or "H" ? ErrorCorrection[0] : LogoKind == "none" ? 'M' : 'H';

    /// <summary>True when the frame adds a caption under the code.</summary>
    public bool HasFrame => FrameKind != "none";

    private static string Pick(string? value, IReadOnlyList<string> allowed, string fallback) =>
        value is not null && allowed.Contains(value) ? value : fallback;
}

/// <summary>The shape ids, in the order the maker shows them, with their English names (the UI translates them).</summary>
public static class QrShapes
{
    public static readonly IReadOnlyList<string> Dots = ["square", "rounded", "dots", "fluid", "classy", "diamond", "lines", "stars"];
    public static readonly IReadOnlyList<string> EyeFrames = ["square", "rounded", "circle", "leaf", "soft", "dots"];
    public static readonly IReadOnlyList<string> EyeBalls = ["square", "rounded", "circle", "leaf", "diamond", "octagon"];
}

/// <summary>Ready-made looks for the QR code maker. Picking one copies it; then everything can be changed. The logo is kept.</summary>
public static class QrPresets
{
    /// <summary>Ids and English names (the UI translates them with L.T).</summary>
    public static readonly IReadOnlyList<(string Id, string Name)> All =
    [
        ("classic", "Classic"), ("soft", "Soft"), ("comet", "Comet"), ("sunset", "Sunset"),
        ("neon", "Neon"), ("ocean", "Ocean"), ("candy", "Candy"), ("ink", "Ink"),
    ];

    public static QrDesign Apply(string id, QrDesign current)
    {
        var d = Get(id);
        d.LogoKind = current.LogoKind;
        d.LogoIcon = current.LogoIcon;
        d.LogoFile = current.LogoFile;
        d.LogoSize = current.LogoSize;
        d.FrameText = current.FrameText;
        if (current.FrameKind != "none" && d.FrameKind == "none") d.FrameKind = current.FrameKind;
        return d;
    }

    public static QrDesign Get(string id) => id switch
    {
        "classic" => new QrDesign { DotShape = "square", EyeFrameShape = "square", EyeBallShape = "square", Color = "#000000", LogoPlate = "square", FrameColor = "#000000" },
        "soft" => new QrDesign { DotShape = "dots", EyeFrameShape = "soft", EyeBallShape = "circle", Color = "#2B2F3A", LogoPlate = "circle", FrameColor = "#2B2F3A" },
        "comet" => new QrDesign
        {
            DotShape = "fluid", EyeFrameShape = "leaf", EyeBallShape = "leaf", FillMode = "linear", Color = "#07113A", Color2 = "#3D6BFF",
            GradientAngle = 45, CustomEyeColors = true, EyeFrameColor = "#E2553A", EyeBallColor = "#07113A", FrameColor = "#07113A",
        },
        "sunset" => new QrDesign
        {
            DotShape = "classy", EyeFrameShape = "rounded", EyeBallShape = "rounded", FillMode = "linear", Color = "#E2553A", Color2 = "#7B5CFF",
            GradientAngle = 90, Background = "#FFF8EC", FrameColor = "#E2553A",
        },
        "neon" => new QrDesign
        {
            DotShape = "dots", DotScale = 85, EyeFrameShape = "circle", EyeBallShape = "circle", FillMode = "linear", Color = "#00E5FF", Color2 = "#FF2BD6",
            GradientAngle = 135, Background = "#0B0B1E", BackgroundRadius = 8, LogoColorMode = "match", FrameColor = "#FF2BD6",
        },
        "ocean" => new QrDesign
        {
            DotShape = "rounded", EyeFrameShape = "rounded", EyeBallShape = "circle", FillMode = "radial", Color = "#0A6E8A", Color2 = "#062A4A",
            BackgroundMode = "gradient", Background = "#FFFFFF", Background2 = "#D9F4FF", BackgroundRadius = 10, FrameColor = "#062A4A",
        },
        "candy" => new QrDesign
        {
            DotShape = "dots", EyeFrameShape = "soft", EyeBallShape = "octagon", Color = "#C2187A", CustomEyeColors = true,
            EyeFrameColor = "#7B5CFF", EyeBallColor = "#E2553A", Background = "#FFF0F7", BackgroundRadius = 12, FrameColor = "#C2187A",
        },
        "ink" => new QrDesign { DotShape = "lines", EyeFrameShape = "square", EyeBallShape = "square", Color = "#111111", LogoPlate = "none", FrameColor = "#111111" },
        _ => new QrDesign(),
    };
}
