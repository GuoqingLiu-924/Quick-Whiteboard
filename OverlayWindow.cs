using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace QuickWhiteboard;

public sealed class OverlayWindow : Window
{
    private static readonly IBrush Ink = Brush.Parse("#182230");
    private static readonly IBrush Muted = Brush.Parse("#667085");
    private static readonly IBrush Blue = Brush.Parse("#2563EB");
    private readonly DrawingSurface _drawing = new();
    private readonly SettingsStore _settingsStore;
    private readonly TextBlock _status = new();
    private readonly List<(Button Button, Color Color)> _colorButtons = new();
    private readonly Dictionary<ShortcutAction, ShortcutBinding> _shortcuts = new();
    private readonly Dictionary<ShortcutAction, Button> _actionButtons = new();
    private ScrollViewer? _toolbarHost;
    private Border? _toolbarBorder;
    private Control? _toolbarDragHandle;
    private IPointer? _toolbarPointer;
    private Point _toolbarDragStart;
    private Thickness _toolbarMarginStart;
    private Slider? _sizeSlider;
    private Button? _penButton;
    private Button? _markerButton;
    private Button? _highlighterButton;
    private Button? _eraserButton;
    private Button? _undoButton;
    private Button? _clearButton;
    private Button? _saveButton;
    private bool _eraseOnKey;
    private DrawingTool _toolBeforeEraseKey = DrawingTool.Pen;
    private bool _screenshotInProgress;

    public OverlayWindow(WhiteboardSettings settings, SettingsStore settingsStore)
    {
        _settingsStore = settingsStore;
        Title = "Quick Whiteboard Overlay";
        Icon = new WindowIcon(Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "quick-whiteboard.png"));
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowState = WindowState.FullScreen;
        WindowDecorations = WindowDecorations.None;
        CanResize = false;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };

        ApplySettings(settings);

        var root = new Grid();
        root.Children.Add(_drawing);
        root.Children.Add(BuildToolbar());
        Content = root;

        _drawing.Changed += UpdateStatus;
        KeyDown += HandleKeyDown;
        KeyUp += HandleKeyUp;
        Opened += (_, _) =>
        {
            ConfigureOverlayBounds();
            WindowState = WindowState.FullScreen;
            _drawing.Focus();
        };
        UpdateStatus();
        UpdateToolButtons();
    }

    private void ConfigureOverlayBounds()
    {
        var screen = Screens.Primary;
        if (screen is null)
            return;

        var scale = double.IsFinite(screen.Scaling) && screen.Scaling > 0
            ? screen.Scaling
            : 1;
        Position = screen.Bounds.Position;
        Width = screen.Bounds.Width / scale;
        Height = screen.Bounds.Height / scale;
    }

    private Control BuildToolbar()
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center
        };

        var gripGlyph = new ToolbarGrip
        {
            Width = 16,
            Height = 24,
            VerticalAlignment = VerticalAlignment.Center
        };
        var grip = new Border
        {
            Child = gripGlyph,
            Background = Brushes.Transparent,
            Width = 25,
            Height = 34,
            Cursor = new Cursor(StandardCursorType.SizeAll),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(grip, "Drag to move toolbar");
        _toolbarDragHandle = grip;
        grip.PointerPressed += HandleToolbarPointerPressed;
        grip.PointerMoved += HandleToolbarPointerMoved;
        grip.PointerReleased += HandleToolbarPointerReleased;
        grip.PointerCaptureLost += HandleToolbarPointerCaptureLost;
        content.Children.Add(grip);
        content.Children.Add(Separator());

        AddToolButton(content, ShortcutAction.Pen, "M3 17.25V21h3.75L17.81 9.94l-3.75-3.75L3 17.25z M14.06 6.19l2.83-2.83a2 2 0 0 1 2.83 0l1.72 1.72a2 2 0 0 1 0 2.83l-2.83 2.83");
        AddToolButton(content, ShortcutAction.Marker, "M4 17 15 6l5 5L9 22H4z M13 8l5 5 M6 18h3");
        AddToolButton(content, ShortcutAction.Highlighter, "M3 17 14 6l5 5L8 22H3z M12 8l5 5 M8 22h13");
        AddToolButton(content, ShortcutAction.Eraser, "M15 4l5 5a2 2 0 0 1 0 3l-8 8H8l-4-4a2 2 0 0 1 0-3l7-7a3 3 0 0 1 4-2z M7 11l6 6 M12 20h8");
        content.Children.Add(Separator());

        var colors = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Center
        };
        for (var index = 0; index < DrawingSurface.Palette.Count; index++)
            AddColorButton(colors, index);
        content.Children.Add(colors);
        content.Children.Add(Separator());

        var sizeGroup = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center
        };
        var size = new Slider
        {
            Minimum = 2,
            Maximum = 20,
            Value = _drawing.StrokeWidth,
            Width = 96,
            VerticalAlignment = VerticalAlignment.Center,
            IsSnapToTickEnabled = true,
            TickFrequency = 1,
            Foreground = Blue
        };
        ToolTip.SetTip(size, "Stroke size");
        _sizeSlider = size;
        size.ValueChanged += (_, args) => _drawing.StrokeWidth = args.NewValue;
        sizeGroup.Children.Add(size);
        var sizeValue = new TextBlock
        {
            Text = $"{_drawing.StrokeWidth:0}",
            FontSize = 11,
            Foreground = Muted,
            Width = 18,
            VerticalAlignment = VerticalAlignment.Center
        };
        size.ValueChanged += (_, args) => sizeValue.Text = $"{args.NewValue:0}";
        sizeGroup.Children.Add(sizeValue);
        content.Children.Add(sizeGroup);
        content.Children.Add(Separator());

        _undoButton = AddActionButton(content, ShortcutAction.Undo,
            "M9 14 4 9l5-5v3h6a5 5 0 0 1 0 10h-2", () => _drawing.Undo());
        _clearButton = AddActionButton(content, ShortcutAction.Clear,
            "M4 7h16 M10 11v6 M14 11v6 M5 7l1 14h12l1-14 M9 7V4h6v3", () => _drawing.Clear());
        _saveButton = AddActionButton(content, ShortcutAction.SaveSvg,
            "M5 3h12l4 4v14H3V3z M7 3v6h10V3 M7 21v-8h10v8", () => _ = SaveDrawingAsync());
        AddActionButton(content, ShortcutAction.Screenshot,
            "M8 4H6a2 2 0 0 0-2 2v2 M16 4h2a2 2 0 0 1 2 2v2 M20 16v2a2 2 0 0 1-2 2h-2 M8 20H6a2 2 0 0 1-2-2v-2",
            () => _ = CaptureScreenshotAsync());
        AddActionButton(content, ShortcutAction.Settings,
            "M12 8a4 4 0 1 0 0 8a4 4 0 0 0 0-8z M19.4 13.5a7.8 7.8 0 0 0 0-3l1.7-1.3-1.7-3-2 .8a8 8 0 0 0-2.6-1.5L14.5 3h-5l-.3 2.5a8 8 0 0 0-2.6 1.5l-2-.8-1.7 3 1.7 1.3a7.8 7.8 0 0 0 0 3l-1.7 1.3 1.7 3 2-.8a8 8 0 0 0 2.6 1.5l.3 2.5h5l.3-2.5a8 8 0 0 0 2.6-1.5l2 .8 1.7-3z",
            () => _ = OpenSettingsAsync());
        content.Children.Add(Separator());

        _status.Text = "Ready to draw";
        _status.Foreground = Muted;
        _status.FontSize = 11;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.MinWidth = 72;
        content.Children.Add(_status);
        content.Children.Add(Separator());

        AddActionButton(content, ShortcutAction.Close, "M6 6l12 12 M18 6 6 18", Close);

        var toolbar = new Border
        {
            Child = content,
            Background = Brush.Parse("#F2F6F9FF"),
            BorderBrush = Brush.Parse("#D6DFEC"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(10, 9),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        _toolbarBorder = toolbar;

        var host = new ScrollViewer
        {
            Content = toolbar,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16, 14, 16, 0)
        };
        _toolbarHost = host;
        return host;
    }

    private void HandleToolbarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_toolbarHost is null || _toolbarDragHandle is null)
            return;

        _toolbarPointer = e.Pointer;
        _toolbarDragStart = e.GetPosition(this);
        _toolbarMarginStart = _toolbarHost.Margin;
        e.Pointer.Capture(_toolbarDragHandle);
        e.Handled = true;
    }

    private void HandleToolbarPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_toolbarPointer != e.Pointer)
            return;

        var position = e.GetPosition(this);
        SetToolbarPosition(
            _toolbarMarginStart.Left + position.X - _toolbarDragStart.X,
            _toolbarMarginStart.Top + position.Y - _toolbarDragStart.Y);
        e.Handled = true;
    }

    private void HandleToolbarPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_toolbarPointer != e.Pointer)
            return;

        e.Pointer.Capture(null);
        _toolbarPointer = null;
        e.Handled = true;
    }

    private void HandleToolbarPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _toolbarPointer = null;
    }

    private void SetToolbarPosition(double x, double y)
    {
        if (_toolbarHost is null || _toolbarBorder is null)
            return;

        var windowWidth = Bounds.Width;
        var windowHeight = Bounds.Height;
        var toolbarWidth = _toolbarBorder.Bounds.Width;
        var toolbarHeight = _toolbarBorder.Bounds.Height;
        var maxX = Math.Max(0, windowWidth - Math.Min(toolbarWidth, windowWidth));
        var maxY = Math.Max(0, windowHeight - Math.Min(toolbarHeight, windowHeight));
        var left = Math.Clamp(x, 0, maxX);
        var top = Math.Clamp(y, 0, maxY);
        var right = Math.Max(0, windowWidth - left - toolbarWidth);
        _toolbarHost.Margin = new Thickness(left, top, right, 0);
    }

    private void AddToolButton(Panel row, ShortcutAction action, string geometry)
    {
        var button = AddActionButton(row, action, geometry, () => SetTool(action switch
        {
            ShortcutAction.Pen => DrawingTool.Pen,
            ShortcutAction.Marker => DrawingTool.Marker,
            ShortcutAction.Highlighter => DrawingTool.Highlighter,
            ShortcutAction.Eraser => _drawing.IsErasing ? DrawingTool.Pen : DrawingTool.Eraser,
            _ => _drawing.Tool
        }));
        switch (action)
        {
            case ShortcutAction.Pen: _penButton = button; break;
            case ShortcutAction.Marker: _markerButton = button; break;
            case ShortcutAction.Highlighter: _highlighterButton = button; break;
            case ShortcutAction.Eraser: _eraserButton = button; break;
        }
    }

    private Button AddActionButton(Panel row, ShortcutAction action, string geometry, Action clicked)
    {
        var button = MakeButton(ShortcutBinding.ActionName(action), geometry);
        button.Click += (_, _) => clicked();
        _actionButtons[action] = button;
        row.Children.Add(button);
        return button;
    }

    private void AddColorButton(Panel row, int index)
    {
        var color = DrawingSurface.Palette[index];
        var action = ColorShortcutAction(index);
        var swatch = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(color),
            BorderBrush = Brush.Parse(color == Colors.White ? "#C8D0DB" : "#26000000"),
            BorderThickness = new Thickness(1)
        };
        var button = new Button
        {
            Content = swatch,
            Tag = color,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(7),
            MinWidth = 36,
            MinHeight = 36,
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(button, ShortcutBinding.ActionName(action));
        button.Click += (_, _) => SelectColor(index);
        _actionButtons[action] = button;
        _colorButtons.Add((button, color));
        row.Children.Add(button);
    }

    private static ShortcutAction ColorShortcutAction(int index) => index switch
    {
        0 => ShortcutAction.Red,
        1 => ShortcutAction.Blue,
        2 => ShortcutAction.Green,
        3 => ShortcutAction.White,
        4 => ShortcutAction.Black,
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    private static Border Separator() => new()
    {
        Width = 1,
        Height = 28,
        Background = Brush.Parse("#DCE3ED"),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(1, 0)
    };

    private static Button MakeButton(string label, string iconGeometry)
    {
        var button = new Button
        {
            Content = new ToolbarGlyph(iconGeometry)
            {
                Width = 18,
                Height = 18
            },
            Background = Brush.Parse("#F4F6FA"),
            BorderBrush = Brush.Parse("#E2E7EF"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(8),
            MinWidth = 36,
            MinHeight = 36,
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTip.SetTip(button, label);
        return button;
    }

    private void SetTool(DrawingTool tool)
    {
        _drawing.Tool = tool;
        UpdateToolButtons();
    }

    public void ApplySettings(WhiteboardSettings settings)
    {
        _drawing.StrokeColor = DrawingSurface.Palette[
            Math.Clamp(settings.DefaultColorIndex, 0, DrawingSurface.Palette.Count - 1)];
        _drawing.StrokeWidth = double.IsFinite(settings.PenWidth)
            ? Math.Clamp(settings.PenWidth, 2, 20)
            : 4;
        _drawing.PressureSensitivity = double.IsFinite(settings.PressureSensitivity)
            ? Math.Clamp(settings.PressureSensitivity, 0, 2)
            : 1;
        _drawing.HighlighterOpacity = double.IsFinite(settings.HighlighterOpacity)
            ? Math.Clamp(settings.HighlighterOpacity, 0.08, 0.45)
            : 0.18;
        _drawing.EraserRadius = double.IsFinite(settings.EraserRadius)
            ? Math.Clamp(settings.EraserRadius, 6, 42)
            : 15;
        _shortcuts.Clear();
        foreach (var action in Enum.GetValues<ShortcutAction>())
        {
            _shortcuts[action] = ShortcutBinding.TryParse(settings.GetShortcut(action), out var shortcut)
                ? shortcut
                : ShortcutBinding.DefaultFor(action);
        }
        if (_sizeSlider is not null)
            _sizeSlider.Value = _drawing.StrokeWidth;
        UpdateToolButtons();
    }

    private void UpdateToolButtons()
    {
        SetButtonActive(_penButton, _drawing.Tool == DrawingTool.Pen);
        SetButtonActive(_markerButton, _drawing.Tool == DrawingTool.Marker);
        SetButtonActive(_highlighterButton, _drawing.Tool == DrawingTool.Highlighter);
        SetButtonActive(_eraserButton, _drawing.IsErasing);
        UpdateActionTooltips();
        UpdateColorButtons();
    }

    private void UpdateActionTooltips()
    {
        foreach (var (action, button) in _actionButtons)
            if (_shortcuts.TryGetValue(action, out var shortcut))
                ToolTip.SetTip(button, $"{ShortcutBinding.ActionName(action)} · {shortcut.DisplayText}");
    }

    private void UpdateColorButtons()
    {
        foreach (var (button, color) in _colorButtons)
        {
            var active = !_drawing.IsErasing && color == _drawing.StrokeColor;
            button.Background = active ? Brush.Parse("#DCE9FF") : Brush.Parse("#F4F6FA");
            button.BorderBrush = active ? Brush.Parse("#A9C4FF") : Brush.Parse("#E2E7EF");
        }
    }

    private void SelectColor(int index)
    {
        _drawing.StrokeColor = DrawingSurface.Palette[index];
        if (_drawing.IsErasing)
            SetTool(DrawingTool.Pen);
        else
            UpdateColorButtons();
    }

    private void RunShortcutAction(ShortcutAction action)
    {
        switch (action)
        {
            case ShortcutAction.Pen: SetTool(DrawingTool.Pen); break;
            case ShortcutAction.Marker: SetTool(DrawingTool.Marker); break;
            case ShortcutAction.Highlighter: SetTool(DrawingTool.Highlighter); break;
            case ShortcutAction.Eraser: SetTool(DrawingTool.Eraser); break;
            case ShortcutAction.Undo: _drawing.Undo(); break;
            case ShortcutAction.Clear: _drawing.Clear(); break;
            case ShortcutAction.SaveSvg: _ = SaveDrawingAsync(); break;
            case ShortcutAction.Screenshot: _ = CaptureScreenshotAsync(); break;
            case ShortcutAction.Settings: _ = OpenSettingsAsync(); break;
            case ShortcutAction.Close: Close(); break;
            case ShortcutAction.Red: SelectColor(0); break;
            case ShortcutAction.Blue: SelectColor(1); break;
            case ShortcutAction.Green: SelectColor(2); break;
            case ShortcutAction.White: SelectColor(3); break;
            case ShortcutAction.Black: SelectColor(4); break;
        }
    }

    private static void SetButtonActive(Button? button, bool active)
    {
        if (button is null)
            return;

        button.Background = active ? Brush.Parse("#DCE9FF") : Brush.Parse("#F4F6FA");
        button.BorderBrush = active ? Brush.Parse("#A9C4FF") : Brush.Parse("#E2E7EF");
        button.Foreground = active ? Blue : Ink;
        if (button.Content is ToolbarGlyph icon)
        {
            icon.Stroke = active ? Blue : Ink;
            icon.InvalidateVisual();
        }
    }

    private void UpdateStatus()
    {
        var count = _drawing.StrokeCount;
        _status.Text = count == 0
            ? "Ready"
            : $"{count} stroke{(count == 1 ? string.Empty : "s")} · unsaved";
        if (_undoButton is not null)
            _undoButton.IsEnabled = count > 0;
        if (_clearButton is not null)
            _clearButton.IsEnabled = count > 0;
        if (_saveButton is not null)
            _saveButton.IsEnabled = count > 0;
    }

    private async Task SaveDrawingAsync()
    {
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save whiteboard drawing",
                SuggestedFileName = "whiteboard.svg",
                DefaultExtension = "svg",
                FileTypeChoices = new List<FilePickerFileType>
                {
                    new("SVG image") { Patterns = new[] { "*.svg" } }
                }
            });

            if (file is null)
                return;

            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(_drawing.ExportSvg());
            _status.Text = $"Saved {file.Name}";
        }
        catch (Exception exception)
        {
            _status.Text = $"Save failed · {exception.Message}";
        }
    }

    private async Task OpenSettingsAsync()
    {
        var settings = new SettingsWindow(_settingsStore);
        settings.SettingsSaved += () => ApplySettings(_settingsStore.Load());
        await settings.ShowDialog(this);
    }

    private async Task CaptureScreenshotAsync()
    {
        if (_screenshotInProgress)
            return;

        _screenshotInProgress = true;
        try
        {
            _status.Text = OperatingSystem.IsLinux()
                ? "Complete the system screenshot prompt…"
                : "Capturing desktop…";
            using var image = await DesktopScreenshotService.CaptureAsync(this);
            var clipboard = Clipboard
                ?? throw new InvalidOperationException("Clipboard access is unavailable.");
            await clipboard.SetBitmapAsync(image);
            _status.Text = "Screenshot copied · drawing still open";
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Screenshot cancelled · drawing retained";
        }
        catch (Exception exception)
        {
            _status.Text = $"Screenshot failed · {exception.Message}";
        }
        finally
        {
            _screenshotInProgress = false;
        }
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        foreach (var (action, shortcut) in _shortcuts)
        {
            if (!shortcut.Matches(e))
                continue;

            RunShortcutAction(action);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.E)
        {
            if (!_eraseOnKey)
            {
                _eraseOnKey = true;
                _toolBeforeEraseKey = _drawing.Tool;
                SetTool(DrawingTool.Eraser);
            }
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Delete)
        {
            _drawing.Clear();
            e.Handled = true;
            return;
        }

        var colorIndex = e.KeyModifiers == KeyModifiers.None ? e.Key switch
        {
            Key.D1 => 0,
            Key.D2 => 1,
            Key.D3 => 2,
            Key.D4 => 3,
            Key.D5 => 4,
            _ => -1
        } : -1;

        if (colorIndex >= 0)
        {
            SelectColor(colorIndex);
            e.Handled = true;
        }
    }

    private void HandleKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.E && _eraseOnKey)
        {
            _eraseOnKey = false;
            SetTool(_toolBeforeEraseKey);
            e.Handled = true;
        }
    }

    private sealed class ToolbarGlyph(string path) : Control
    {
        private readonly Geometry _geometry = Geometry.Parse(path);

        public IBrush Stroke { get; set; } = Ink;

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            var scaleX = Bounds.Width / 24;
            var scaleY = Bounds.Height / 24;
            using (context.PushTransform(Matrix.CreateScale(scaleX, scaleY)))
                context.DrawGeometry(null, new Pen(Stroke, 1.7), _geometry);
        }
    }

    private sealed class ToolbarGrip : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            var brush = Brush.Parse("#98A2B3");
            for (var column = 0; column < 2; column++)
                for (var row = 0; row < 3; row++)
                    context.DrawEllipse(brush, null,
                        new Point(Bounds.Width / 2 - 3.5 + column * 7, Bounds.Height / 2 - 7 + row * 7),
                        1.45, 1.45);
        }
    }
}
