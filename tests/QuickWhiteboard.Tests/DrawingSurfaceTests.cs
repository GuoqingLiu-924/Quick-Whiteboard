namespace QuickWhiteboard.Tests;

public sealed class DrawingSurfaceTests
{
    [Fact]
    public void MouseInputUsesConstantWidth()
    {
        Assert.Equal(5, DrawingSurface.PressureWidth(5, 0.1f, hasPressure: false, sensitivity: 1));
    }

    [Fact]
    public void NeutralPressurePreservesBaseWidth()
    {
        Assert.Equal(5, DrawingSurface.PressureWidth(5, 0.5f, hasPressure: true, sensitivity: 1));
    }

    [Fact]
    public void HigherPressureIncreasesWidthWithinTheSupportedRange()
    {
        var width = DrawingSurface.PressureWidth(5, 1, hasPressure: true, sensitivity: 1);

        Assert.Equal(8.75, width, precision: 5);
    }

    [Fact]
    public void PressureSensitivityIsClamped()
    {
        var width = DrawingSurface.PressureWidth(5, 1, hasPressure: true, sensitivity: 2);

        Assert.Equal(9.25, width, precision: 5);
    }
}
