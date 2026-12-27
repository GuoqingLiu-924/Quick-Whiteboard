using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace QuickWhiteboard;

public sealed class App : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // The overlay is the app. There is no launcher window to visit first.
            var settingsStore = new SettingsStore();
            desktop.MainWindow = new OverlayWindow(settingsStore.Load(), settingsStore);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
