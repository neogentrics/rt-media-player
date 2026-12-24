using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using ReconMediaPlayer.App.ViewModels;
using ReconMediaPlayer.Core.Language;
using ReconMediaPlayer.Core.Playback;
using ReconMediaPlayer.Core.Skins;
using SkiaSharp;

namespace ReconMediaPlayer.App.Views;

/// <summary>The theme's colours, for a skin that asks for them by name.</summary>
public sealed record SkinColours(Color Accent, Color OnAccent, Color Surface, Color Text, Color Soft);

/// <summary>
/// The player drawn as a skin says: a window with no frame, see-through where nothing is drawn,
/// with only the parts the player knows. It is moved by dragging anywhere that isn't a control.
/// </summary>
public sealed class SkinWindow : Window
{
    private readonly ReconSkin _skin;
    private readonly MainViewModel _model;
    private readonly SkinColours _colours;
    private readonly Func<string, Geometry?> _icon;
    private readonly VisualFeed _visuals;
    private readonly List<Action> _undo = [];
    private readonly Canvas _canvas = new();
    private readonly Bitmap? _background;

    public VideoView? Screen { get; private set; }

    /// <param name="icon">The player's own drawings by name (PlayIcon, ...).</param>
    /// <param name="does">A button that needs the window behind: open, equaliser, plain, minimize, close.</param>
    public SkinWindow(ReconSkin skin, MainViewModel model, PlayerEngine engine, SkinColours colours,
        Func<string, Geometry?> icon, Action<string> does, VisualFeed visuals)
    {
        (_skin, _model, _colours, _icon, _visuals) = (skin, model, colours, icon, visuals);
        Title = "RT Media Player";
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        // Where the desktop can't do see-through (Linux without a compositor), not white.
        TransparencyBackgroundFallback = new SolidColorBrush(colours.Surface);
        Width = _canvas.Width = skin.Width;
        Height = _canvas.Height = skin.Height;
        Topmost = skin.OnTop;
        DataContext = model;
        _canvas.Background = Brushes.Transparent;
        Content = _canvas;

        if (skin.Background is { } name)
        {
            _background = Picture(name);
            Put(new Image { Source = _background, Stretch = Stretch.Fill }, 0, 0, skin.Width, skin.Height);
        }
        foreach (var part in skin.Parts) Add(part, engine, does);

        _canvas.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        var plain = new MenuItem { Header = Words.T("Plain window") };
        plain.Click += (_, _) => does("plain");
        var close = new MenuItem { Header = Words.T("Close") };
        close.Click += (_, _) => does("close");
        _canvas.ContextMenu = new ContextMenu { ItemsSource = new[] { plain, close } };
        Opened += (_, _) => CutToShape();
        // Moved to a screen with another scale.
        ScalingChanged += (_, _) => Dispatcher.UIThread.Post(CutToShape);
        Closed += (_, _) =>
        {
            foreach (var undo in _undo) undo();
        };
    }

    /// <summary>The buttons, by what they do: for the tests.</summary>
    public Button? Part(string does) => _canvas.Children.OfType<Button>().FirstOrDefault(b => (string?)b.Tag == does);

    // What shows where a song has no cover: the player's own mark.
    private static readonly Lazy<Bitmap> LogoPicture = new(() =>
    {
        using var stream = typeof(SkinWindow).Assembly.GetManifestResourceStream("icon.png")!;
        return new Bitmap(stream);
    });

    private static Bitmap Logo => LogoPicture.Value;

    private void Put(Control control, double x, double y, double width, double height)
    {
        control.Width = width;
        control.Height = height;
        Canvas.SetLeft(control, x);
        Canvas.SetTop(control, y);
        _canvas.Children.Add(control);
    }

    private Bitmap? Picture(string name)
    {
        try
        {
            using var stream = new MemoryStream(_skin.Pictures[name]);
            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null; // a picture that says it is a PNG and isn't: that part is left blank
        }
    }

    private IBrush? Colour(string? colour, Color? otherwise = null)
    {
        Color? chosen = colour switch
        {
            null => otherwise,
            "@accent" => _colours.Accent,
            "@onaccent" => _colours.OnAccent,
            "@surface" => _colours.Surface,
            "@text" => _colours.Text,
            "@soft" => _colours.Soft,
            _ => Color.TryParse(colour, out var parsed) ? parsed : otherwise
        };
        return chosen is { } c ? new SolidColorBrush(c) : null;
    }

    private void Watch(Action update, params string[] properties)
    {
        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (properties.Contains(e.PropertyName)) update();
        }
        _model.PropertyChanged += Changed;
        _undo.Add(() => _model.PropertyChanged -= Changed);
        update();
    }

    private void Add(SkinPart part, PlayerEngine engine, Action<string> does)
    {
        var round = new CornerRadius(part.Radius);
        switch (part.Kind)
        {
            case "panel":
                Put(new Border
                {
                    CornerRadius = round,
                    Background = Colour(part.Fill),
                    BorderBrush = Colour(part.Color),
                    BorderThickness = new Thickness(part.Color is null ? 0 : 1.5)
                }, part.X, part.Y, part.Width, part.Height);
                break;
            case "picture" when part.Image is { } image:
                Put(new Image { Source = Picture(image), Stretch = Stretch.Fill }, part.X, part.Y, part.Width, part.Height);
                break;
            case "cover":
                var cover = new Image { Stretch = Stretch.UniformToFill };
                Watch(() => cover.Source = _model.Cover ?? Logo, nameof(MainViewModel.Cover));
                Put(new Border { CornerRadius = round, ClipToBounds = true, Background = Colour(part.Fill ?? "@accent"), Child = cover },
                    part.X, part.Y, part.Width, part.Height);
                break;
            case "screen":
                var art = new Image { Stretch = Stretch.Uniform };
                Watch(() =>
                {
                    art.Source = _model.Cover ?? Logo;
                    art.Margin = new Thickness(_model.Cover is null ? part.Height * 0.2 : 0);
                }, nameof(MainViewModel.Cover));
                Put(new Panel { Children = { art } }, part.X, part.Y, part.Width, part.Height);
                var view = Screen = new VideoView();
                view.Attach(engine);
                _undo.Add(view.Detach);
                // A song has no picture: the cover shows, and the last film doesn't linger.
                Watch(() =>
                {
                    if (!_model.HasPicture) view.Clear();
                }, nameof(MainViewModel.HasPicture));
                view.FrameShown += () => _model.HasPicture = true;
                Put(view, part.X, part.Y, part.Width, part.Height);
                break;
            case "visualiser":
                // The skin may fix a style; otherwise it is the one chosen in the player.
                var fixedStyle = Enum.TryParse<VisualStyle>(part.Does, ignoreCase: true, out var named) ? named : (VisualStyle?)null;
                var lines = Colour(part.Color, _colours.Accent)!;
                Put(new VisualiserView(_visuals, () => fixedStyle ?? (VisualStyle)_model.VisualStyleIndex, () => _model.CalmVisuals, () => lines),
                    part.X, part.Y, part.Width, part.Height);
                break;
            case "button":
                AddButton(part, does);
                break;
            case "slider":
                AddSlider(part);
                break;
            case "text":
                AddText(part);
                break;
        }
    }

    private void AddButton(SkinPart part, Action<string> does)
    {
        var button = new Button
        {
            Tag = part.Does,
            Padding = default,
            CornerRadius = new CornerRadius(part.Radius),
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        var picture = part.Image is { } image ? Picture(image) : null;
        var over = part.Over is { } o ? Picture(o) : picture;
        var down = part.Down is { } d ? Picture(d) : over;
        var icon = new Avalonia.Controls.Shapes.Path { Stretch = Stretch.None, Fill = Colour(part.Color, _colours.Text) };
        var face = new Image { Stretch = Stretch.Fill, Source = picture };
        var back = new Border
        {
            CornerRadius = new CornerRadius(part.Radius),
            Background = Colour(part.Fill) ?? Brushes.Transparent,
            Child = picture is not null ? face : new Viewbox { Margin = new Thickness(part.Width * 0.2), Child = new Canvas { Width = 24, Height = 24, Children = { icon } } }
        };
        button.Template = new FuncControlTemplate<Button>((_, _) => back);
        button.PointerEntered += (_, _) => { back.Opacity = 0.85; face.Source = over; };
        button.PointerExited += (_, _) => { back.Opacity = 1; face.Source = picture; };
        button.AddHandler(PointerPressedEvent, (_, _) => face.Source = down, handledEventsToo: true);
        button.AddHandler(PointerReleasedEvent, (_, _) => face.Source = picture, handledEventsToo: true);
        // A ring for whoever moves about with Tab.
        button.GotFocus += (_, e) =>
        {
            if (e.NavigationMethod != NavigationMethod.Tab) return;
            back.BorderBrush = Colour("@accent");
            back.BorderThickness = new Thickness(2);
        };
        button.LostFocus += (_, _) => back.BorderThickness = default;

        void Show(string drawing, string said)
        {
            icon.Data = _icon(drawing);
            // Drawn on a 24 by 24 field, like the player's other marks.
            AutomationProperties.SetName(button, Words.T(said));
            ToolTip.SetTip(button, Words.T(said));
        }

        switch (part.Does)
        {
            case "play":
                Watch(() => Show(_model.IsPlaying ? "PauseIcon" : "PlayIcon", "Play or pause"), nameof(MainViewModel.IsPlaying));
                button.Click += (_, _) => _model.PlayPauseCommand.Execute(null);
                break;
            case "stop":
                Show("StopIcon", "Stop");
                button.Click += (_, _) => _model.StopCommand.Execute(null);
                break;
            case "previous":
                Show("PreviousIcon", "Previous");
                button.Click += (_, _) => _model.PreviousCommand.Execute(null);
                break;
            case "next":
                Show("NextIcon", "Next");
                button.Click += (_, _) => _model.NextCommand.Execute(null);
                break;
            case "mute":
                Watch(() => Show(_model.Muted ? "MutedIcon" : "SoundIcon", "Mute or unmute"), nameof(MainViewModel.Muted));
                button.Click += (_, _) => _model.Muted = !_model.Muted;
                break;
            case "shuffle":
                Watch(() =>
                {
                    Show("ShuffleIcon", "Shuffle on or off");
                    button.Opacity = _model.Shuffle ? 1 : 0.45;
                }, nameof(MainViewModel.Shuffle));
                button.Click += (_, _) => _model.Shuffle = !_model.Shuffle;
                break;
            case "repeat":
                Watch(() =>
                {
                    Show(_model.IsRepeatingOne ? "RepeatOneIcon" : "RepeatIcon", "Change repeat");
                    button.Opacity = _model.IsRepeating ? 1 : 0.45;
                }, nameof(MainViewModel.RepeatIndex));
                button.Click += (_, _) => _model.ChangeRepeat();
                break;
            default:
                var (drawing, said) = part.Does switch
                {
                    "open" => ("OpenIcon", "Open file"),
                    "equaliser" => ("EqualiserIcon", "Open the equaliser"),
                    "plain" => ("PlainIcon", "Plain window"),
                    "minimize" => ("MinimizeIcon", "Minimize"),
                    _ => ("CloseIcon", "Close")
                };
                Show(drawing, said);
                button.Click += (_, _) => does(part.Does);
                break;
        }
        Put(button, part.X, part.Y, part.Width, part.Height);
    }

    private void AddSlider(SkinPart part)
    {
        var position = part.Does == "position";
        var slider = new Slider { Minimum = 0, Maximum = 100, MinHeight = 0, Tag = part.Does };
        if (position) slider.Bind(RangeBase.MaximumProperty, new Binding(nameof(MainViewModel.BarLength)));
        slider.Bind(RangeBase.ValueProperty, new Binding(position ? nameof(MainViewModel.PositionSeconds) : nameof(MainViewModel.ShownVolume))
        {
            Mode = BindingMode.TwoWay
        });
        if (Colour(part.Color) is { } colour)
        {
            foreach (var key in new[] { "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed",
                         "SliderThumbBackground", "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed" })
                slider.Resources[key] = colour;
        }
        AutomationProperties.SetName(slider, Words.T(position ? "Position" : "Volume"));
        // The theme's slider keeps room above and below that a skin's part doesn't have.
        slider.Resources["SliderPreContentMargin"] = new GridLength(0);
        slider.Resources["SliderPostContentMargin"] = new GridLength(0);
        Put(new Panel { Children = { slider } }, part.X, part.Y, part.Width, part.Height);
        slider.VerticalAlignment = VerticalAlignment.Center;
    }

    private void AddText(SkinPart part)
    {
        var text = new TextBlock
        {
            Foreground = Colour(part.Color, _colours.Text),
            FontSize = part.Size > 0 ? part.Size : 13,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = part.Align == "center" ? TextAlignment.Center : part.Align == "right" ? TextAlignment.Right : TextAlignment.Left
        };
        var box = new Border { ClipToBounds = true, Child = text, IsHitTestVisible = false };
        if (part.Does == "ticker") Tick(text, box, part.Width);
        else
        {
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            var name = part.Does switch
            {
                "title" => nameof(MainViewModel.Title),
                "details" => nameof(MainViewModel.Details),
                "time" => nameof(MainViewModel.TimeText),
                "position" => nameof(MainViewModel.PositionText),
                _ => nameof(MainViewModel.DurationText)
            };
            text.Bind(TextBlock.TextProperty, new Binding(name));
        }
        Put(box, part.X, part.Y, part.Width, part.Height);
    }

    // Title and details on one line, moving along only when it doesn't fit, and on Windows not
    // when animation effects are turned off.
    private void Tick(TextBlock text, Border box, double room)
    {
        var at = 0.0;
        var wide = 0.0;
        var move = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        move.Tick += (_, _) =>
        {
            at -= 1;
            if (at < -wide) at = room;
            text.RenderTransform = new TranslateTransform(at, 0);
        };
        Watch(() =>
        {
            text.Text = string.IsNullOrEmpty(_model.Details) ? _model.Title : $"{_model.Title}  ·  {_model.Details}";
            text.Width = double.NaN;
            text.Measure(Size.Infinity);
            wide = text.DesiredSize.Width;
            at = 0;
            text.RenderTransform = null;
            var fits = wide <= room;
            text.Width = fits ? room : wide;
            box.Child = fits ? text : new Canvas { Children = { Detached(text) } };
            move.IsEnabled = !fits && (!OperatingSystem.IsWindows() || WindowShape.Animations());
            if (!fits && !move.IsEnabled)
            {
                // Still: cut short with dots, and whole in the tip.
                box.Child = Detached(text);
                text.Width = room;
                text.TextTrimming = TextTrimming.CharacterEllipsis;
            }
        }, nameof(MainViewModel.Title), nameof(MainViewModel.Details));
        _undo.Add(move.Stop);

        TextBlock Detached(TextBlock block)
        {
            if (block.Parent is Canvas old) old.Children.Remove(block);
            else box.Child = null;
            return block;
        }
    }

    // Windows gives clicks to the whole rectangle unless the window itself is cut to shape. The
    // Mac does this by itself; on Linux the see-through parts still take clicks.
    private void CutToShape()
    {
        if (!OperatingSystem.IsWindows() || TryGetPlatformHandle()?.Handle is not { } window) return;
        try
        {
            WindowShape.Cut(window, Outline(_skin, RenderScaling));
        }
        catch (Exception)
        {
            // A window left whole still works; a player that stops doesn't.
        }
    }

    /// <summary>
    /// The window's outline as rows: where the background is drawn, and where a part is. Empty
    /// for a skin without a background. The picture is read with Skia itself, so this gives the
    /// same answer whatever the window is being drawn with.
    /// </summary>
    public static IReadOnlyList<(int Left, int Top, int Right, int Bottom)> Outline(ReconSkin skin, double scaling)
    {
        if (skin.Background is not { } name) return [];
        using var picture = SKBitmap.Decode(skin.Pictures[name]);
        if (picture is null) return [];
        var width = skin.Width;
        var height = skin.Height;
        // Parts drawn over a see-through place are part of the window too.
        bool UnderAPart(int x, int y) => skin.Parts.Any(p => x >= p.X && x < p.X + p.Width && y >= p.Y && y < p.Y + p.Height);
        return SkinShape.Rows(
            (x, y) => UnderAPart(x, y) ? (byte)255 : picture.GetPixel(x * picture.Width / width, y * picture.Height / height).Alpha,
            width, height, scaling);
    }
}
