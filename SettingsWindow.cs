using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace QuickWhiteboard;

public sealed class SettingsWindow : Window
{
    private static readonly IBrush Ink = Brush.Parse("#182230");
    private static readonly IBrush Muted = Brush.Parse("#667085");
    private static readonly IBrush Blue = Brush.Parse("#2563EB");
    private static readonly string[] ColorNames = { "Red", "Blue", "Green", "White", "Black" };
    private readonly SettingsStore _settingsStore;
    private readonly WhiteboardSettings _settings;
    private readonly List<Button> _colorButtons = new();
    private readonly Dictionary<ShortcutAction, Button> _shortcutButtons = new();
    private readonly Dictionary<ShortcutAction, TextBlock> _shortcutValues = new();
    private Slider _penWidth = null!;
    private Slider _pressureSensitivity = null!;
    private Slider _highlighterOpacity = null!;
    private Slider _eraserRadius = null!;
    private TextBlock _status = null!;
    private ShortcutAction? _recordingShortcutAction;

    public event Action? SettingsSaved;

    public SettingsWindow(SettingsStore settingsStore)
    {
        _settingsStore = settingsStore;
        _settings = _settingsStore.Load();
        Title = "Quick Whiteboard Settings";
        Width = 520;
        Height = 620;
        MinWidth = 480;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush.Parse("#F3F5F8");

        var root = new Grid
        {
            Margin = new Thickness(26),
            RowDefinitions = new RowDefinitions("Auto,*,Auto")
        };

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 11,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 16)
        };
        header.Children.Add(new Border
        {
            Width = 38,
            Height = 38,
            CornerRadius = new CornerRadius(12),
            Background = Blue,
            Child = new TextBlock
            {
                Text = "S",
                FontSize = 17,
                FontWeight = FontWeight.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        });
        var heading = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        heading.Children.Add(new TextBlock
        {
            Text = "Settings",
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = Ink
        });
        heading.Children.Add(new TextBlock
        {
            Text = "Make the board feel right for you",
            FontSize = 12,
            Foreground = Muted
        });
        header.Children.Add(heading);
        root.Children.Add(header);

        var settingsContent = new StackPanel { Spacing = 17 };
        settingsContent.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock
                {
                    Text = "Drawing defaults",
                    FontSize = 16,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Ink
                },
                new TextBlock
                {
                    Text = "Defaults for future launches. Saving updates this overlay too.",
                    FontSize = 12,
                    Foreground = Muted
                }
            }
        });

        var colorSection = new StackPanel { Spacing = 9 };
        colorSection.Children.Add(new TextBlock
        {
            Text = "Default ink",
            FontSize = 13,
            FontWeight = FontWeight.Medium,
            Foreground = Ink
        });
        var colorRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7
        };
        for (var index = 0; index < DrawingSurface.Palette.Count; index++)
        {
            var colorIndex = index;
            var color = DrawingSurface.Palette[index];
            var swatch = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(color),
                BorderBrush = Brush.Parse(color == Colors.White ? "#C8D0DB" : "#26000000"),
                BorderThickness = new Thickness(1)
            };
            var button = new Button
            {
                Content = swatch,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(5),
                MinWidth = 32,
                MinHeight = 32
            };
            ToolTip.SetTip(button, ColorNames[colorIndex]);
            button.Click += (_, _) =>
            {
                _settings.DefaultColorIndex = colorIndex;
                UpdateColorSelection();
            };
            _colorButtons.Add(button);
            colorRow.Children.Add(button);
        }
        colorSection.Children.Add(colorRow);
        settingsContent.Children.Add(colorSection);

        settingsContent.Children.Add(BuildMetric(
            "Pen width",
            "Default stroke thickness",
            2,
            20,
            _settings.PenWidth,
            value => _settings.PenWidth = value,
            out _penWidth));
        settingsContent.Children.Add(BuildMetric(
            "Pressure response",
            "How much stylus or touch force changes line width",
            0,
            2,
            _settings.PressureSensitivity,
            value => _settings.PressureSensitivity = value,
            out _pressureSensitivity,
            value => $"{value:0.0}×",
            0.1));
        settingsContent.Children.Add(BuildMetric(
            "Highlighter opacity",
            "Lower values keep more of the desktop visible beneath strokes",
            0.08,
            0.45,
            _settings.HighlighterOpacity,
            value => _settings.HighlighterOpacity = value,
            out _highlighterOpacity,
            value => $"{value:P0}",
            0.01));
        settingsContent.Children.Add(BuildMetric(
            "Eraser radius",
            "Radius around the pointer that removes ink",
            6,
            42,
            _settings.EraserRadius,
            value => _settings.EraserRadius = value,
            out _eraserRadius));

        var shortcutSection = new StackPanel { Spacing = 8 };
        shortcutSection.Children.Add(new TextBlock
        {
            Text = "Keyboard shortcuts",
            FontSize = 13,
            FontWeight = FontWeight.Medium,
            Foreground = Ink
        });
        shortcutSection.Children.Add(new TextBlock
        {
            Text = "Set shortcuts for every toolbar action and ink color.",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Muted
        });
        foreach (var action in Enum.GetValues<ShortcutAction>())
            shortcutSection.Children.Add(BuildShortcutRow(action));
        shortcutSection.Children.Add(new TextBlock
        {
            Text = "Shortcuts work while the overlay is open. Use Ctrl, Alt, Shift, or Meta with a key.",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Muted
        });
        settingsContent.Children.Add(shortcutSection);

        var card = new Border
        {
            Background = Brushes.White,
            BorderBrush = Brush.Parse("#E5E9F0"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(20),
            Child = new ScrollViewer
            {
                Content = settingsContent,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            }
        };
        Grid.SetRow(card, 1);
        root.Children.Add(card);

        var footer = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(2, 13, 2, 0)
        };
        var footerButtons = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 8
        };
        var reset = MakeButton("Reset defaults");
        reset.Click += (_, _) => ResetDefaults();
        footerButtons.Children.Add(reset);

        var cancel = MakeButton("Cancel");
        cancel.Click += (_, _) => Close();
        Grid.SetColumn(cancel, 1);
        footerButtons.Children.Add(cancel);

        var save = MakeButton("Save settings", primary: true);
        save.Click += (_, _) => SaveSettings();
        Grid.SetColumn(save, 2);
        footerButtons.Children.Add(save);
        footer.Children.Add(footerButtons);

        _status = new TextBlock
        {
            Text = "Changes stay local to this device after saving.",
            FontSize = 11,
            Foreground = Muted,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        footer.Children.Add(_status);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
        AddHandler(KeyDownEvent, HandleShortcutRecording, RoutingStrategies.Tunnel);
        UpdateColorSelection();
    }

    private Control BuildShortcutRow(ShortcutAction action)
    {
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(new TextBlock
        {
            Text = ShortcutBinding.ActionName(action),
            FontSize = 12,
            Foreground = Ink,
            MinWidth = 86,
            VerticalAlignment = VerticalAlignment.Center
        });

        var binding = ShortcutBinding.TryParse(_settings.GetShortcut(action), out var parsed)
            ? parsed
            : ShortcutBinding.DefaultFor(action);
        var value = new TextBlock
        {
            Text = binding.DisplayText,
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Ink,
            VerticalAlignment = VerticalAlignment.Center
        };
        _shortcutValues[action] = value;
        Grid.SetColumn(value, 1);
        row.Children.Add(value);

        var button = MakeButton("Set");
        button.Click += (_, _) => BeginShortcutRecording(action);
        _shortcutButtons[action] = button;
        Grid.SetColumn(button, 2);
        row.Children.Add(button);
        return row;
    }

    private static Control BuildMetric(
        string title,
        string description,
        double minimum,
        double maximum,
        double initialValue,
        Action<double> update,
        out Slider slider,
        Func<double, string>? formatValue = null,
        double tickFrequency = 1)
    {
        formatValue ??= value => $"{value:0} px";
        var section = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnDefinitions = new ColumnDefinitions("*,Auto")
        };
        section.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeight.Medium,
            Foreground = Ink
        });
        var value = new TextBlock
        {
            Text = formatValue(initialValue),
            FontSize = 12,
            Foreground = Muted,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(value, 1);
        section.Children.Add(value);

        var descriptionText = new TextBlock
        {
            Text = description,
            FontSize = 11,
            Foreground = Muted,
            Margin = new Thickness(0, 2, 0, 0)
        };
        Grid.SetRow(descriptionText, 1);
        section.Children.Add(descriptionText);

        slider = new Slider
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = Math.Clamp(initialValue, minimum, maximum),
            IsSnapToTickEnabled = true,
            TickFrequency = tickFrequency,
            Margin = new Thickness(0, 8, 0, 0)
        };
        slider.ValueChanged += (_, args) =>
        {
            value.Text = formatValue(args.NewValue);
            update(args.NewValue);
        };
        Grid.SetRow(slider, 2);
        Grid.SetColumnSpan(slider, 2);
        section.Children.Add(slider);
        return section;
    }

    private void UpdateColorSelection()
    {
        for (var index = 0; index < _colorButtons.Count; index++)
        {
            var active = index == _settings.DefaultColorIndex;
            _colorButtons[index].Background = active ? Brush.Parse("#EAF1FF") : Brushes.Transparent;
            _colorButtons[index].BorderBrush = active ? Brush.Parse("#A9C4FF") : Brushes.Transparent;
        }
    }

    private void ResetDefaults()
    {
        var defaults = new WhiteboardSettings();
        _settings.DefaultColorIndex = defaults.DefaultColorIndex;
        foreach (var action in Enum.GetValues<ShortcutAction>())
        {
            var binding = ShortcutBinding.DefaultFor(action);
            _settings.SetShortcut(action, binding.ToString());
            _shortcutValues[action].Text = binding.DisplayText;
        }
        _penWidth.Value = defaults.PenWidth;
        _pressureSensitivity.Value = defaults.PressureSensitivity;
        _highlighterOpacity.Value = defaults.HighlighterOpacity;
        _eraserRadius.Value = defaults.EraserRadius;
        UpdateColorSelection();
        StopShortcutRecording();
        _status.Text = "Defaults restored. Save to apply.";
    }

    private void BeginShortcutRecording(ShortcutAction action)
    {
        if (_recordingShortcutAction is not null)
        {
            StopShortcutRecording();
            _status.Text = "Shortcut recording cancelled.";
            return;
        }

        _recordingShortcutAction = action;
        _shortcutButtons[action].Content = "Cancel";
        _status.Text = $"Press a shortcut for {ShortcutBinding.ActionName(action)}.";
        Activate();
    }

    private void HandleShortcutRecording(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (_recordingShortcutAction is not null)
            {
                StopShortcutRecording();
                _status.Text = "Shortcut recording cancelled.";
                return;
            }

            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.Shutdown();
            else
                Close();
            return;
        }

        if (_recordingShortcutAction is not { } action)
            return;

        e.Handled = true;
        if (ShortcutBinding.IsModifierKey(e.Key))
        {
            _status.Text = "Keep holding the modifier, then press a key.";
            return;
        }

        if (e.Key == Key.None)
        {
            _status.Text = "That key cannot be used for a shortcut.";
            return;
        }

        if (e.KeyModifiers == KeyModifiers.None)
        {
            _status.Text = "Add Ctrl, Alt, Shift, or Meta to the shortcut.";
            return;
        }

        var shortcut = new ShortcutBinding(e.Key, e.KeyModifiers);
        ShortcutAction? conflictingAction = null;
        foreach (var other in Enum.GetValues<ShortcutAction>())
        {
            if (other != action
                && ShortcutBinding.TryParse(_settings.GetShortcut(other), out var current)
                && current == shortcut)
            {
                conflictingAction = other;
                break;
            }
        }
        if (conflictingAction is { } conflict)
        {
            _status.Text = $"That shortcut is already assigned to {ShortcutBinding.ActionName(conflict)}.";
            return;
        }

        _settings.SetShortcut(action, shortcut.ToString());
        _shortcutValues[action].Text = shortcut.DisplayText;
        StopShortcutRecording();
        _status.Text = "Shortcut updated. Save to apply.";
    }

    private void StopShortcutRecording()
    {
        if (_recordingShortcutAction is { } action)
            _shortcutButtons[action].Content = "Set";
        _recordingShortcutAction = null;
    }

    private void SaveSettings()
    {
        try
        {
            _settingsStore.Save(_settings);
            SettingsSaved?.Invoke();
            Close();
        }
        catch (Exception exception)
        {
            _status.Text = $"Could not save settings · {exception.Message}";
        }
    }

    private static Button MakeButton(string label, bool primary = false) => new()
    {
        Content = label,
        FontSize = 12,
        FontWeight = primary ? FontWeight.SemiBold : FontWeight.Normal,
        Foreground = primary ? Brushes.White : Ink,
        Background = primary ? Blue : Brush.Parse("#F2F4F7"),
        BorderBrush = primary ? Blue : Brush.Parse("#E4E7EC"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(11, 7)
    };
}
