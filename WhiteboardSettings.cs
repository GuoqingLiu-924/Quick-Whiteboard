namespace QuickWhiteboard;

public sealed class WhiteboardSettings
{
    public int DefaultColorIndex { get; set; }
    public double PenWidth { get; set; } = 4;
    public double PressureSensitivity { get; set; } = 1;
    public double HighlighterOpacity { get; set; } = 0.18;
    public double EraserRadius { get; set; } = 15;
    public string ScreenshotShortcut { get; set; } = ShortcutBinding.DefaultText;
    public string PenShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Pen).ToString();
    public string MarkerShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Marker).ToString();
    public string HighlighterShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Highlighter).ToString();
    public string EraserShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Eraser).ToString();
    public string UndoShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Undo).ToString();
    public string ClearShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Clear).ToString();
    public string SaveSvgShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.SaveSvg).ToString();
    public string SettingsShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Settings).ToString();
    public string CloseShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Close).ToString();
    public string RedShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Red).ToString();
    public string BlueShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Blue).ToString();
    public string GreenShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Green).ToString();
    public string WhiteShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.White).ToString();
    public string BlackShortcut { get; set; } = ShortcutBinding.DefaultFor(ShortcutAction.Black).ToString();

    public WhiteboardSettings Copy() => new()
    {
        DefaultColorIndex = DefaultColorIndex,
        PenWidth = PenWidth,
        PressureSensitivity = PressureSensitivity,
        HighlighterOpacity = HighlighterOpacity,
        EraserRadius = EraserRadius,
        ScreenshotShortcut = ScreenshotShortcut,
        PenShortcut = PenShortcut,
        MarkerShortcut = MarkerShortcut,
        HighlighterShortcut = HighlighterShortcut,
        EraserShortcut = EraserShortcut,
        UndoShortcut = UndoShortcut,
        ClearShortcut = ClearShortcut,
        SaveSvgShortcut = SaveSvgShortcut,
        SettingsShortcut = SettingsShortcut,
        CloseShortcut = CloseShortcut,
        RedShortcut = RedShortcut,
        BlueShortcut = BlueShortcut,
        GreenShortcut = GreenShortcut,
        WhiteShortcut = WhiteShortcut,
        BlackShortcut = BlackShortcut
    };

    public string GetShortcut(ShortcutAction action) => action switch
    {
        ShortcutAction.Pen => PenShortcut,
        ShortcutAction.Marker => MarkerShortcut,
        ShortcutAction.Highlighter => HighlighterShortcut,
        ShortcutAction.Eraser => EraserShortcut,
        ShortcutAction.Screenshot => ScreenshotShortcut,
        ShortcutAction.Undo => UndoShortcut,
        ShortcutAction.Clear => ClearShortcut,
        ShortcutAction.SaveSvg => SaveSvgShortcut,
        ShortcutAction.Settings => SettingsShortcut,
        ShortcutAction.Close => CloseShortcut,
        ShortcutAction.Red => RedShortcut,
        ShortcutAction.Blue => BlueShortcut,
        ShortcutAction.Green => GreenShortcut,
        ShortcutAction.White => WhiteShortcut,
        ShortcutAction.Black => BlackShortcut,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    public void SetShortcut(ShortcutAction action, string value)
    {
        switch (action)
        {
            case ShortcutAction.Pen: PenShortcut = value; break;
            case ShortcutAction.Marker: MarkerShortcut = value; break;
            case ShortcutAction.Highlighter: HighlighterShortcut = value; break;
            case ShortcutAction.Eraser: EraserShortcut = value; break;
            case ShortcutAction.Screenshot: ScreenshotShortcut = value; break;
            case ShortcutAction.Undo: UndoShortcut = value; break;
            case ShortcutAction.Clear: ClearShortcut = value; break;
            case ShortcutAction.SaveSvg: SaveSvgShortcut = value; break;
            case ShortcutAction.Settings: SettingsShortcut = value; break;
            case ShortcutAction.Close: CloseShortcut = value; break;
            case ShortcutAction.Red: RedShortcut = value; break;
            case ShortcutAction.Blue: BlueShortcut = value; break;
            case ShortcutAction.Green: GreenShortcut = value; break;
            case ShortcutAction.White: WhiteShortcut = value; break;
            case ShortcutAction.Black: BlackShortcut = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }
}
