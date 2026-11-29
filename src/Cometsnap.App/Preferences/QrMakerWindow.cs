using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Cometsnap.App.Services;
using Cometsnap.App.Theme;
using Cometsnap.Core.Diagnostics;
using Cometsnap.Core.Localization;
using Cometsnap.Core.QrCodes;
using Cometsnap.Core.Scanning;
using Cometsnap.Core.Settings;
using Cometsnap.Core.Styling;

namespace Cometsnap.App.Preferences;

/// <summary>
/// The QR code maker: what the code says (a link, Wi-Fi, a contact card...), then its whole look
/// (dot and eye shapes, colors and gradients, a logo in the middle, a frame with a caption), with a
/// big live preview that is scan-checked as you go. Copy, save as PNG or SVG, or drag it out.
/// Everything is kept for next time.
/// </summary>
public sealed class QrMakerWindow : StudioWindow
{
    private readonly CometApp _app;
    private readonly Image _preview = new() { Stretch = Stretch.Uniform, Cursor = Cursors.Hand };
    private readonly TextBlock _check = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
    private readonly TextBlock _note = new() { FontSize = 12, Foreground = SpaceTheme.DustBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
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
        if (S.QrDesign.FrameText == "SCAN ME") S.QrDesign.FrameText = L.T("SCAN ME");
        PrefillFromClipboard();

        Title = L.T("QR code maker");
        Width = 1120;
        Height = 800;
        MinWidth = 800;
        MinHeight = 560;
        _debounce = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(60) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Render(); _app.TrySaveSettings(); };
        Closed += (_, _) => { _debounce.Stop(); _app.TrySaveSettings(); };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && Keyboard.FocusedElement is not TextBox) { e.Handled = true; Copy(); }
            else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; Save(); }
            else if (e.Key == Key.Escape) Close();
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(460) });
        grid.Children.Add(PreviewPane());
        var scroll = new ScrollViewer { Content = _controls, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = SpaceTheme.NebulaBrush };
        Grid.SetColumn(scroll, 1);
        grid.Children.Add(scroll);
        Content = grid;
        BuildControls();
        Render();
    }

    /// <summary>A link on the clipboard is most likely what the code should say: start with it.</summary>
    private void PrefillFromClipboard()
    {
        try
        {
            if (!Clipboard.ContainsText()) return;
            var text = Clipboard.GetText().Trim();
            if (text.Length is 0 or > 2000 || text.Contains('\n')) return;
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != "http" && uri.Scheme != "https")) return;
            if (C.Kind == "text" && C.Text == text) return;
            C.Kind = "text";
            C.Text = text;
            _prefilled = text;
        }
        catch (Exception ex)
        {
            Log.Error("QR clipboard read failed", ex);
        }
    }

    // ------------------------------------------------------------------ preview

    private UIElement PreviewPane()
    {
        var dock = new DockPanel { Margin = new Thickness(24) };
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        head.Children.Add(new TextBlock { Text = L.T("QR code maker").ToUpper(L.Culture), FontFamily = SpaceTheme.DisplayFont, FontSize = 26, Foreground = SpaceTheme.StarWhiteBrush });
        head.Children.Add(new TextBlock
        {
            Text = L.T("Type what the code should say, then make it yours. The preview is scan-checked as you go. Everything is kept for next time."),
            Foreground = SpaceTheme.DustBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
        });
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);

        var under = new StackPanel();
        under.Children.Add(_check);
        under.Children.Add(_note);
        under.Children.Add(_actions);
        var sizes = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        sizes.Children.Add(new TextBlock { Text = L.T("PNG size"), Foreground = SpaceTheme.DustBrush, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 8) });
        var sizeChips = new List<(Border, int)>();
        foreach (var px in new[] { 512, 1024, 2048, 4096 })
        {
            var v = px;
            var chip = Chip($"{v} px", () => { S.QrExportSize = v; foreach (var (c, n) in sizeChips) Paint(c, n == v); _app.TrySaveSettings(); });
            sizeChips.Add((chip, v));
            Paint(chip, S.QrExportSize == v);
            sizes.Children.Add(chip);
        }
        under.Children.Add(sizes);
        DockPanel.SetDock(under, Dock.Bottom);
        dock.Children.Add(under);
        BuildActions();

        RenderOptions.SetBitmapScalingMode(_preview, BitmapScalingMode.HighQuality);
        _preview.ToolTip = L.T("Drag the code into any app");
        _preview.MouseLeftButtonDown += (_, e) => { e.Handled = true; DragCode(); };
        dock.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(12), BorderBrush = SpaceTheme.NavyLightBrush, BorderThickness = new Thickness(1),
            Background = StyleSample.Checker(), Padding = new Thickness(28), Child = _preview,
        });
        return dock;
    }

    private void BuildActions()
    {
        _actions.Children.Clear();
        _actions.Children.Add(ActionButton(L.T("Copy"), primary: true, Copy, L.T("Copy the picture (Ctrl+C)")));
        _actions.Children.Add(ActionButton(L.T("Save PNG…"), primary: false, () => Save("png"), L.T("Save as a picture (Ctrl+S)")));
        _actions.Children.Add(ActionButton(L.T("Save SVG…"), primary: false, () => Save("svg"), L.T("Sharp at any size: for print and design apps")));
        _actions.Children.Add(ActionButton(L.T("Copy SVG"), primary: false, CopySvg, L.T("Copy the SVG code (Figma, web pages)")));
    }

    private static Border ActionButton(string text, bool primary, Action click, string tip)
    {
        var normal = primary ? SpaceTheme.TerracottaBrush : SpaceTheme.NavyBrush;
        var hover = primary ? SpaceTheme.WithAlpha(SpaceTheme.Terracotta, 0xD0) : SpaceTheme.NavyLightBrush;
        var b = new Border
        {
            Background = normal, BorderBrush = SpaceTheme.NavyLightBrush, BorderThickness = new Thickness(primary ? 0 : 1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 8, 16, 8), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand,
            ToolTip = tip, Child = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold },
        };
        b.MouseEnter += (_, _) => b.Background = hover;
        b.MouseLeave += (_, _) => b.Background = normal;
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    protected override void Changed() { _debounce.Stop(); _debounce.Start(); }

    /// <summary>The text that goes in the code, the encoded squares, and whether it's a stand-in sample.</summary>
    private (QrMatrix? Matrix, string Payload, bool Sample) Encode(QrDesign d)
    {
        var payload = C.Payload();
        var sample = payload.Length == 0;
        if (sample) payload = "https://cometsnap.com";
        return (QrEncoder.Encode(payload, d.EffectiveErrorCorrection), payload, sample);
    }

    /// <summary>Renders the preview off the UI thread, then scan-checks it; only the newest one is shown.</summary>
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
            ShowCheck(false, L.T("Too much for one QR code. Make the text shorter (a QR code holds about 2,900 letters)."));
            _note.Text = "";
            return;
        }
        var logo = QrPictures.Logo(design);
        if (design.LogoKind == "file" && logo is null)
            _note.Text = L.T("The picture can't be read. Pick a PNG, JPG, BMP or GIF file.");
        Task.Run(() => QrArt.Render(matrix, design, 640, logo)).ContinueWith(t =>
        {
            if (version != _version) return;
            var (pixels, layout) = t.Result;
            var image = QrPictures.Finish(pixels, layout, design);
            _preview.Source = image;
            var info = L.F("{0} x {0} squares · error correction {1}", matrix.Size, design.EffectiveErrorCorrection);
            _note.Text = sample ? L.T("Type something in \"What's in it\" to make your code.")
                : _prefilled is not null && C.Text == _prefilled ? L.T("Filled in with the link on your clipboard.") + " · " + info : info;
            if (sample) { _check.Text = ""; return; }
            var (bgra, w, h) = QrPictures.Pixels(image);
            Task.Run(() => ScanCheck(bgra, w, h, payload)).ContinueWith(c =>
            {
                if (version != _version) return;
                ShowCheck(c.Result, c.Result
                    ? L.T("Scans fine")
                    : L.T("Hard to scan. Try more contrast, a smaller logo, plainer eyes or a higher error correction."));
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }, CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>Reads the finished picture back like a phone would (on white, as see-through PNGs usually are).</summary>
    private static bool ScanCheck(byte[] bgra, int w, int h, string payload)
    {
        var flat = new byte[bgra.Length];
        for (var i = 0; i < flat.Length; i += 4)
        {
            var a = bgra[i + 3] / 255.0;
            for (var c = 0; c < 3; c++) flat[i + c] = (byte)(bgra[i + c] * a + 255 * (1 - a));
            flat[i + 3] = 255;
        }
        return CodeScanner.FindQr(flat, w, h, w * 4)?.Text == payload;
    }

    private void ShowCheck(bool ok, string text)
    {
        _check.Text = (ok ? "✓ " : "⚠ ") + text;
        _check.Foreground = ok ? new SolidColorBrush(Color.FromRgb(0x34, 0xC7, 0x59)) : SpaceTheme.SunBrush;
    }

    // ------------------------------------------------------------------ export

    /// <summary>The finished code at the export size, or null (nothing typed yet, or too long).</summary>
    private BitmapSource? Final()
    {
        var design = D.Normalized();
        var (matrix, _, sample) = Encode(design);
        if (matrix is null || sample)
        {
            ShowCheck(false, sample ? L.T("Type something in \"What's in it\" first.") : L.T("Too much for one QR code. Make the text shorter (a QR code holds about 2,900 letters)."));
            return null;
        }
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            var (pixels, layout) = QrArt.Render(matrix, design, S.QrExportSize, QrPictures.Logo(design));
            return QrPictures.Finish(pixels, layout, design);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private string? FinalSvg()
    {
        var design = D.Normalized();
        var (matrix, _, sample) = Encode(design);
        if (matrix is null || sample) { Final(); return null; }
        return QrArt.Svg(matrix, design, S.QrExportSize, QrPictures.SvgLogo(design), "Segoe UI, Helvetica, Arial, sans-serif");
    }

    private void Copy()
    {
        if (Final() is not { } image) return;
        if (ClipboardService.SetImage(image)) Flash(L.T("Copied! Paste it anywhere."));
    }

    private void CopySvg()
    {
        if (FinalSvg() is not { } svg) return;
        if (ClipboardService.SetText(svg)) Flash(L.T("SVG code copied."));
    }

    private void Save() => Save(null);

    private void Save(string? kind)
    {
        if (_empty) { Final(); return; }
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = L.T("Save QR code"),
            FileName = SuggestedName(),
            Filter = L.T("PNG image") + " (*.png)|*.png|" + L.T("SVG image") + " (*.svg)|*.svg",
            FilterIndex = kind == "svg" ? 2 : 1,
            InitialDirectory = Directory.Exists(_app.CapturesFolder) ? _app.CapturesFolder : "",
            AddExtension = true,
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            if (dialog.FileName.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                if (FinalSvg() is not { } svg) return;
                File.WriteAllText(dialog.FileName, svg);
            }
            else
            {
                if (Final() is not { } image) return;
                File.WriteAllBytes(dialog.FileName, QrPictures.Png(image));
            }
            Flash(L.F("Saved: {0}", Path.GetFileName(dialog.FileName)));
        }
        catch (Exception ex)
        {
            Log.Error("QR save failed", ex);
            ShowCheck(false, L.T("Could not save the file.") + " " + ex.Message);
        }
    }

    private void DragCode()
    {
        if (_empty || Final() is not { } image) return;
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "Cometsnap");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, SuggestedName() + ".png");
            File.WriteAllBytes(path, QrPictures.Png(image));
            DragOut.Start(_preview, path, image, _preview.Source);
        }
        catch (Exception ex)
        {
            Log.Error("QR drag failed", ex);
        }
    }

    /// <summary>"qr-cometsnap.com", "qr-wifi-HomeNet"... or a date.</summary>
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
        "wifi" => L.T("Wi-Fi"),
        "contact" => L.T("Contact card"),
        "email" => L.T("Email"),
        "sms" => L.T("Text message"),
        "phone" => L.T("Phone call"),
        "location" => L.T("Location"),
        _ => L.T("Link or text"),
    };

    internal static string ShapeName(string id) => id switch
    {
        "square" => L.T("Square"),
        "rounded" => L.T("Rounded"),
        "dots" => L.T("Dots"),
        "fluid" => L.T("Fluid"),
        "classy" => L.T("Classy"),
        "diamond" => L.T("Diamond"),
        "lines" => L.T("Lines"),
        "stars" => L.T("Sparkles"),
        "circle" => L.T("Circle"),
        "leaf" => L.T("Leaf"),
        "soft" => L.T("Soft"),
        "octagon" => L.T("Octagon"),
        _ => id,
    };

    internal static string PresetName(string id) => id switch
    {
        "classic" => L.T("Classic"),
        "soft" => L.T("Soft"),
        "comet" => L.T("Comet"),
        "sunset" => L.T("Sunset"),
        "neon" => L.T("Neon"),
        "ocean" => L.T("Ocean"),
        "candy" => L.T("Candy"),
        "ink" => L.T("Ink"),
        _ => id,
    };

    internal static string IconName(QrIcon icon) => QrIcons.IsBrand(icon.Id) ? icon.Name : icon.Id switch
    {
        "link" => L.T("Link"),
        "web" => L.T("Website"),
        "wifi" => L.T("Wi-Fi"),
        "email" => L.T("Email"),
        "phone" => L.T("Phone"),
        "chat" => L.T("Message"),
        "location" => L.T("Location"),
        "heart" => L.T("Heart"),
        "star" => L.T("Star"),
        "play" => L.T("Video"),
        "music" => L.T("Music"),
        "camera" => L.T("Camera"),
        "shop" => L.T("Shop"),
        "calendar" => L.T("Calendar"),
        "person" => L.T("Contact"),
        "ticket" => L.T("Ticket"),
        "gift" => L.T("Gift"),
        "coffee" => L.T("Coffee"),
        "food" => L.T("Food"),
        "home" => L.T("Home"),
        "rocket" => L.T("Rocket"),
        _ => icon.Name,
    };

    private void BuildControls()
    {
        _controls.Children.Clear();

        // ---- content
        Section(L.T("What's in it"));
        var contentBody = new StackPanel();
        void BuildContent()
        {
            contentBody.Children.Clear();
            var kinds = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var k in QrContent.Kinds)
            {
                var kind = k;
                var chip = Chip(KindName(kind), () => { C.Kind = kind; BuildContent(); Changed(); });
                Paint(chip, C.Kind == kind);
                kinds.Children.Add(chip);
            }
            contentBody.Children.Add(kinds);
            switch (C.Kind)
            {
                case "wifi":
                    contentBody.Children.Add(Field(L.T("Network name"), C.WifiName, v => C.WifiName = v));
                    var sec = new WrapPanel { Margin = new Thickness(112, 0, 0, 4) };
                    foreach (var (id, name) in new[] { ("WPA", "WPA / WPA2 / WPA3"), ("WEP", "WEP"), ("nopass", L.T("No password")) })
                    {
                        var sid = id;
                        var chip = Chip(name, () => { C.WifiSecurity = sid; BuildContent(); Changed(); });
                        Paint(chip, C.WifiSecurity == sid);
                        sec.Children.Add(chip);
                    }
                    contentBody.Children.Add(sec);
                    if (C.WifiSecurity != "nopass") contentBody.Children.Add(Field(L.T("Password"), C.WifiPassword, v => C.WifiPassword = v));
                    contentBody.Children.Add(Toggle(L.T("Hidden network"), C.WifiHidden, v => C.WifiHidden = v));
                    contentBody.Children.Add(Hint(L.T("Phones join the network when they scan it. No typing.")));
                    break;
                case "contact":
                    contentBody.Children.Add(Field(L.T("First name"), C.FirstName, v => C.FirstName = v));
                    contentBody.Children.Add(Field(L.T("Last name"), C.LastName, v => C.LastName = v));
                    contentBody.Children.Add(Field(L.T("Company"), C.Organization, v => C.Organization = v));
                    contentBody.Children.Add(Field(L.T("Job title"), C.JobTitle, v => C.JobTitle = v));
                    contentBody.Children.Add(Field(L.T("Phone"), C.Phone, v => C.Phone = v));
                    contentBody.Children.Add(Field(L.T("Email"), C.Email, v => C.Email = v));
                    contentBody.Children.Add(Field(L.T("Website"), C.Website, v => C.Website = v));
                    contentBody.Children.Add(Field(L.T("Address"), C.Address, v => C.Address = v));
                    contentBody.Children.Add(Hint(L.T("Phones offer to save the contact when they scan it.")));
                    break;
                case "email":
                    contentBody.Children.Add(Field(L.T("To"), C.EmailTo, v => C.EmailTo = v));
                    contentBody.Children.Add(Field(L.T("Subject"), C.EmailSubject, v => C.EmailSubject = v));
                    contentBody.Children.Add(Field(L.T("Message"), C.EmailBody, v => C.EmailBody = v, multiline: true));
                    break;
                case "sms":
                    contentBody.Children.Add(Field(L.T("Phone number"), C.PhoneNumber, v => C.PhoneNumber = v));
                    contentBody.Children.Add(Field(L.T("Message"), C.SmsBody, v => C.SmsBody = v, multiline: true));
                    break;
                case "phone":
                    contentBody.Children.Add(Field(L.T("Phone number"), C.PhoneNumber, v => C.PhoneNumber = v));
                    break;
                case "location":
                    contentBody.Children.Add(Field(L.T("Latitude"), C.Latitude, v => C.Latitude = v));
                    contentBody.Children.Add(Field(L.T("Longitude"), C.Longitude, v => C.Longitude = v));
                    contentBody.Children.Add(Hint(L.T("For example 46.2044 and 6.1432. Opens in the phone's map app.")));
                    break;
                default:
                    contentBody.Children.Add(Field("", C.Text, v => C.Text = v, multiline: true, focus: true));
                    contentBody.Children.Add(Hint(L.T("A link opens in the browser when scanned. Any other text is shown as is.")));
                    break;
            }
        }
        BuildContent();
        _controls.Children.Add(contentBody);

        // ---- presets
        Section(L.T("Start from"));
        _controls.Children.Add(Hint(L.T("A starting point. Then change anything below. Your logo and caption stay.")));
        var presets = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        foreach (var (id, _) in QrPresets.All)
        {
            var pid = id;
            var chip = Chip(PresetName(pid), () =>
            {
                S.QrDesign = QrPresets.Apply(pid, D);
                BuildControls();
                Changed();
            });
            Paint(chip, false);
            presets.Children.Add(chip);
        }
        _controls.Children.Add(presets);

        // ---- dots
        Section(L.T("Dots"));
        _controls.Children.Add(Tiles(QrShapes.Dots, D.DotShape, v => D.DotShape = v, id => new QrDesign { DotShape = id, EyeFrameShape = "square", EyeBallShape = "square" }, showEye: false));
        _controls.Children.Add(Slider(L.T("Dot size"), 60, 100, D.DotScale, v => D.DotScale = v, "%"));

        // ---- eyes
        Section(L.T("Corner eyes"));
        _controls.Children.Add(Hint(L.T("The three big squares phones look for first. Outer frame:")));
        _controls.Children.Add(Tiles(QrShapes.EyeFrames, D.EyeFrameShape, v => D.EyeFrameShape = v, id => new QrDesign { EyeFrameShape = id, EyeBallShape = "square", DotShape = "square" }, showEye: true));
        _controls.Children.Add(Hint(L.T("Center:")));
        _controls.Children.Add(Tiles(QrShapes.EyeBalls, D.EyeBallShape, v => D.EyeBallShape = v, id => new QrDesign { EyeBallShape = id, EyeFrameShape = "square", DotShape = "square" }, showEye: true));

        // ---- colors
        Section(L.T("Colors"));
        var colorBody = new StackPanel();
        void BuildColors()
        {
            colorBody.Children.Clear();
            var modes = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var (id, name) in new[] { ("solid", L.T("One color")), ("linear", L.T("Gradient")), ("radial", L.T("Radial gradient")) })
            {
                var mid = id;
                var chip = Chip(name, () => { D.FillMode = mid; BuildColors(); Changed(); });
                Paint(chip, D.FillMode == mid);
                modes.Children.Add(chip);
            }
            colorBody.Children.Add(modes);
            colorBody.Children.Add(ColorRow(D.FillMode == "solid" ? L.T("Color") : L.T("First color"), D.Color, v => D.Color = v));
            if (D.FillMode != "solid") colorBody.Children.Add(ColorRow(L.T("Second color"), D.Color2, v => D.Color2 = v));
            if (D.FillMode == "linear") colorBody.Children.Add(Slider(L.T("Angle"), 0, 359, D.GradientAngle, v => D.GradientAngle = v, "°"));
            colorBody.Children.Add(Hint(L.T("Dark on light scans best. Keep the gradient's colors both dark enough.")));
        }
        BuildColors();
        _controls.Children.Add(colorBody);
        var eyes = Group(L.T("Eyes in their own colors"), D.CustomEyeColors, v => D.CustomEyeColors = v);
        eyes.Children.Add(ColorRow(L.T("Frame"), D.EyeFrameColor, v => D.EyeFrameColor = v));
        eyes.Children.Add(ColorRow(L.T("Center"), D.EyeBallColor, v => D.EyeBallColor = v));

        // ---- background
        Section(L.T("Background"));
        var backBody = new StackPanel();
        void BuildBack()
        {
            backBody.Children.Clear();
            var modes = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var (id, name) in new[] { ("color", L.T("Color")), ("gradient", L.T("Gradient")), ("none", L.T("See-through")) })
            {
                var mid = id;
                var chip = Chip(name, () => { D.BackgroundMode = mid; BuildBack(); Changed(); });
                Paint(chip, D.BackgroundMode == mid);
                modes.Children.Add(chip);
            }
            backBody.Children.Add(modes);
            if (D.BackgroundMode != "none")
                backBody.Children.Add(ColorRow(D.BackgroundMode == "gradient" ? L.T("Top color") : L.T("Color"), D.Background, v => D.Background = v));
            if (D.BackgroundMode == "gradient")
                backBody.Children.Add(ColorRow(L.T("Bottom color"), D.Background2, v => D.Background2 = v));
            if (D.BackgroundMode == "none")
                backBody.Children.Add(Hint(L.T("PNG and SVG keep it see-through. Put it on a light surface so it scans.")));
            backBody.Children.Add(Slider(L.T("Rounded corners"), 0, 50, D.BackgroundRadius, v => D.BackgroundRadius = v, "%"));
            backBody.Children.Add(Slider(L.T("Margin"), 0, 10, D.QuietZone, v => D.QuietZone = v, L.T("sq.")));
            backBody.Children.Add(Hint(L.T("Scanners like an empty margin around the code (3 or 4 squares).")));
        }
        BuildBack();
        _controls.Children.Add(backBody);

        // ---- logo
        Section(L.T("Logo in the middle"));
        var logoBody = new StackPanel();
        void BuildLogo()
        {
            logoBody.Children.Clear();
            var grid = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            grid.Children.Add(LogoTile(new TextBlock { Text = "∅", FontSize = 18, Foreground = SpaceTheme.DustBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                L.T("No logo"), D.LogoKind == "none", () => { D.LogoKind = "none"; BuildLogo(); Changed(); }));
            Image brand = new() { Width = 30, Height = 30 };
            try { brand.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/cometsnap-256.png")); } catch { /* fine */ }
            grid.Children.Add(LogoTile(brand, "Cometsnap", D.LogoKind == "cometsnap", () =>
            {
                D.LogoKind = "cometsnap";
                if (D.LogoColorMode == "match") D.LogoColorMode = "original";
                BuildLogo(); Changed();
            }));
            grid.Children.Add(LogoTile(new TextBlock { Text = "🖼", FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                L.T("Your picture…"), D.LogoKind == "file", PickPicture));
            foreach (var icon in QrIcons.All)
            {
                var ic = icon;
                var glyph = new System.Windows.Shapes.Path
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
                logoBody.Children.Add(Hint(File.Exists(D.LogoFile) ? Path.GetFileName(D.LogoFile) : L.T("Pick a PNG, JPG, BMP or GIF file.")));
            if (D.LogoKind == "none") return;

            logoBody.Children.Add(Slider(L.T("Size"), 10, 30, D.LogoSize, v => D.LogoSize = v, "%"));
            var colorModes = new WrapPanel { Margin = new Thickness(0, 4, 0, 6) };
            var options = new List<(string, string)>();
            if (D.LogoKind != "icon") options.Add(("original", L.T("Original colors")));
            options.Add(("match", L.T("Like the code")));
            options.Add(("color", L.T("One color")));
            foreach (var (id, name) in options)
            {
                var mid = id;
                var chip = Chip(name, () => { D.LogoColorMode = mid; BuildLogo(); Changed(); });
                Paint(chip, D.Normalized().LogoColorMode == mid);
                colorModes.Children.Add(chip);
            }
            logoBody.Children.Add(colorModes);
            if (D.Normalized().LogoColorMode == "color") logoBody.Children.Add(ColorRow(L.T("Logo color"), D.LogoColor, v => D.LogoColor = v));

            logoBody.Children.Add(new TextBlock { Text = L.T("Plate behind the logo"), FontSize = 13, Margin = new Thickness(0, 6, 0, 8) });
            var plates = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var (id, name) in new[] { ("none", L.T("None")), ("square", L.T("Square")), ("rounded", L.T("Rounded")), ("circle", L.T("Circle")) })
            {
                var pid = id;
                var chip = Chip(name, () => { D.LogoPlate = pid; BuildLogo(); Changed(); });
                Paint(chip, D.LogoPlate == pid);
                plates.Children.Add(chip);
            }
            logoBody.Children.Add(plates);
            if (D.LogoPlate != "none") logoBody.Children.Add(Slider(L.T("Space around"), 0, 40, D.LogoPadding, v => D.LogoPadding = v, "%"));
            else logoBody.Children.Add(Toggle(L.T("Clear the dots behind it"), D.ClearBehindLogo, v => D.ClearBehindLogo = v));
            logoBody.Children.Add(Hint(L.T("A logo hides some dots: the code then uses the strongest error correction so it still scans.")));
        }
        BuildLogo();
        _controls.Children.Add(logoBody);

        // ---- frame
        Section(L.T("Frame and caption"));
        var frameBody = new StackPanel();
        void BuildFrame()
        {
            frameBody.Children.Clear();
            var kinds = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var (id, name) in new[] { ("none", L.T("None")), ("box", L.T("Box")), ("banner", L.T("Banner")), ("pill", L.T("Pill")) })
            {
                var fid = id;
                var chip = Chip(name, () => { D.FrameKind = fid; BuildFrame(); Changed(); });
                Paint(chip, D.FrameKind == fid);
                kinds.Children.Add(chip);
            }
            frameBody.Children.Add(kinds);
            if (D.FrameKind == "none") return;
            frameBody.Children.Add(Field(L.T("Caption"), D.FrameText, v => D.FrameText = v));
            var ideas = new WrapPanel { Margin = new Thickness(112, 0, 0, 6) };
            foreach (var idea in new[] { L.T("SCAN ME"), L.T("Free Wi-Fi"), L.T("Menu"), L.T("Follow us"), L.T("Pay here") })
            {
                var text = idea;
                var chip = Chip(text, () => { D.FrameText = text; BuildFrame(); Changed(); });
                Paint(chip, false);
                ideas.Children.Add(chip);
            }
            frameBody.Children.Add(ideas);
            frameBody.Children.Add(ColorRow(L.T("Frame color"), D.FrameColor, v => D.FrameColor = v));
            frameBody.Children.Add(ColorRow(L.T("Text color"), D.FrameTextColor, v => D.FrameTextColor = v));
        }
        BuildFrame();
        _controls.Children.Add(frameBody);

        // ---- error correction
        Section(L.T("Error correction"));
        var ecc = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        var eccChips = new List<(Border, string)>();
        foreach (var (id, name) in new[] { ("auto", L.T("Automatic")), ("L", "L 7%"), ("M", "M 15%"), ("Q", "Q 25%"), ("H", "H 30%") })
        {
            var eid = id;
            var chip = Chip(name, () => { D.ErrorCorrection = eid; foreach (var (c, v) in eccChips) Paint(c, v == eid); Changed(); });
            eccChips.Add((chip, eid));
            Paint(chip, D.ErrorCorrection == eid);
            ecc.Children.Add(chip);
        }
        _controls.Children.Add(ecc);
        _controls.Children.Add(Hint(L.T("How much of the code can be hidden or damaged and still scan. Higher means more dots. Automatic picks H with a logo, M without.")));
    }

    // ------------------------------------------------------------------ building blocks

    private static QrMatrix? _tileMatrix;

    /// <summary>A row of picture tiles, one per shape, drawn by the real renderer on a little sample code.</summary>
    private UIElement Tiles(IReadOnlyList<string> ids, string current, Action<string> set, Func<string, QrDesign> sample, bool showEye)
    {
        _tileMatrix ??= QrEncoder.Encode("COMETSNAP", 'L');
        var panel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        var tiles = new List<(Border, string)>();
        foreach (var id in ids)
        {
            var sid = id;
            ImageSource? img = null;
            if (_tileMatrix is not null)
            {
                var d = sample(sid);
                d.Color = "#EEF1FF";
                d.BackgroundMode = "none";
                d.QuietZone = 1;
                const int size = 230;
                var (px, l) = QrArt.Render(_tileMatrix, d, size);
                var bmp = QrPictures.ToBitmap(px);
                // The top-left corner: an eye, or a patch of dots next to it.
                var m = l.Module;
                var crop = showEye ? new Int32Rect(0, 0, (int)(m * 9), (int)(m * 9)) : new Int32Rect((int)(m * 8), (int)(m * 8), (int)(m * 9), (int)(m * 9));
                img = new CroppedBitmap(bmp, crop);
            }
            var stack = new StackPanel();
            stack.Children.Add(new Image { Source = img, Width = 46, Height = 46, Margin = new Thickness(0, 0, 0, 4) });
            stack.Children.Add(new TextBlock { Text = ShapeName(sid), FontSize = 11, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var b = new Border
            {
                Width = 78, Padding = new Thickness(6), Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(2), Cursor = Cursors.Hand, Child = stack, ToolTip = ShapeName(sid),
            };
            void PaintTile(Border t, bool on)
            {
                t.Background = on ? SpaceTheme.WithAlpha(SpaceTheme.CometBlue, 0x55) : SpaceTheme.NavyBrush;
                t.BorderBrush = on ? SpaceTheme.CometBlueBrush : SpaceTheme.NavyLightBrush;
            }
            b.MouseLeftButtonUp += (_, e) =>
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

    private static Border LogoTile(UIElement content, string tip, bool selected, Action click)
    {
        var b = new Border
        {
            Width = 44, Height = 44, Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(2),
            Background = selected ? SpaceTheme.WithAlpha(SpaceTheme.CometBlue, 0x55) : SpaceTheme.NavyBrush,
            BorderBrush = selected ? SpaceTheme.CometBlueBrush : SpaceTheme.NavyLightBrush,
            Cursor = Cursors.Hand, ToolTip = tip, Child = content,
        };
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    private void PickPicture()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = L.T("Pick a logo"),
            Filter = L.T("Pictures") + " (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.tif;*.tiff",
        };
        if (File.Exists(D.LogoFile)) dialog.InitialDirectory = Path.GetDirectoryName(D.LogoFile);
        if (dialog.ShowDialog(this) != true)
        {
            if (File.Exists(D.LogoFile)) { D.LogoKind = "file"; BuildControls(); Changed(); }
            return;
        }
        D.LogoFile = dialog.FileName;
        D.LogoKind = "file";
        D.LogoColorMode = "original";
        BuildControls();
        Changed();
    }

    /// <summary>A labelled text box; every keystroke updates the code.</summary>
    private UIElement Field(string title, string value, Action<string> set, bool multiline = false, bool focus = false)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        if (title.Length > 0)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new TextBlock { Text = title, FontSize = 13, VerticalAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center, Margin = new Thickness(0, multiline ? 6 : 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = title });
        }
        var box = new TextBox
        {
            Text = value, FontSize = 13, MinHeight = multiline ? 72 : 28, Padding = new Thickness(6, 4, 6, 4),
            VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center,
            AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MaxHeight = multiline ? 180 : double.PositiveInfinity,
            VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            Background = SpaceTheme.WithAlpha(SpaceTheme.Void, 0xC0), Foreground = SpaceTheme.StarWhiteBrush, CaretBrush = SpaceTheme.StarWhiteBrush,
            BorderBrush = SpaceTheme.NavyLightBrush,
        };
        box.TextChanged += (_, _) => { set(box.Text); Changed(); };
        if (title.Length > 0) Grid.SetColumn(box, 1);
        grid.Children.Add(box);
        if (focus) box.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return grid;
    }

    /// <summary>An on/off chip.</summary>
    private UIElement Toggle(string title, bool value, Action<bool> set)
    {
        var on = value;
        Border? chip = null;
        chip = Chip((on ? "✓ " : "") + title, () =>
        {
            on = !on;
            set(on);
            ((TextBlock)chip!.Child).Text = (on ? "✓ " : "") + title;
            Paint(chip, on);
            Changed();
        });
        Paint(chip, on);
        var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        wrap.Children.Add(chip);
        return wrap;
    }
}
