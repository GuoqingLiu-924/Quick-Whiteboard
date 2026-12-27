using Avalonia.Input;

namespace QuickWhiteboard;

public enum ShortcutAction
{
    Pen,
    Marker,
    Highlighter,
    Eraser,
    Undo,
    Clear,
    SaveSvg,
    Screenshot,
    Settings,
    Close,
    Red,
    Blue,
    Green,
    White,
    Black
}

public readonly record struct ShortcutBinding(Key Key, KeyModifiers Modifiers)
{
    public const string DefaultText = "Ctrl+Shift+C";

    public static ShortcutBinding Default => new(Key.C, KeyModifiers.Control | KeyModifiers.Shift);

    public static ShortcutBinding DefaultFor(ShortcutAction action) => action switch
    {
        ShortcutAction.Pen => new(Key.D1, KeyModifiers.Control),
        ShortcutAction.Marker => new(Key.D2, KeyModifiers.Control),
        ShortcutAction.Highlighter => new(Key.D3, KeyModifiers.Control),
        ShortcutAction.Eraser => new(Key.D4, KeyModifiers.Control),
        ShortcutAction.Undo => new(Key.Z, KeyModifiers.Control),
        ShortcutAction.Clear => new(Key.Delete, KeyModifiers.Control),
        ShortcutAction.SaveSvg => new(Key.S, KeyModifiers.Control),
        ShortcutAction.Screenshot => Default,
        ShortcutAction.Settings => new(Key.S, KeyModifiers.Control | KeyModifiers.Alt),
        ShortcutAction.Close => new(Key.Q, KeyModifiers.Control | KeyModifiers.Shift),
        ShortcutAction.Red => new(Key.D1, KeyModifiers.Alt),
        ShortcutAction.Blue => new(Key.D2, KeyModifiers.Alt),
        ShortcutAction.Green => new(Key.D3, KeyModifiers.Alt),
        ShortcutAction.White => new(Key.D4, KeyModifiers.Alt),
        ShortcutAction.Black => new(Key.D5, KeyModifiers.Alt),
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    public static string ActionName(ShortcutAction action) => action switch
    {
        ShortcutAction.Pen => "Pen",
        ShortcutAction.Marker => "Marker",
        ShortcutAction.Highlighter => "Highlighter",
        ShortcutAction.Eraser => "Eraser",
        ShortcutAction.Undo => "Undo",
        ShortcutAction.Clear => "Clear drawing",
        ShortcutAction.SaveSvg => "Save drawing as SVG",
        ShortcutAction.Screenshot => "Screenshot",
        ShortcutAction.Settings => "Settings",
        ShortcutAction.Close => "Close whiteboard",
        ShortcutAction.Red => "Red ink",
        ShortcutAction.Blue => "Blue ink",
        ShortcutAction.Green => "Green ink",
        ShortcutAction.White => "White ink",
        ShortcutAction.Black => "Black ink",
        _ => action.ToString()
    };

    public override string ToString()
    {
        var parts = new List<string>(4);
        if (Modifiers.HasFlag(KeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(KeyModifiers.Meta)) parts.Add("Meta");
        parts.Add(Key.ToString());
        return string.Join('+', parts);
    }

    public string DisplayText
    {
        get
        {
            var parts = ToString().Split('+');
            parts[^1] = KeyName(Key);
            return string.Join('+', parts);
        }
    }

    public bool Matches(KeyEventArgs args) =>
        args.Key == Key && args.KeyModifiers == Modifiers;

    public static bool TryParse(string? value, out ShortcutBinding shortcut)
    {
        shortcut = Default;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var parts = value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2
            || !Enum.TryParse(parts[^1], true, out Key key)
            || !Enum.IsDefined(key)
            || key == Key.None)
            return false;

        var modifiers = KeyModifiers.None;
        for (var index = 0; index < parts.Length - 1; index++)
        {
            switch (parts[index].ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= KeyModifiers.Control;
                    break;
                case "alt":
                    modifiers |= KeyModifiers.Alt;
                    break;
                case "shift":
                    modifiers |= KeyModifiers.Shift;
                    break;
                case "meta":
                case "super":
                case "cmd":
                case "command":
                    modifiers |= KeyModifiers.Meta;
                    break;
                default:
                    return false;
            }
        }

        if (modifiers == KeyModifiers.None || key == Key.Escape || IsModifierKey(key))
            return false;

        shortcut = new ShortcutBinding(key, modifiers);
        return true;
    }

    public static string KeyName(Key key) => key switch
    {
        Key.D0 => "0",
        Key.D1 => "1",
        Key.D2 => "2",
        Key.D3 => "3",
        Key.D4 => "4",
        Key.D5 => "5",
        Key.D6 => "6",
        Key.D7 => "7",
        Key.D8 => "8",
        Key.D9 => "9",
        _ => key.ToString()
    };

    public static bool IsModifierKey(Key key)
    {
        var name = key.ToString();
        return name.Contains("Ctrl", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Control", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Shift", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Alt", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Meta", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Win", StringComparison.OrdinalIgnoreCase);
    }
}
