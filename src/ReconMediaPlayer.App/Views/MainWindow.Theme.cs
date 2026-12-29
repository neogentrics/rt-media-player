using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using ReconMediaPlayer.Core.Theming;

namespace ReconMediaPlayer.App.Views;

// Dresses the window in a shared Recon theme and look, with the player's depth on top: chrome bars,
// a glass screen, raised buttons and the orb. The bars and the playlist take the theme's panel
// colours; the command list, the Settings window and the window itself take its page colours.
public partial class MainWindow
{
    private Skin? _skin;
    private Depth? _depth;
    private PopupSurface? _surface;

    public Skin Skin => _skin!;

    public Depth Depth => _depth!;

    /// <summary>The theme in force: the chosen one, or what Auto stands for just now.</summary>
    public Theme CurrentTheme { get; private set; } = ReconThemes.All[0];

    private void SetUpTheme()
    {
        ApplyTypeface();
        TopSheen.SizeChanged += (_, _) => TopTrim.InvalidateVisual();
        if (PlatformSettings is { } platform) platform.ColorValuesChanged += (_, _) => ApplyTheme();
        foreach (var sheen in new[] { TopSheen, ControlsSheen, QueueSheen, SideSheen }) sheen.SizeChanged += (_, _) => Facet(sheen);
        ApplyTheme();
    }

    /// <summary>
    /// Every window takes its typeface from one app resource, so choosing one changes them all, the
    /// open ones too. The static files are embedded; asking for a family by its folder finds them.
    /// </summary>
    private void ApplyTypeface()
    {
        if (Application.Current?.Resources is not { } resources) return;
        var chosen = Model.Typeface;
        if (chosen.IsDefault) resources.Remove("ContentControlThemeFontFamily");
        else resources["ContentControlThemeFontFamily"] = new FontFamily($"avares://RTMediaPlayer/Assets/fonts/{chosen.Folder}#{chosen.Family}");
    }

    private void ApplyTheme()
    {
        var system = PlatformSettings?.GetColorValues();
        var strong = system?.ContrastPreference == ColorContrastPreference.High;
        var family = ReconThemes.Families.FirstOrDefault(f => f.Id == Model.SelectedTheme.Id) ?? ReconThemes.Families[0];
        var dark = Model.Mode == ThemeMode.Dark || Model.Mode == ThemeMode.Auto && system?.ThemeVariant != PlatformThemeVariant.Light;
        // Left as it came (Recon on Auto), a computer that asks for more contrast gets High Contrast.
        if (strong && Model.Mode == ThemeMode.Auto && family == ReconThemes.Families[0])
            family = ReconThemes.Families.First(f => f.Id == "contrast");
        CurrentTheme = ReconThemes.Find(family.For(dark))!;
        // Someone who asked their computer for more contrast gets no finish.
        var look = strong ? Look.Solid : (Look)Model.LookIndex;
        var skin = _skin = Skin.For(CurrentTheme, look);
        var depth = _depth = Depth.For(CurrentTheme, skin, look);
        _surface = PopupSurface.For(CurrentTheme, skin, depth, look);

        DressWindow(this, skin);
        var corners = skin.Corners;
        var ownBars = Finishes.OwnBars(look) && !CurrentTheme.Flat;
        DressShared(SharedButtons.For(CurrentTheme.Id, Model.ColourSafe, ownBars ? skin.PanelDark : null), corners.Button);
        var flat = depth.Flat;
        dark = skin.PanelDark;

        TopBar.Background = Brush(depth.Menu);
        Controls.Background = Brush(depth.Bar);
        QueuePanel.Background = SideBar.Background = Brush(depth.Side);
        var crystal = depth.Finish;
        TopGrain.Background = ControlsGrain.Background = QueueGrain.Background = SideGrain.Background = Grain(depth.Grain);
        TopSheen.Background = ControlsSheen.Background = QueueSheen.Background = SideSheen.Background = null;
        TopSheen.Tag = ControlsSheen.Tag = crystal?.BarFacets;
        QueueSheen.Tag = SideSheen.Tag = crystal?.SideFacets;
        foreach (var sheen in new[] { TopSheen, ControlsSheen, QueueSheen, SideSheen }) Facet(sheen);
        foreach (var part in new[] { TopBar, TopGrain, TopSheen, Controls, ControlsGrain, ControlsSheen, QueuePanel, QueueGrain, QueueSheen, SideBar, SideGrain, SideSheen })
            part.CornerRadius = new CornerRadius(corners.Bar);
        TopBar.BoxShadow = Shadows(flat, dark ? "inset 0 1 0 0 #47FFFFFF, 0 3 8 0 #73000000" : "inset 0 1 0 0 #CCFFFFFF, 0 2 6 0 #33000000");
        Controls.BoxShadow = Shadows(flat, dark
            ? "inset 0 1 0 0 #80FFFFFF, inset 0 -2 3 0 #80000000, 0 -4 14 0 #8C000000"
            : "inset 0 1 0 0 #FFFFFFFF, inset 0 -2 3 0 #26000000, 0 -3 10 0 #33000000");
        QueuePanel.BoxShadow = Shadows(flat, dark
            ? "inset 2 0 0 0 #24FFFFFF, inset -10 0 18 0 #73000000, -3 0 8 0 #59000000"
            : "inset 2 0 0 0 #B3FFFFFF, inset -8 0 14 0 #1A000000, -2 0 6 0 #26000000");

        SideBar.BoxShadow = QueuePanel.BoxShadow;
        if (crystal is { Colours: var k })
        {
            // A bright line along the edge, a line of shade inside the other, and a cool glow beyond.
            TopBar.BoxShadow = BoxShadows.Parse($"inset 0 1 0 0 {Hex(k.Bars.Edge)}, inset 0 -1 0 0 {Hex(k.Bars.UnderEdge)}, 0 3 12 0 {Hex(k.Bars.Glow)}");
            Controls.BoxShadow = BoxShadows.Parse($"inset 0 1 0 0 {Hex(k.Bars.Edge)}, inset 0 -1 0 0 {Hex(k.Bars.UnderEdge)}, 0 -3 12 0 {Hex(k.Bars.Glow)}");
            QueuePanel.BoxShadow = BoxShadows.Parse($"inset 1 0 0 0 {Hex(k.Side.UnderEdge)}, -3 0 12 0 {Hex(k.Side.Glow)}");
            SideBar.BoxShadow = BoxShadows.Parse($"inset -1 0 0 0 {Hex(k.Side.UnderEdge)}, 3 0 12 0 {Hex(k.Side.Glow)}");
        }

        if (depth is { Layer: { } barLook, SideLayer: { } sideLook })
        {
            TopSheen.Tag = ControlsSheen.Tag = barLook.Wash;
            QueueSheen.Tag = SideSheen.Tag = sideLook.Wash;
            TopGrain.Background = ControlsGrain.Background = Pattern(barLook);
            QueueGrain.Background = SideGrain.Background = Pattern(sideLook);
            foreach (var sheen in new[] { TopSheen, ControlsSheen, QueueSheen, SideSheen }) Facet(sheen);
            TopBar.BoxShadow = Controls.BoxShadow = BoxShadows.Parse(barLook.BarShadow);
            QueuePanel.BoxShadow = SideBar.BoxShadow = BoxShadows.Parse(sideLook.SideShadow);
        }

        // Screws in the steel, the light in the tubes and the monitor's case.
        var moving = !Model.CalmVisuals;
        var lamp = depth.Layer?.Lamp is { } light ? Colour(light) : Colors.Transparent;
        var (bars, around) = (depth.Flat ? Look.Solid : look) switch
        {
            Look.Metallic => (TrimKind.Screws, TrimKind.None),
            Look.Neon => (TrimKind.Light, TrimKind.None),
            Look.Retro => (TrimKind.None, TrimKind.Case),
            _ => (TrimKind.None, TrimKind.None)
        };
        TopTrim.Show(bars, lamp, moving);
        ControlsTrim.Show(bars, lamp, moving);
        QueueTrim.Show(TrimKind.None, lamp, moving);
        SideTrim.Show(TrimKind.None, lamp, moving);
        CaseTrim.Show(around, lamp, moving);

        // Pop-ups opened from a bar need a solid background of the bar's kind.
        var solid = Brush(skin.Bar.Base.At(0).Over(skin.Page).Over(skin.Page));
        foreach (var panel in new[] { TopBar, Controls, QueuePanel, SideBar })
        {
            Dress(panel.Resources, skin.BarText, skin.BarAccent, skin.BarOnAccent, skin.BarSelection, skin.ButtonBorder,
                solid, Brush(skin.Button), Brush(skin.ButtonHover), skin.ButtonText);
            TextElement.SetForeground(panel, Brush(skin.BarText));
            // A row under the pointer keeps the bar's words, so it mustn't take the button's
            // hover colour, which is made for the button's own words.
            panel.Resources["SystemControlHighlightListLowBrush"] = panel.Resources["SystemControlHighlightListMediumBrush"] =
                panel.Resources["ComboBoxItemBackgroundPointerOver"] = Brush(skin.BarRowHover);
            panel.Resources["SliderTrackFill"] = panel.Resources["SliderTrackFillPointerOver"] =
                panel.Resources["SliderTrackFillPressed"] = Brush(depth.Groove);
            var filled = Brush(Down(depth.OrbLight, depth.OrbMiddle));
            panel.Resources["SliderTrackValueFill"] = panel.Resources["SliderTrackValueFillPointerOver"] =
                panel.Resources["SliderTrackValueFillPressed"] = filled;
            var knob = flat ? Brush(depth.Mark) : Radial(new Rgba(255, 255, 255), new Rgba(222, 216, 232), new Rgba(168, 159, 184), 0.35, 0.3);
            panel.Resources["SliderThumbBackground"] = panel.Resources["SliderThumbBackgroundPointerOver"] =
                panel.Resources["SliderThumbBackgroundPressed"] = knob;
            // Dark glass buttons are told from their bar by a ring of light.
            if (skin.GlassButtons) panel.Resources["ButtonBorderThemeThickness"] = new Thickness(2);
            else panel.Resources.Remove("ButtonBorderThemeThickness");
        }

        // The shapes' own colours, looked up by the styles in Controls.axaml.
        // A round button is its plate (in Crystal, the faceted rim) around a centre (clear, outside Crystal).
        Resources["RoundPlate"] = crystal is null ? Brush(depth.Plate) : Conic(crystal.Colours.Button.Rim, Crystal.RoundFrom);
        Resources["RoundOnPlate"] = crystal is null ? Brush(depth.Picked) : Resources["RoundPlate"];
        Resources["RoundCentre"] = crystal is null ? Brushes.Transparent : Brush(depth.Plate);
        Resources["RoundInset"] = new Thickness(crystal is null ? 0 : Crystal.RimWidth);
        Resources["RoundCentreRadius"] = new CornerRadius(crystal is null ? 18 : 18 - Crystal.RimWidth);
        Resources["RoundRim"] = crystal is null ? Brush(depth.Rim) : Brush(crystal.Colours.Bars.Edge);
        Resources["RoundMark"] = Brush(depth.Mark);
        Resources["RoundRimWidth"] = new Thickness(depth.GlassButtons ? 2 : 1);
        Resources["OffPlate"] = Brush(skin.BarText.WithAlpha(.07));
        Resources["OffMark"] = Brush(skin.BarText.WithAlpha(.65));
        Resources["OffRim"] = Brush(skin.BarText.WithAlpha(.3));
        if (depth.GlassButtons) Resources["RoundRim"] = Brush(depth.Rim);
        Resources["RoundShadow"] = crystal is null
            ? Shadows(flat, "inset 0 1 1 0 #A6FFFFFF, inset 0 -2 3 0 #73000000, 0 3 6 0 #A6000000")
            : BoxShadows.Parse($"0 0 10 0 {Hex(crystal.Colours.Bars.Glow)}, 0 3 6 0 #73000000");
        if (depth.Layer is { } shaped) Resources["RoundShadow"] = BoxShadows.Parse(shaped.ButtonShadow);
        Resources["PickedFill"] = Brush(depth.Picked);
        Resources["PickedText"] = Brush(depth.PickedText);
        Resources["PickedShadow"] = Shadows(flat, "inset 0 1 0 0 #66FFFFFF, 0 2 5 0 #80000000");
        Resources["OrbMark"] = Brush(depth.OrbMark);
        Resources["HoverRing"] = Brush(depth.OrbMiddle);
        Resources["OrbFill"] = crystal is not null ? Conic(crystal.PlayRim, Crystal.PlayFrom)
            : flat ? Brush(depth.OrbMiddle) : Radial(depth.OrbLight, depth.OrbMiddle, depth.OrbDark, 0.5, 0.78);
        Resources["OrbCentre"] = crystal is null ? Brushes.Transparent : Brush(crystal.PlayCentre);
        Resources["OrbInset"] = new Thickness(crystal is null ? 0 : Crystal.RimWidth);
        Resources["OrbCentreRadius"] = new CornerRadius(crystal is null ? 28 : 28 - Crystal.RimWidth);
        Resources["OrbGlint"] = flat || crystal is not null ? Brushes.Transparent : Brush(Down(Rgba.White.WithAlpha(0.85), Rgba.White.WithAlpha(0.06)));
        // The last listed is painted on top: glow, then the rings from the outside in.
        Resources["OrbShadow"] = crystal is not null
            ? Shadows(false, $"0 0 0 1 {Hex(Crystal.PlayEdge)}, 0 0 22 0 #CC96D7FF, 0 0 12 0 {Hex(depth.OrbMiddle.WithAlpha(0.7))}")
            : flat
                ? Shadows(false, $"0 0 0 2 {Hex(depth.Ring)}")
                : Shadows(false, $"0 6 22 0 {Hex(depth.OrbMiddle.WithAlpha(0.75))}, 0 0 0 7 #FF241F2E, 0 0 0 6 {Hex(depth.Ring)}, 0 0 0 3 #FF15111C, inset 0 -3 6 0 #73000000");

        // The play button's other face, worn while playing. In Crystal the rim stays the round
        // buttons' and only the centre differs.
        var other = depth.PlayingIsPicked;
        Resources["OrbPlayingFill"] = crystal is null && other ? Resources["PickedFill"] : Resources["RoundPlate"];
        Resources["OrbPlayingCentre"] = crystal is null ? Brushes.Transparent : Brush(other ? depth.Picked : depth.Plate);
        Resources["OrbPlayingMark"] = Brush(other ? depth.PickedText : depth.Mark);

        ButtonDock.Background = Brush(depth.Dock);
        ButtonDock.BoxShadow = Shadows(flat, dark ? "inset 0 3 8 0 #CC000000, 0 1 0 0 #4DFFFFFF" : "inset 0 3 7 0 #4D000000, 0 1 0 0 #FFFFFFFF");

        // The update card is always solid, in the page's colours, with edges that show.
        UpdateCard.Background = Brush(skin.Page);
        UpdateCard.BorderBrush = Brush(skin.SoftText);
        TextElement.SetForeground(UpdateCard, Brush(skin.Text));
        Dress(LaterButton.Resources, skin.Text, skin.Accent, skin.OnAccent, skin.Selection, skin.SoftText,
            Brush(skin.Page), Brush(skin.Page), Brush(skin.Selection));
        Dress(RestartButton.Resources, skin.OnAccent, skin.Accent, skin.OnAccent, skin.Selection, skin.SoftText,
            Brush(skin.Page), Brush(skin.Accent), Brush(skin.Accent));

        Palette.Background = Brush(skin.Page);
        Palette.BorderBrush = Brush(skin.Border);
        Palette.BoxShadow = default;
        if (crystal is { Colours: var panels })
        {
            // Dialogs and pop-ups: the panel layer's tint, at 55% over the page, a rim and a glow.
            Palette.Background = Brush(panels.Panels.Tint.WithAlpha(panels.Panels.Tint.A * Crystal.PanelStrength).Over(skin.Page));
            Palette.BorderBrush = Brush(panels.Panels.Rim);
            Palette.BoxShadow = BoxShadows.Parse($"inset 0 1 0 0 {Hex(panels.Panels.Edge)}, 0 0 18 0 {Hex(panels.Panels.Glow)}");
        }
        if (depth.Layer is not null)
        {
            // Dialogs and pop-ups take the look's edge, in the page's own light or dark.
            var page = Finishes.For(CurrentTheme, look, skin.PageDark);
            Palette.BorderBrush = Brush(page.Edge);
            Palette.Background = Brush(page.Tint.WithAlpha(page.Tint.A * 0.4).Over(skin.Page));
        }
        if (look == Look.Metallic && depth.Layer is not null)
        {
            // Pop-ups keep the page's colour under diagonal bands of light and shade.
            var (hi, lo) = skin.PageDark ? (.07, .10) : (.55, .08);
            Palette.Background = Brush(new Fill(135,
            [
                new Stop(Rgba.White.WithAlpha(hi).Over(skin.Page), 0), new Stop(skin.Page, .3),
                new Stop(Rgba.Black.WithAlpha(lo).Over(skin.Page), .6), new Stop(Rgba.White.WithAlpha(hi * .6).Over(skin.Page), .8),
                new Stop(Rgba.Black.WithAlpha(lo).Over(skin.Page), 1)
            ]));
        }
        foreach (var card in new[] { Palette, TutorialCard, AddressPanel, UpdateCard })
            card.CornerRadius = new CornerRadius(corners.Box);
        TutorialCard.Background = AddressPanel.Background = Palette.Background;
        TutorialCard.BorderBrush = Palette.BorderBrush;
        TutorialCard.BoxShadow = Palette.BoxShadow;
        TextElement.SetForeground(TutorialCard, Brush(skin.Text));
        AddressPanel.Background = Palette.Background;
        AddressPanel.BorderBrush = Palette.BorderBrush;
        AddressPanel.BoxShadow = Palette.BoxShadow;
        TextElement.SetForeground(AddressPanel, Brush(skin.Text));
        // Buttons lying on the dark glass of the screen.
        var glassButton = Brush(Rgba.White.WithAlpha(0.14));
        Dress(ScreenFrame.Resources, depth.ScreenText, skin.Accent, skin.OnAccent, skin.Selection, Rgba.White.WithAlpha(0.3),
            glassButton, glassButton, Brush(Rgba.White.WithAlpha(0.26)));
        PaintStage();
        ApplyLayout();
        if (_settingsWindow is not null) DressWindow(_settingsWindow, skin);
        if (_themeWindow is not null) DressWindow(_themeWindow, skin);
        if (_equaliserWindow is not null) DressWindow(_equaliserWindow, skin);
        if (_visualiserWindow is not null) DressWindow(_visualiserWindow, skin);
    }

    // The page's colours, for a window itself and what opens straight from it.
    /// <summary>
    /// A new pop-up takes the keyboard at once, so Esc closes it without a click first, and gives it
    /// back when it closes, so the player's keys work at once. Left to itself the keyboard stays with
    /// whatever was last pressed, even in a window that is gone.
    /// </summary>
    private void TakeKeys(Window window)
    {
        var before = FocusManager?.GetFocusedElement() as Control;
        window.Closed += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            if (before is { IsEffectivelyVisible: true } && before.GetVisualRoot() == this && before.Focus()) return;
            Focusable = true;
            Focus();
        });
        window.Focusable = true;
        window.Opened += (_, _) => window.Focus();
        window.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Escape || e.Handled) return;
            e.Handled = true;
            window.Close();
        });
    }

    private void DressWindow(Window window, Skin skin)
    {
        LaySurface(window);
        window.RequestedThemeVariant = Variant(skin.PageDark);
        window.Background = skin.Desk is { } desk ? Brush(desk) : Brush(skin.Page);
        window.Foreground = Brush(skin.Text);
        window.Resources["ControlCornerRadius"] = new CornerRadius(skin.Corners.Button);
        window.Resources["FieldCornerRadius"] = new CornerRadius(Math.Min(skin.Corners.Button, 5));
        window.Resources["OverlayCornerRadius"] = new CornerRadius(skin.Corners.Box);
        Dress(window.Resources, skin.Text, skin.Accent, skin.OnAccent, skin.Selection, skin.Border,
            Brush(skin.Page), Brush(skin.Selection), Brush(skin.Selection));
    }

    // The look's texture, behind what a pop-up holds.
    private void LaySurface(Window window)
    {
        if (window == this || window.Content is not Control content) return;
        if (content is not Panel { Name: "PopupSurface" } surface)
        {
            window.Content = null;
            var wash = new Border { IsHitTestVisible = false };
            wash.SizeChanged += (_, _) => Facet(wash);
            surface = new Panel
            {
                Name = "PopupSurface",
                Children = { new Border { IsHitTestVisible = false }, wash, new Border { IsHitTestVisible = false }, content }
            };
            window.Content = surface;
        }
        var layers = surface.Children.OfType<Border>().Take(3).ToList();
        var layer = _surface?.Layer;
        layers[0].Background = layer is null ? null : Brush(layer.Tint);
        layers[1].Tag = layer?.Wash;
        layers[1].Background = null;
        Facet(layers[1]);
        layers[2].Background = layer is null ? null : Pattern(layer);
    }

    // The glass screen: black behind a picture, otherwise lit from within, with a slant of glare.
    private void PaintStage()
    {
        if (_depth is null) return;
        var d = _depth;
        ScreenFrame.Background = Model.HasPicture || d.Flat
            ? Brushes.Black
            : Radial(d.ScreenCentre, d.ScreenMiddle, d.ScreenEdge, 0.5, 0.42, 0.75);
        ScreenFrame.BoxShadow = Shadows(d.Flat, "0 1 0 0 #38FFFFFF");
        Glare.Background = d.Flat ? null : new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.45, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x30, 255, 255, 255), 0),
                new GradientStop(Color.FromArgb(0x10, 255, 255, 255), 0.36),
                new GradientStop(Color.FromArgb(0x00, 255, 255, 255), 0.365)
            }
        };
        Recess.BoxShadow = Shadows(d.Flat, "inset 0 6 22 0 #D9000000, inset 0 0 0 1 #FF000000");
        Recess.BorderThickness = new Thickness(d.Flat ? 1 : 0);
        Recess.BorderBrush = Brushes.White;
        TitleText.Foreground = SpokenText.Foreground = Brush(d.ScreenText);
        NowLabel.Foreground = BigTime.Foreground = Brush(d.ScreenAccent);
        DetailsText.Foreground = BigLength.Foreground = Brush(d.ScreenSoft);
        ShowStageName();
    }

    // Slanted facets are drawn across the bar's real size, so they are worked out again when it changes.
    private static void Facet(Border sheen)
    {
        if (sheen.Tag is not Fill facets) return;
        var (width, height) = (sheen.Bounds.Width, sheen.Bounds.Height);
        if (width <= 0 || height <= 0) return;
        var radians = facets.Angle * Math.PI / 180;
        var (x, y) = (Math.Sin(radians), -Math.Cos(radians));
        var half = (width * Math.Abs(x) + height * Math.Abs(y)) / 2;
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(width / 2 - x * half, height / 2 - y * half, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(width / 2 + x * half, height / 2 + y * half, RelativeUnit.Absolute)
        };
        foreach (var stop in facets.Stops) brush.GradientStops.Add(new GradientStop(Colour(stop.Colour), stop.Offset));
        sheen.Background = brush;
    }

    // The rim of a Crystal round button: its colours spread evenly round the circle, from an angle.
    private static IBrush Conic(IReadOnlyList<Rgba> colours, double from)
    {
        var brush = new ConicGradientBrush { Angle = from, Center = new RelativePoint(.5, .5, RelativeUnit.Relative) };
        for (var i = 0; i < colours.Count; i++) brush.GradientStops.Add(new GradientStop(Colour(colours[i]), (double)i / (colours.Count - 1)));
        return brush;
    }

    private static BoxShadows Shadows(bool none, string shadows) => none ? default : BoxShadows.Parse(shadows);

    private static string Hex(Rgba c) => $"#{(byte)Math.Round(c.A * 255):X2}{c.R:X2}{c.G:X2}{c.B:X2}";

    private static Fill Down(Rgba top, Rgba bottom) => new(180, [new Stop(top, 0), new Stop(bottom, 1)]);

    // Steel's grain, the scanlines, the weave, felt and foil, at the sizes recon-theme draws them.
    private static IBrush? Pattern(LookLayer layer)
    {
        LinearGradientBrush Lines(Rgba colour, double x, double y, double from, double to) => new()
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(x, y, RelativeUnit.Absolute),
            SpreadMethod = GradientSpreadMethod.Repeat,
            GradientStops =
            {
                new(Colour(colour.WithAlpha(from <= 0 ? colour.A : 0)), 0), new(Colour(colour.WithAlpha(from <= 0 ? colour.A : 0)), from <= 0 ? to : from),
                new(Colour(colour.WithAlpha(from <= 0 ? 0 : colour.A)), from <= 0 ? to : from), new(Colour(colour.WithAlpha(from <= 0 ? 0 : colour.A)), 1)
            }
        };
        static DrawingBrush Tiled(Drawing drawing, double tile, double source) => new()
        {
            TileMode = TileMode.Tile,
            SourceRect = new RelativeRect(0, 0, source, source, RelativeUnit.Absolute),
            DestinationRect = new RelativeRect(0, 0, tile, tile, RelativeUnit.Absolute),
            Drawing = drawing
        };
        switch (layer.Texture)
        {
            case Texture.Scanlines:
                return Lines(layer.TextureA, 0, -3, 2.0 / 3, 1);
            case Texture.Steel:
                return new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
                    EndPoint = new RelativePoint(0, 3, RelativeUnit.Absolute),
                    SpreadMethod = GradientSpreadMethod.Repeat,
                    GradientStops =
                    {
                        new(Colour(layer.TextureA), 0), new(Colour(layer.TextureA), .33),
                        new(Colour(layer.TextureA.WithAlpha(0)), .34), new(Colour(layer.TextureB.WithAlpha(0)), .66),
                        new(Colour(layer.TextureB), .67), new(Colour(layer.TextureB), 1)
                    }
                };
            case Texture.Weave:
                var side = 4 * Math.Sqrt(2);
                var along = 4 / Math.Sqrt(2);
                RectangleGeometry Square() => new(new Rect(0, 0, side, side));
                return Tiled(new DrawingGroup
                {
                    Children =
                    {
                        new GeometryDrawing { Geometry = Square(), Brush = Lines(layer.TextureB, -along, -along, 0, .5) },
                        new GeometryDrawing { Geometry = Square(), Brush = Lines(layer.TextureA, along, -along, 0, .5) }
                    }
                }, side, side);
            case Texture.Felt:
                // Two grids of dots, 5 and 7 apart, which come round together every 35.
                var dots = new GeometryGroup { FillRule = FillRule.NonZero };
                for (var x = 0; x < 7; x++)
                for (var y = 0; y < 7; y++) dots.Children.Add(new EllipseGeometry(new Rect(x * 5 + 1.6, y * 5 + 1.6, 1.8, 1.8)));
                for (var x = 0; x < 5; x++)
                for (var y = 0; y < 5; y++) dots.Children.Add(new EllipseGeometry(new Rect(x * 7 + 4.6, y * 7 + 5.6, 1.8, 1.8)));
                return Tiled(new GeometryDrawing { Geometry = dots, Brush = Brush(layer.TextureA) }, 35, 35);
            case Texture.Foil:
                var foil = new DrawingGroup();
                var crease = new Pen(Brush(layer.TextureA), 1.2);
                foreach (var (shape, lightness) in Creases.Value)
                {
                    // The darker a facet of foil.svg, the more it shades; the palest not at all.
                    var shade = Math.Min(layer.TextureB.A, (100 - lightness) / 100 * .8);
                    foil.Children.Add(new GeometryDrawing { Geometry = shape, Pen = crease, Brush = Brush(Rgba.Black.WithAlpha(shade)) });
                }
                return Tiled(foil, 300, 420);
            default:
                return null;
        }
    }

    /// <summary>The facets of recon-theme's foil.svg: each one's outline, and how light it is there.</summary>
    private static readonly Lazy<IReadOnlyList<(Geometry Shape, double Lightness)>> Creases = new(() =>
        System.Text.RegularExpressions.Regex
            .Matches(ReconThemes.Text("foil.svg"), "<path fill=\"hsl\\(\\d+ \\d+% (\\d+)%\\)\" d=\"([^\"]+)\"")
            .Select(m => (Geometry.Parse(m.Groups[2].Value), double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)))
            .ToList());

    // Fine upright lines, like brushed metal.
    private static IBrush? Grain(double strength)
    {
        if (strength <= 0) return null;
        var line = Color.FromArgb((byte)Math.Round(strength * 255), 255, 255, 255);
        var none = Color.FromArgb(0, 255, 255, 255);
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(3, 0, RelativeUnit.Absolute),
            SpreadMethod = GradientSpreadMethod.Repeat,
            GradientStops = { new(line, 0), new(line, 0.33), new(none, 0.34), new(none, 1) }
        };
    }

    private static IBrush Radial(Rgba centre, Rgba middle, Rgba edge, double x, double y, double radius = 0.72)
    {
        var at = new RelativePoint(x, y, RelativeUnit.Relative);
        return new RadialGradientBrush
        {
            Center = at,
            GradientOrigin = at,
            RadiusX = new RelativeScalar(radius, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(radius, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Colour(centre), 0),
                new GradientStop(Colour(middle), Depth.OrbMiddleAt),
                new GradientStop(Colour(edge), 1)
            }
        };
    }

    private static ThemeVariant Variant(bool dark) => dark ? ThemeVariant.Dark : ThemeVariant.Light;

    // The names are the ones Avalonia's own control styles look up.
    private static void Dress(
        IResourceDictionary resources, Rgba text, Rgba accent, Rgba onAccent, Rgba selection, Rgba border,
        IBrush popup, IBrush button, IBrush hover, Rgba? buttonText = null)
    {
        var words = Brush(text);
        var filled = Brush(accent);
        var onFilled = Brush(onAccent);
        var chosen = Brush(selection);
        var line = Brush(border);
        var track = Brush(text.WithAlpha(.35));

        void Set(IBrush brush, params string[] keys)
        {
            foreach (var key in keys) resources[key] = brush;
        }

        // Fluent fades the tabs that aren't chosen until they can hardly be read; the bar marks the chosen one.
        Set(Brush(text), "TabItemHeaderForegroundUnselected", "TabItemHeaderForegroundUnselectedPointerOver");
        Set(Brush(text.WithAlpha(.07)), "ButtonBackgroundDisabled", "ToggleButtonBackgroundDisabled", "ComboBoxBackgroundDisabled");
        Set(Brush(text.WithAlpha(.7)), "ButtonForegroundDisabled", "ToggleButtonForegroundDisabled", "ComboBoxForegroundDisabled");
        Set(Brush(text.WithAlpha(.3)), "ButtonBorderBrushDisabled", "ToggleButtonBorderBrushDisabled", "ComboBoxBorderBrushDisabled");
        Set(button, "ButtonBackground", "ToggleButtonBackground", "ComboBoxBackground",
            "TextControlBackground", "TextControlBackgroundFocused");
        Set(hover, "ButtonBackgroundPointerOver", "ButtonBackgroundPressed", "ToggleButtonBackgroundPointerOver",
            "ToggleButtonBackgroundPressed", "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed",
            "TextControlBackgroundPointerOver", "SystemControlHighlightListLowBrush", "ComboBoxItemBackgroundPointerOver");
        Set(words, "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed", "ToggleButtonForeground",
            "ToggleButtonForegroundPointerOver", "ToggleButtonForegroundPressed", "ComboBoxForeground",
            "ComboBoxForegroundFocused", "ComboBoxForegroundFocusedPressed", "ComboBoxDropDownGlyphForeground",
            "ComboBoxPlaceHolderForeground", "ComboBoxItemForeground", "ComboBoxItemForegroundPointerOver",
            "ComboBoxItemForegroundSelected", "ComboBoxItemForegroundSelectedPointerOver", "TextControlForeground",
            "TextControlForegroundPointerOver", "TextControlForegroundFocused", "TextControlPlaceholderForeground",
            "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused",
            "SystemControlForegroundBaseHighBrush", "SystemControlHighlightAltBaseHighBrush", "ToolTipForeground",
            "FlyoutPresenterForeground", "CheckBoxForegroundUnchecked", "CheckBoxForegroundUncheckedPointerOver",
            "CheckBoxForegroundChecked", "CheckBoxForegroundCheckedPointerOver", "CheckBoxForegroundCheckedPressed",
            "CheckBoxForegroundUncheckedPressed");
        Set(line, "ButtonBorderBrush", "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed", "ToggleButtonBorderBrush",
            "ToggleButtonBorderBrushPointerOver", "ComboBoxBorderBrush", "ComboBoxBorderBrushPointerOver",
            "ComboBoxDropDownBorderBrush", "TextControlBorderBrush", "TextControlBorderBrushPointerOver",
            "FlyoutBorderThemeBrush", "ToolTipBorderBrush", "MenuFlyoutPresenterBorderBrush");
        Set(filled, "ToggleButtonBackgroundChecked", "ToggleButtonBackgroundCheckedPointerOver",
            "ToggleButtonBackgroundCheckedPressed", "ToggleButtonBorderBrushChecked", "SliderTrackValueFill",
            "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed", "SliderThumbBackground",
            "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed", "TextControlBorderBrushFocused");
        Set(onFilled, "ToggleButtonForegroundChecked", "ToggleButtonForegroundCheckedPointerOver",
            "ToggleButtonForegroundCheckedPressed");
        Set(chosen, "SystemControlHighlightListAccentLowBrush", "SystemControlHighlightListAccentMediumBrush",
            "SystemControlHighlightListAccentHighBrush", "ComboBoxItemBackgroundSelected",
            "ComboBoxItemBackgroundSelectedPointerOver", "ComboBoxItemBackgroundSelectedPressed");
        Set(track, "SliderTrackFill", "SliderTrackFillPointerOver", "SliderTrackFillPressed");
        Set(popup, "FlyoutPresenterBackground", "ComboBoxDropDownBackground", "ToolTipBackground", "MenuFlyoutPresenterBackground");
        if (buttonText is { } ink)
            Set(Brush(ink), "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed", "ToggleButtonForeground",
                "ToggleButtonForegroundPointerOver", "ToggleButtonForegroundPressed", "ComboBoxForeground",
                "ComboBoxForegroundFocused", "ComboBoxForegroundFocusedPressed", "ComboBoxDropDownGlyphForeground",
                "ComboBoxPlaceHolderForeground");
        // Where buttons are a strong colour, typed text needs the plain background to be read on.
        if (buttonText is not null)
            Set(popup, "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused");
        Set(words, "MenuFlyoutItemForeground", "MenuFlyoutItemForegroundPointerOver", "MenuFlyoutItemForegroundPressed",
            "MenuFlyoutSubItemChevron", "MenuFlyoutItemKeyboardAcceleratorTextForeground");
        Set(chosen, "MenuFlyoutItemBackgroundPointerOver", "MenuFlyoutItemBackgroundPressed");
        resources["SystemAccentColor"] = Colour(accent);
    }

    private static Color Colour(Rgba c) => Color.FromArgb((byte)Math.Round(c.A * 255), c.R, c.G, c.B);

    private static IBrush Brush(Rgba colour) => new SolidColorBrush(Colour(colour));

    private static IBrush Brush(Fill fill)
    {
        if (fill.Stops.Count == 1) return Brush(fill.Stops[0].Colour);
        // CSS measures the angle clockwise from "upwards"; the line crosses the whole box.
        var radians = fill.Angle * Math.PI / 180;
        var (x, y) = (Math.Sin(radians), -Math.Cos(radians));
        var half = (Math.Abs(x) + Math.Abs(y)) / 2;
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(.5 - x * half, .5 - y * half, RelativeUnit.Relative),
            EndPoint = new RelativePoint(.5 + x * half, .5 + y * half, RelativeUnit.Relative)
        };
        foreach (var stop in fill.Stops) brush.GradientStops.Add(new GradientStop(Colour(stop.Colour), stop.Offset));
        return brush;
    }
}
