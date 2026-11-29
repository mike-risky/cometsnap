using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Cometsnap.Core.QrCodes;
using Cometsnap.Core.Scanning;
using Cometsnap.Linux.Core;
using Cometsnap.Linux.Services;
using Cometsnap.Linux.Theme;

namespace Cometsnap.Linux.Tray;

/// <summary>
/// The QR code maker: what the code says (a link, Wi-Fi, a contact card...), then its whole look
/// (dot and eye shapes, colors and gradients, a logo in the middle, a frame with a caption), with a
/// big live preview that is scan-checked as you go. Copy, or save as PNG or SVG. Same engine and
/// same options as on Windows.
/// </summary>
public sealed class QrMakerWindow : StudioWindow
{
    private readonly CometApp _app;
    private readonly Image _preview = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _check = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
    private readonly TextBlock _note = new() { FontSize = 12, Foreground = SpaceTheme.DustBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly DispatcherTimer _debounce;
    private int _version;
    private bool _empty;
    private string? _prefilled;

    private AppSettings S => _app.Settings;
    private QrDesign D => S.QrDesign;
    private QrContent C => S.QrContent;

    public QrMakerWindow(CometApp app)
    {
        _app = app;
        S.QrDesign ??= new QrDesign();
        S.QrContent ??= new QrContent();
        if (S.QrDesign.FrameText == "SCAN ME") S.QrDesign.FrameText = T("SCAN ME");
        Title = T("QR code maker");
        Width = 1100;
        Height = 780;
        MinWidth = 780;
        MinHeight = 540;
        Background = SpaceTheme.VoidBrush;
        Foreground = SpaceTheme.StarWhiteBrush;
        FontFamily = SpaceTheme.UiFont;
        Icon = new WindowIcon(SpaceTheme.Logo);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;

        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Render(); _app.SaveSettings(); };
        Closed += (_, _) => { _debounce.Stop(); _app.SaveSettings(); };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
            else if (e.Key == Key.S && e.KeyModifiers == KeyModifiers.Control) { e.Handled = true; _ = SaveAsync(null); }
        };
        Opened += async (_, _) => await PrefillFromClipboardAsync();

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,450") };
        grid.Children.Add(PreviewPane());
        var scroll = new ScrollViewer { Content = _controls, Background = SpaceTheme.NebulaBrush };
        Grid.SetColumn(scroll, 1);
        grid.Children.Add(scroll);
        Content = grid;
        BuildControls();
        Render();
    }

    /// <summary>A link on the clipboard is most likely what the code should say: start with it.</summary>
    private async Task PrefillFromClipboardAsync()
    {
        try
        {
            if (Clipboard is null) return;
            #pragma warning disable CS0618 // the older text call reads the X11 and Wayland clipboards fine
            var text = (await Clipboard.GetTextAsync())?.Trim();
#pragma warning restore CS0618
            if (string.IsNullOrEmpty(text) || text.Length > 2000 || text.Contains('\n')) return;
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https")) return;
            if (C.Kind == "text" && C.Text == text) return;
            C.Kind = "text";
            C.Text = text;
            _prefilled = text;
            BuildControls();
            Render();
        }
        catch (Exception ex)
        {
            Log.Error("QR clipboard read failed", ex);
        }
    }

    // ------------------------------------------------------------------ preview

    private Control PreviewPane()
    {
        var dock = new DockPanel { Margin = new Thickness(22) };
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 14), Spacing = 4 };
        head.Children.Add(new TextBlock { Text = T("QR code maker").ToUpper(Culture), FontFamily = SpaceTheme.DisplayFont, FontSize = 26, Foreground = SpaceTheme.SunBrush });
        head.Children.Add(Hint(T("Type what the code should say, then make it yours. The preview is scan-checked as you go. Everything is kept for next time.")));
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);

        var under = new StackPanel();
        under.Children.Add(_check);
        under.Children.Add(_note);
        var actions = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        foreach (var b in new[]
        {
            Ui.ActionButton(T("Copy"), null, T("Copy the picture (Ctrl+C)"), () => _ = CopyAsync(), primary: true),
            Ui.ActionButton(T("Save PNG…"), null, T("Save as a picture (Ctrl+S)"), () => _ = SaveAsync("png")),
            Ui.ActionButton(T("Save SVG…"), null, T("Sharp at any size: for print and design apps"), () => _ = SaveAsync("svg")),
            Ui.ActionButton(T("Copy SVG"), null, T("Copy the SVG code (Figma, web pages)"), () => _ = CopySvgAsync()),
        })
        {
            b.Margin = new Thickness(0, 0, 8, 8);
            actions.Children.Add(b);
        }
        under.Children.Add(actions);
        var sizes = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        sizes.Children.Add(new TextBlock { Text = T("PNG size"), FontSize = 12, Foreground = SpaceTheme.DustBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 6) });
        var sizeChips = new List<(Border, int)>();
        foreach (var px in new[] { 512, 1024, 2048, 4096 })
        {
            var v = px;
            var chip = Chip($"{v} px", () => { S.QrExportSize = v; foreach (var (c, n) in sizeChips) Paint(c, n == v); _app.SaveSettings(); });
            sizeChips.Add((chip, v));
            Paint(chip, S.QrExportSize == v);
            sizes.Children.Add(chip);
        }
        under.Children.Add(sizes);
        DockPanel.SetDock(under, Dock.Bottom);
        dock.Children.Add(under);

        dock.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(12), BorderBrush = SpaceTheme.NavyLightBrush, BorderThickness = new Thickness(1),
            Background = StyleStudioWindow.Checker(), Padding = new Thickness(26), Child = _preview,
        });
        return dock;
    }

    protected override void Changed() { _debounce.Stop(); _debounce.Start(); }

    private (QrMatrix? Matrix, string Payload, bool Sample) Encode(QrDesign d)
    {
        var payload = C.Payload();
        var sample = payload.Length == 0;
        if (sample) payload = "https://cometsnap.com";
        return (QrEncoder.Encode(payload, d.EffectiveErrorCorrection), payload, sample);
    }

    private void Render()
    {
        var version = ++_version;
        var design = D.Normalized();
        var (matrix, payload, sample) = Encode(design);
        _empty = sample;
        _preview.Opacity = sample ? 0.35 : 1;
        if (matrix is null)
        {
            _preview.Source = null;
            ShowCheck(false, T("Too much for one QR code. Make the text shorter (a QR code holds about 2,900 letters)."));
            _note.Text = "";
            return;
        }
        var logo = QrPictures.Logo(design);
        if (design.LogoKind == "file" && logo is null)
            _note.Text = T("The picture can't be read. Pick a PNG, JPG, BMP or GIF file.");
        Task.Run(() => QrArt.Render(matrix, design, 640, logo)).ContinueWith(t =>
        {
            if (t.IsFaulted) { Log.Error("QR preview failed", t.Exception!); return; }
            Dispatcher.UIThread.Post(() =>
            {
                if (version != _version) return;
                var (pixels, layout) = t.Result;
                var image = QrPictures.Finish(pixels, layout, design);
                _preview.Source = image;
                var info = F("{0} x {0} squares · error correction {1}", matrix.Size, design.EffectiveErrorCorrection);
                _note.Text = sample ? T("Type something in \"What's in it\" to make your code.")
                    : _prefilled is not null && C.Text == _prefilled ? T("Filled in with the link on your clipboard.") + " · " + info : info;
                if (sample) { _check.Text = ""; return; }
                var px = QrPictures.Pixels(image);
                Task.Run(() => ScanCheck(px, payload)).ContinueWith(c => Dispatcher.UIThread.Post(() =>
                {
                    if (version != _version || c.IsFaulted) return;
                    ShowCheck(c.Result, c.Result ? T("Scans fine") : T("Hard to scan. Try more contrast, a smaller logo, plainer eyes or a higher error correction."));
                }));
            });
        });
    }

    private static bool ScanCheck(QrLogoPixels p, string payload)
    {
        var flat = new byte[p.Bgra.Length];
        for (var i = 0; i < flat.Length; i += 4)
        {
            var a = p.Bgra[i + 3] / 255.0;
            for (var c = 0; c < 3; c++) flat[i + c] = (byte)(p.Bgra[i + c] * a + 255 * (1 - a));
            flat[i + 3] = 255;
        }
        return CodeScanner.FindQr(flat, p.Width, p.Height, p.Width * 4)?.Text == payload;
    }

    private void ShowCheck(bool ok, string text)
    {
        _check.Text = (ok ? "✓ " : "⚠ ") + text;
        _check.Foreground = ok ? new ImmutableSolidColorBrush(Color.FromRgb(0x34, 0xC7, 0x59)) : SpaceTheme.SunBrush;
    }

    // ------------------------------------------------------------------ export

    private Bitmap? Final()
    {
        var design = D.Normalized();
        var (matrix, _, sample) = Encode(design);
        if (matrix is null || sample)
        {
            ShowCheck(false, sample ? T("Type something in \"What's in it\" first.") : T("Too much for one QR code. Make the text shorter (a QR code holds about 2,900 letters)."));
            return null;
        }
        var (pixels, layout) = QrArt.Render(matrix, design, S.QrExportSize, QrPictures.Logo(design));
        return QrPictures.Finish(pixels, layout, design);
    }

    private string? FinalSvg()
    {
        var design = D.Normalized();
        var (matrix, _, sample) = Encode(design);
        if (matrix is null || sample) { Final(); return null; }
        return QrArt.Svg(matrix, design, S.QrExportSize, QrPictures.SvgLogo(design), QrPictures.CaptionFont);
    }

    private async Task CopyAsync()
    {
        if (Final() is not { } image) return;
        if (await _app.Clipboard.SetPngAsync(CaptureStore.EncodePng(image))) Flash(T("Copied! Paste it anywhere."));
    }

    private async Task CopySvgAsync()
    {
        if (FinalSvg() is not { } svg) return;
        await _app.Clipboard.SetTextAsync(svg);
        Flash(T("SVG code copied."));
    }

    private async Task SaveAsync(string? kind)
    {
        if (_empty) { Final(); return; }
        IStorageFolder? start = null;
        try { start = await StorageProvider.TryGetFolderFromPathAsync(_app.CapturesFolder); } catch { /* fine */ }
        var png = new FilePickerFileType(T("PNG image")) { Patterns = new[] { "*.png" } };
        var svgType = new FilePickerFileType(T("SVG image")) { Patterns = new[] { "*.svg" } };
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = T("Save QR code"),
            SuggestedFileName = SuggestedName() + (kind == "svg" ? ".svg" : ".png"),
            DefaultExtension = kind == "svg" ? "svg" : "png",
            SuggestedStartLocation = start,
            FileTypeChoices = kind == "svg" ? new[] { svgType, png } : new[] { png, svgType },
        });
        if (file is null) return;
        try
        {
            byte[] bytes;
            if (file.Name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                if (FinalSvg() is not { } svg) return;
                bytes = System.Text.Encoding.UTF8.GetBytes(svg);
            }
            else
            {
                if (Final() is not { } image) return;
                bytes = CaptureStore.EncodePng(image);
            }
            await using (var s = await file.OpenWriteAsync())
                await s.WriteAsync(bytes);
            Flash(F("Saved: {0}", file.Name));
        }
        catch (Exception ex)
        {
            Log.Error("QR save failed", ex);
            ShowCheck(false, T("Could not save the file.") + " " + ex.Message);
        }
    }

    private string SuggestedName()
    {
        string part = C.Kind switch
        {
            "wifi" => "wifi-" + C.WifiName,
            "contact" => (C.FirstName + " " + C.LastName).Trim(),
            "email" => C.EmailTo,
            "sms" or "phone" => C.PhoneNumber,
            "location" => "location",
            _ => Uri.TryCreate(C.Text.Trim(), UriKind.Absolute, out var u) && u.Host.Length > 0 ? u.Host : "",
        };
        var clean = new string(part.Select(c => Path.GetInvalidFileNameChars().Contains(c) || char.IsWhiteSpace(c) ? '-' : c).ToArray()).Trim('-');
        if (clean.Length > 40) clean = clean[..40];
        return clean.Length > 0 ? "qr-" + clean : "qr-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss");
    }

    private async void Flash(string text)
    {
        ShowCheck(true, text);
        await Task.Delay(2200);
        Render();
    }

    // ------------------------------------------------------------------ controls

    internal static string KindName(string kind) => kind switch
    {
        "wifi" => T("Wi-Fi"),
        "contact" => T("Contact card"),
        "email" => T("Email"),
        "sms" => T("Text message"),
        "phone" => T("Phone call"),
        "location" => T("Location"),
        _ => T("Link or text"),
    };

    internal static string ShapeName(string id) => id switch
    {
        "square" => T("Square"),
        "rounded" => T("Rounded"),
        "dots" => T("Dots"),
        "fluid" => T("Fluid"),
        "classy" => T("Classy"),
        "diamond" => T("Diamond"),
        "lines" => T("Lines"),
        "stars" => T("Sparkles"),
        "circle" => T("Circle"),
        "leaf" => T("Leaf"),
        "soft" => T("Soft"),
        "octagon" => T("Octagon"),
        _ => id,
    };

    internal static string PresetName(string id) => id switch
    {
        "classic" => T("Classic"),
        "soft" => T("Soft"),
        "comet" => T("Comet"),
        "sunset" => T("Sunset"),
        "neon" => T("Neon"),
        "ocean" => T("Ocean"),
        "candy" => T("Candy"),
        "ink" => T("Ink"),
        _ => id,
    };

    internal static string IconName(QrIcon icon) => QrIcons.IsBrand(icon.Id) ? icon.Name : icon.Id switch
    {
        "link" => T("Link"),
        "web" => T("Website"),
        "wifi" => T("Wi-Fi"),
        "email" => T("Email"),
        "phone" => T("Phone"),
        "chat" => T("Message"),
        "location" => T("Location"),
        "heart" => T("Heart"),
        "star" => T("Star"),
        "play" => T("Video"),
        "music" => T("Music"),
        "camera" => T("Camera"),
        "shop" => T("Shop"),
        "calendar" => T("Calendar"),
        "person" => T("Contact"),
        "ticket" => T("Ticket"),
        "gift" => T("Gift"),
        "coffee" => T("Coffee"),
        "food" => T("Food"),
        "home" => T("Home"),
        "rocket" => T("Rocket"),
        _ => icon.Name,
    };

    private WrapPanel Chips(IEnumerable<(string Id, string Name)> items, string current, Action<string> pick)
    {
        var wrap = new WrapPanel();
        foreach (var (id, name) in items)
        {
            var v = id;
            var chip = Chip(name, () => pick(v));
            Paint(chip, current == v);
            wrap.Children.Add(chip);
        }
        return wrap;
    }

    private void BuildControls()
    {
        _controls.Children.Clear();

        // ---- content
        _controls.Children.Add(Section(T("What's in it")));
        var contentBody = new StackPanel { Spacing = 4 };
        void BuildContent()
        {
            contentBody.Children.Clear();
            contentBody.Children.Add(Chips(QrContent.Kinds.Select(k => (k, KindName(k))), C.Kind, k => { C.Kind = k; BuildContent(); Changed(); }));
            switch (C.Kind)
            {
                case "wifi":
                    contentBody.Children.Add(Field(T("Network name"), C.WifiName, v => C.WifiName = v));
                    var sec = Chips(new[] { ("WPA", "WPA / WPA2 / WPA3"), ("WEP", "WEP"), ("nopass", T("No password")) }, C.WifiSecurity, v => { C.WifiSecurity = v; BuildContent(); Changed(); });
                    sec.Margin = new Thickness(108, 0, 0, 0);
                    contentBody.Children.Add(sec);
                    if (C.WifiSecurity != "nopass") contentBody.Children.Add(Field(T("Password"), C.WifiPassword, v => C.WifiPassword = v));
                    contentBody.Children.Add(Toggle(T("Hidden network"), C.WifiHidden, v => C.WifiHidden = v));
                    contentBody.Children.Add(Hint(T("Phones join the network when they scan it. No typing.")));
                    break;
                case "contact":
                    contentBody.Children.Add(Field(T("First name"), C.FirstName, v => C.FirstName = v));
                    contentBody.Children.Add(Field(T("Last name"), C.LastName, v => C.LastName = v));
                    contentBody.Children.Add(Field(T("Company"), C.Organization, v => C.Organization = v));
                    contentBody.Children.Add(Field(T("Job title"), C.JobTitle, v => C.JobTitle = v));
                    contentBody.Children.Add(Field(T("Phone"), C.Phone, v => C.Phone = v));
                    contentBody.Children.Add(Field(T("Email"), C.Email, v => C.Email = v));
                    contentBody.Children.Add(Field(T("Website"), C.Website, v => C.Website = v));
                    contentBody.Children.Add(Field(T("Address"), C.Address, v => C.Address = v));
                    contentBody.Children.Add(Hint(T("Phones offer to save the contact when they scan it.")));
                    break;
                case "email":
                    contentBody.Children.Add(Field(T("To"), C.EmailTo, v => C.EmailTo = v));
                    contentBody.Children.Add(Field(T("Subject"), C.EmailSubject, v => C.EmailSubject = v));
                    contentBody.Children.Add(Field(T("Message"), C.EmailBody, v => C.EmailBody = v, multiline: true));
                    break;
                case "sms":
                    contentBody.Children.Add(Field(T("Phone number"), C.PhoneNumber, v => C.PhoneNumber = v));
                    contentBody.Children.Add(Field(T("Message"), C.SmsBody, v => C.SmsBody = v, multiline: true));
                    break;
                case "phone":
                    contentBody.Children.Add(Field(T("Phone number"), C.PhoneNumber, v => C.PhoneNumber = v));
                    break;
                case "location":
                    contentBody.Children.Add(Field(T("Latitude"), C.Latitude, v => C.Latitude = v));
                    contentBody.Children.Add(Field(T("Longitude"), C.Longitude, v => C.Longitude = v));
                    contentBody.Children.Add(Hint(T("For example 46.2044 and 6.1432. Opens in the phone's map app.")));
                    break;
                default:
                    contentBody.Children.Add(Field("", C.Text, v => C.Text = v, multiline: true, focus: true));
                    contentBody.Children.Add(Hint(T("A link opens in the browser when scanned. Any other text is shown as is.")));
                    break;
            }
        }
        BuildContent();
        _controls.Children.Add(contentBody);

        // ---- presets
        _controls.Children.Add(Section(T("Start from")));
        _controls.Children.Add(Hint(T("A starting point. Then change anything below. Your logo and caption stay.")));
        _controls.Children.Add(Chips(QrPresets.All.Select(p => (p.Id, PresetName(p.Id))), "", id => { S.QrDesign = QrPresets.Apply(id, D); BuildControls(); Changed(); }));

        // ---- dots and eyes
        _controls.Children.Add(Section(T("Dots")));
        _controls.Children.Add(Tiles(QrShapes.Dots, D.DotShape, v => D.DotShape = v, id => new QrDesign { DotShape = id, EyeFrameShape = "square", EyeBallShape = "square" }, false));
        _controls.Children.Add(Slider(T("Dot size"), 60, 100, D.DotScale, v => D.DotScale = v, "%"));
        _controls.Children.Add(Section(T("Corner eyes")));
        _controls.Children.Add(Hint(T("The three big squares phones look for first. Outer frame:")));
        _controls.Children.Add(Tiles(QrShapes.EyeFrames, D.EyeFrameShape, v => D.EyeFrameShape = v, id => new QrDesign { EyeFrameShape = id, EyeBallShape = "square", DotShape = "square" }, true));
        _controls.Children.Add(Hint(T("Center:")));
        _controls.Children.Add(Tiles(QrShapes.EyeBalls, D.EyeBallShape, v => D.EyeBallShape = v, id => new QrDesign { EyeBallShape = id, EyeFrameShape = "square", DotShape = "square" }, true));

        // ---- colors
        _controls.Children.Add(Section(T("Colors")));
        var colorBody = new StackPanel { Spacing = 4 };
        void BuildColors()
        {
            colorBody.Children.Clear();
            colorBody.Children.Add(Chips(new[] { ("solid", T("One color")), ("linear", T("Gradient")), ("radial", T("Radial gradient")) }, D.FillMode, v => { D.FillMode = v; BuildColors(); Changed(); }));
            colorBody.Children.Add(ColorRow(D.FillMode == "solid" ? T("Color") : T("First color"), D.Color, v => D.Color = v));
            if (D.FillMode != "solid") colorBody.Children.Add(ColorRow(T("Second color"), D.Color2, v => D.Color2 = v));
            if (D.FillMode == "linear") colorBody.Children.Add(Slider(T("Angle"), 0, 359, D.GradientAngle, v => D.GradientAngle = v, "°"));
            colorBody.Children.Add(Hint(T("Dark on light scans best. Keep the gradient's colors both dark enough.")));
        }
        BuildColors();
        _controls.Children.Add(colorBody);
        var eyes = Group(T("Eyes in their own colors"), D.CustomEyeColors, v => D.CustomEyeColors = v);
        eyes.Children.Add(ColorRow(T("Frame"), D.EyeFrameColor, v => D.EyeFrameColor = v));
        eyes.Children.Add(ColorRow(T("Center"), D.EyeBallColor, v => D.EyeBallColor = v));

        // ---- background
        _controls.Children.Add(Section(T("Background")));
        var backBody = new StackPanel { Spacing = 4 };
        void BuildBack()
        {
            backBody.Children.Clear();
            backBody.Children.Add(Chips(new[] { ("color", T("Color")), ("gradient", T("Gradient")), ("none", T("See-through")) }, D.BackgroundMode, v => { D.BackgroundMode = v; BuildBack(); Changed(); }));
            if (D.BackgroundMode != "none") backBody.Children.Add(ColorRow(D.BackgroundMode == "gradient" ? T("Top color") : T("Color"), D.Background, v => D.Background = v));
            if (D.BackgroundMode == "gradient") backBody.Children.Add(ColorRow(T("Bottom color"), D.Background2, v => D.Background2 = v));
            if (D.BackgroundMode == "none") backBody.Children.Add(Hint(T("PNG and SVG keep it see-through. Put it on a light surface so it scans.")));
            backBody.Children.Add(Slider(T("Rounded corners"), 0, 50, D.BackgroundRadius, v => D.BackgroundRadius = v, "%"));
            backBody.Children.Add(Slider(T("Margin"), 0, 10, D.QuietZone, v => D.QuietZone = v, T("sq.")));
            backBody.Children.Add(Hint(T("Scanners like an empty margin around the code (3 or 4 squares).")));
        }
        BuildBack();
        _controls.Children.Add(backBody);

        // ---- logo
        _controls.Children.Add(Section(T("Logo in the middle")));
        var logoBody = new StackPanel { Spacing = 4 };
        void BuildLogo()
        {
            logoBody.Children.Clear();
            var grid = new WrapPanel();
            grid.Children.Add(LogoTile(new TextBlock { Text = "∅", FontSize = 18, Foreground = SpaceTheme.DustBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                T("No logo"), D.LogoKind == "none", () => { D.LogoKind = "none"; BuildLogo(); Changed(); }));
            grid.Children.Add(LogoTile(new Image { Source = SpaceTheme.Logo, Width = 30, Height = 30 }, "Cometsnap", D.LogoKind == "cometsnap", () =>
            {
                D.LogoKind = "cometsnap";
                if (D.LogoColorMode == "match") D.LogoColorMode = "original";
                BuildLogo(); Changed();
            }));
            grid.Children.Add(LogoTile(new TextBlock { Text = "🖼", FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                T("Your picture…"), D.LogoKind == "file", () => _ = PickPictureAsync()));
            foreach (var icon in QrIcons.All)
            {
                var ic = icon;
                var glyph = new Avalonia.Controls.Shapes.Path
                {
                    Data = Geometry.Parse("F1 " + ic.Path), Fill = SpaceTheme.StarWhiteBrush, Stretch = Stretch.Uniform, Width = 22, Height = 22,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                };
                grid.Children.Add(LogoTile(glyph, IconName(ic), D.LogoKind == "icon" && D.LogoIcon == ic.Id, () =>
                {
                    D.LogoKind = "icon";
                    D.LogoIcon = ic.Id;
                    if (D.LogoColorMode == "original") D.LogoColorMode = "match";
                    BuildLogo(); Changed();
                }));
            }
            logoBody.Children.Add(grid);
            if (D.LogoKind == "file")
                logoBody.Children.Add(Hint(File.Exists(D.LogoFile) ? Path.GetFileName(D.LogoFile) : T("Pick a PNG, JPG, BMP or GIF file.")));
            if (D.LogoKind == "none") return;
            logoBody.Children.Add(Slider(T("Size"), 10, 30, D.LogoSize, v => D.LogoSize = v, "%"));
            var options = new List<(string, string)>();
            if (D.LogoKind != "icon") options.Add(("original", T("Original colors")));
            options.Add(("match", T("Like the code")));
            options.Add(("color", T("One color")));
            logoBody.Children.Add(Chips(options, D.Normalized().LogoColorMode, v => { D.LogoColorMode = v; BuildLogo(); Changed(); }));
            if (D.Normalized().LogoColorMode == "color") logoBody.Children.Add(ColorRow(T("Logo color"), D.LogoColor, v => D.LogoColor = v));
            logoBody.Children.Add(new TextBlock { Text = T("Plate behind the logo"), FontSize = 13, Margin = new Thickness(0, 6, 0, 4) });
            logoBody.Children.Add(Chips(new[] { ("none", T("None")), ("square", T("Square")), ("rounded", T("Rounded")), ("circle", T("Circle")) }, D.LogoPlate, v => { D.LogoPlate = v; BuildLogo(); Changed(); }));
            if (D.LogoPlate != "none") logoBody.Children.Add(Slider(T("Space around"), 0, 40, D.LogoPadding, v => D.LogoPadding = v, "%"));
            else logoBody.Children.Add(Toggle(T("Clear the dots behind it"), D.ClearBehindLogo, v => D.ClearBehindLogo = v));
            logoBody.Children.Add(Hint(T("A logo hides some dots: the code then uses the strongest error correction so it still scans.")));
        }
        BuildLogo();
        _controls.Children.Add(logoBody);

        // ---- frame
        _controls.Children.Add(Section(T("Frame and caption")));
        var frameBody = new StackPanel { Spacing = 4 };
        void BuildFrame()
        {
            frameBody.Children.Clear();
            frameBody.Children.Add(Chips(new[] { ("none", T("None")), ("box", T("Box")), ("banner", T("Banner")), ("pill", T("Pill")) }, D.FrameKind, v => { D.FrameKind = v; BuildFrame(); Changed(); }));
            if (D.FrameKind == "none") return;
            frameBody.Children.Add(Field(T("Caption"), D.FrameText, v => D.FrameText = v));
            var ideas = Chips(new[] { T("SCAN ME"), T("Free Wi-Fi"), T("Menu"), T("Follow us"), T("Pay here") }.Select(t => (t, t)), "", t => { D.FrameText = t; BuildFrame(); Changed(); });
            ideas.Margin = new Thickness(108, 0, 0, 0);
            frameBody.Children.Add(ideas);
            frameBody.Children.Add(ColorRow(T("Frame color"), D.FrameColor, v => D.FrameColor = v));
            frameBody.Children.Add(ColorRow(T("Text color"), D.FrameTextColor, v => D.FrameTextColor = v));
        }
        BuildFrame();
        _controls.Children.Add(frameBody);

        // ---- error correction
        _controls.Children.Add(Section(T("Error correction")));
        var eccBody = new StackPanel();
        void BuildEcc()
        {
            eccBody.Children.Clear();
            eccBody.Children.Add(Chips(new[] { ("auto", T("Automatic")), ("L", "L 7%"), ("M", "M 15%"), ("Q", "Q 25%"), ("H", "H 30%") }, D.ErrorCorrection, v => { D.ErrorCorrection = v; BuildEcc(); Changed(); }));
        }
        BuildEcc();
        _controls.Children.Add(eccBody);
        _controls.Children.Add(Hint(T("How much of the code can be hidden or damaged and still scan. Higher means more dots. Automatic picks H with a logo, M without.")));
    }

    // ------------------------------------------------------------------ building blocks

    private static QrMatrix? _tileMatrix;

    private Control Tiles(IReadOnlyList<string> ids, string current, Action<string> set, Func<string, QrDesign> sample, bool showEye)
    {
        _tileMatrix ??= QrEncoder.Encode("COMETSNAP", 'L');
        var panel = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        var tiles = new List<(Border, string)>();
        foreach (var id in ids)
        {
            var sid = id;
            IImage? img = null;
            if (_tileMatrix is not null)
            {
                var d = sample(sid);
                d.Color = "#EEF1FF";
                d.BackgroundMode = "none";
                d.QuietZone = 1;
                var (px, l) = QrArt.Render(_tileMatrix, d, 230);
                var bmp = QrPictures.ToBitmap(px);
                var m = l.Module;
                var crop = showEye ? new Avalonia.PixelRect(0, 0, (int)(m * 9), (int)(m * 9)) : new Avalonia.PixelRect((int)(m * 8), (int)(m * 8), (int)(m * 9), (int)(m * 9));
                img = new CroppedBitmap(bmp, crop);
            }
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new Image { Source = img, Width = 46, Height = 46, HorizontalAlignment = HorizontalAlignment.Center });
            stack.Children.Add(new TextBlock { Text = ShapeName(sid), FontSize = 11, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var b = new Border
            {
                Width = 78, Padding = new Thickness(6), Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(2), Cursor = new Cursor(StandardCursorType.Hand), Child = stack,
            };
            ToolTip.SetTip(b, ShapeName(sid));
            static void PaintTile(Border t, bool on)
            {
                t.Background = on ? SpaceTheme.WithAlpha(SpaceTheme.CometBlueBrush.Color, 0x55) : SpaceTheme.NavyBrush;
                t.BorderBrush = on ? SpaceTheme.CometBlueBrush : SpaceTheme.NavyLightBrush;
            }
            b.PointerPressed += (_, e) =>
            {
                e.Handled = true;
                set(sid);
                foreach (var (t, tid) in tiles) PaintTile(t, tid == sid);
                Changed();
            };
            tiles.Add((b, sid));
            PaintTile(b, sid == current);
            panel.Children.Add(b);
        }
        return panel;
    }

    private static Border LogoTile(Control content, string tip, bool selected, Action click)
    {
        var b = new Border
        {
            Width = 44, Height = 44, Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(2),
            Background = selected ? SpaceTheme.WithAlpha(SpaceTheme.CometBlueBrush.Color, 0x55) : SpaceTheme.NavyBrush,
            BorderBrush = selected ? SpaceTheme.CometBlueBrush : SpaceTheme.NavyLightBrush,
            Cursor = new Cursor(StandardCursorType.Hand), Child = content,
        };
        ToolTip.SetTip(b, tip);
        b.PointerPressed += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    private async Task PickPictureAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = T("Pick a logo"),
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType(T("Pictures")) { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.webp" } } },
        });
        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (path is null)
        {
            if (File.Exists(D.LogoFile)) { D.LogoKind = "file"; BuildControls(); Changed(); }
            return;
        }
        D.LogoFile = path;
        D.LogoKind = "file";
        D.LogoColorMode = "original";
        BuildControls();
        Changed();
    }

    private Control Field(string title, string value, Action<string> set, bool multiline = false, bool focus = false)
    {
        var grid = new Grid { ColumnDefinitions = title.Length > 0 ? new ColumnDefinitions("108,*") : new ColumnDefinitions("*"), Margin = new Thickness(0, 0, 0, 4) };
        if (title.Length > 0)
            grid.Children.Add(new TextBlock { Text = title, FontSize = 13, VerticalAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center, Margin = new Thickness(0, multiline ? 6 : 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
        var box = new TextBox
        {
            Text = value, FontSize = 13, MinHeight = multiline ? 72 : 28, MaxHeight = multiline ? 180 : double.PositiveInfinity,
            AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, Padding = new Thickness(6, 4),
        };
        box.TextChanged += (_, _) => { set(box.Text ?? ""); Changed(); };
        if (title.Length > 0) Grid.SetColumn(box, 1);
        grid.Children.Add(box);
        if (focus) box.AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => { box.Focus(); box.SelectAll(); });
        return grid;
    }

    private Control Toggle(string title, bool value, Action<bool> set)
    {
        var box = new CheckBox { IsChecked = value, Content = new TextBlock { Text = title, FontSize = 13 }, Margin = new Thickness(0, 2, 0, 4) };
        box.IsCheckedChanged += (_, _) => { set(box.IsChecked == true); Changed(); };
        return box;
    }
}
