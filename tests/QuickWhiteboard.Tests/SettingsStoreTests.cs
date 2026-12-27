namespace QuickWhiteboard.Tests;

public sealed class SettingsStoreTests
{
    [Fact]
    public void MissingFileReturnsDefaults()
    {
        using var directory = new TemporaryDirectory();
        var store = new SettingsStore(Path.Combine(directory.Path, "settings.json"));

        var settings = store.Load();

        Assert.Equal(new WhiteboardSettings().PenWidth, settings.PenWidth);
        Assert.Equal(new WhiteboardSettings().DefaultColorIndex, settings.DefaultColorIndex);
    }

    [Fact]
    public void SaveCreatesDirectoryAndLoadReturnsNormalizedValues()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, "nested", "settings.json");
        var store = new SettingsStore(settingsPath);
        var settings = new WhiteboardSettings
        {
            DefaultColorIndex = 500,
            PenWidth = double.NaN,
            PressureSensitivity = 5,
            HighlighterOpacity = double.NaN,
            EraserRadius = 100,
            PenShortcut = "Ctrl+Alt+P",
            MarkerShortcut = "Ctrl+Alt+P"
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.True(File.Exists(settingsPath));
        Assert.Equal(4, loaded.DefaultColorIndex);
        Assert.Equal(4, loaded.PenWidth);
        Assert.Equal(2, loaded.PressureSensitivity);
        Assert.Equal(0.18, loaded.HighlighterOpacity);
        Assert.Equal(42, loaded.EraserRadius);
        Assert.Equal("Ctrl+Alt+P", loaded.PenShortcut);
        Assert.Equal(ShortcutBinding.DefaultFor(ShortcutAction.Marker).ToString(), loaded.MarkerShortcut);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(settingsPath)!, "*.tmp"));
    }

    [Fact]
    public void MalformedJsonFallsBackToDefaults()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        Directory.CreateDirectory(directory.Path);
        File.WriteAllText(settingsPath, "{ not valid json }");
        var store = new SettingsStore(settingsPath);

        var settings = store.Load();

        Assert.Equal(new WhiteboardSettings().PenWidth, settings.PenWidth);
        Assert.Equal(ShortcutBinding.DefaultFor(ShortcutAction.Pen).ToString(), settings.PenShortcut);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "QuickWhiteboard.Tests",
            Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
