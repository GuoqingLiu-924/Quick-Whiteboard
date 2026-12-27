using System.Diagnostics;
using System.Text.Json;

namespace QuickWhiteboard;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _settingsPath;

    public SettingsStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "QuickWhiteboard",
            "settings.json"))
    {
    }

    internal SettingsStore(string settingsPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);
        _settingsPath = Path.GetFullPath(settingsPath);
    }

    public WhiteboardSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
                return new WhiteboardSettings();

            var settings = JsonSerializer.Deserialize<WhiteboardSettings>(File.ReadAllText(_settingsPath));
            if (settings is null)
                return new WhiteboardSettings();

            Normalize(settings);
            return settings;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning(
                "Could not load Quick Whiteboard settings from '{0}'. Defaults are in use. {1}",
                _settingsPath,
                exception);
            return new WhiteboardSettings();
        }
    }

    public void Save(WhiteboardSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Normalize(settings);
        var directory = Path.GetDirectoryName(_settingsPath)
            ?? throw new InvalidOperationException("Could not locate the settings folder.");
        Directory.CreateDirectory(directory);

        var temporaryPath = $"{_settingsPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            // Keep the temporary file beside the destination so the replacement stays on one volume.
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporaryPath, _settingsPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static void Normalize(WhiteboardSettings settings)
    {
        settings.DefaultColorIndex = Math.Clamp(settings.DefaultColorIndex, 0, DrawingSurface.Palette.Count - 1);
        settings.PenWidth = double.IsFinite(settings.PenWidth)
            ? Math.Clamp(settings.PenWidth, 2, 20)
            : 4;
        settings.PressureSensitivity = double.IsFinite(settings.PressureSensitivity)
            ? Math.Clamp(settings.PressureSensitivity, 0, 2)
            : 1;
        settings.HighlighterOpacity = double.IsFinite(settings.HighlighterOpacity)
            ? Math.Clamp(settings.HighlighterOpacity, 0.08, 0.45)
            : 0.18;
        settings.EraserRadius = double.IsFinite(settings.EraserRadius)
            ? Math.Clamp(settings.EraserRadius, 6, 42)
            : 15;
        var actions = Enum.GetValues<ShortcutAction>();
        var normalized = actions.ToDictionary(action => action, ShortcutBinding.DefaultFor);
        foreach (var action in actions)
        {
            if (!ShortcutBinding.TryParse(settings.GetShortcut(action), out var shortcut)
                || normalized.Any(pair => pair.Key != action && pair.Value == shortcut))
                continue;

            normalized[action] = shortcut;
        }

        foreach (var (action, shortcut) in normalized)
            settings.SetShortcut(action, shortcut.ToString());
    }
}
