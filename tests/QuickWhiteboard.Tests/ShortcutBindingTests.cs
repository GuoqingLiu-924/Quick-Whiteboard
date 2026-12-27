using Avalonia.Input;

namespace QuickWhiteboard.Tests;

public sealed class ShortcutBindingTests
{
    [Theory]
    [MemberData(nameof(DefaultShortcuts))]
    public void DefaultShortcutRoundTrips(ShortcutAction action)
    {
        var expected = ShortcutBinding.DefaultFor(action);

        Assert.True(ShortcutBinding.TryParse(expected.ToString(), out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("C")]
    [InlineData("Ctrl+Escape")]
    [InlineData("Ctrl+Shift")]
    [InlineData("Ctrl+999999")]
    [InlineData("Hyper+C")]
    public void InvalidShortcutTextIsRejected(string? text)
    {
        Assert.False(ShortcutBinding.TryParse(text, out _));
    }

    [Fact]
    public void DisplayTextUsesReadableNumberKeys()
    {
        var shortcut = new ShortcutBinding(Key.D3, KeyModifiers.Control | KeyModifiers.Shift);

        Assert.Equal("Ctrl+Shift+3", shortcut.DisplayText);
    }

    public static IEnumerable<object[]> DefaultShortcuts() =>
        Enum.GetValues<ShortcutAction>().Select(action => new object[] { action });
}
