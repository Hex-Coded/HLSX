using System.Numerics;
using Hlsx.Language.AutoParams;
using Xunit;
namespace Hlsx.Language.Tests.AutoParams;
public sealed class HlsxFrameGlobalSnapshotTests
{
    [Fact]
    public void ApplyTo_WritesScalarFrameGlobals()
    {
        HlsxFrameGlobalSnapshot snapshot = new() { Time = 12.5f, Dt = 0.016f, Frame = 99u, Fps = 60f, RandomG = 0.42f };
        HlsxGlobalValueSet values = new();
        snapshot.ApplyTo(values);
        AssertFloat(values, HlsxGlobalKeys.Time, 12.5f);
        AssertFloat(values, HlsxGlobalKeys.Dt, 0.016f);
        AssertUInt(values, HlsxGlobalKeys.Frame, 99u);
        AssertFloat(values, HlsxGlobalKeys.Fps, 60f);
        AssertFloat(values, HlsxGlobalKeys.RandomG, 0.42f);
    }
    [Fact]
    public void ApplyTo_WritesHostGeometry()
    {
        HlsxFrameGlobalSnapshot snapshot = new() { HostPosition = new Vector2(120, 80), HostSize = new Vector2(1920, 1080), MonitorSize = new Vector2(1920, 1080) };
        HlsxGlobalValueSet values = new();
        snapshot.ApplyTo(values);
        AssertVector2(values, HlsxGlobalKeys.HostPosition, new Vector2(120, 80));
        AssertVector2(values, HlsxGlobalKeys.HostSize, new Vector2(1920, 1080));
        AssertFloat(values, HlsxGlobalKeys.HostAspect, 1920f / 1080f, 0.0001f);
        AssertVector2(values, HlsxGlobalKeys.HostPixelSize, new Vector2(1f / 1920f, 1f / 1080f), 0.000001f);
    }
    [Fact]
    public void ApplyTo_WritesMonitorGeometry()
    {
        HlsxFrameGlobalSnapshot snapshot = new() { HostSize = new Vector2(800, 600), MonitorPosition = new Vector2(-1920, 0), MonitorSize = new Vector2(1920, 1080) };
        HlsxGlobalValueSet values = new();
        snapshot.ApplyTo(values);
        AssertVector2(values, HlsxGlobalKeys.MonitorPosition, new Vector2(-1920, 0));
        AssertVector2(values, HlsxGlobalKeys.MonitorSize, new Vector2(1920, 1080));
        AssertFloat(values, HlsxGlobalKeys.MonitorAspect, 1920f / 1080f, 0.0001f);
        AssertVector2(values, HlsxGlobalKeys.MonitorPixelSize, new Vector2(1f / 1920f, 1f / 1080f), 0.000001f);
    }
    [Fact]
    public void ApplyTo_DerivesHostAndMonitorMouseSpaces()
    {
        HlsxFrameGlobalSnapshot snapshot = new()
        {
            HostPosition = new Vector2(1000, 500),
            HostSize = new Vector2(400, 200),
            MonitorPosition = new Vector2(900, 400),
            MonitorSize = new Vector2(800, 400),
            MouseHostPosition = new Vector2(100, 50)
        };
        HlsxGlobalValueSet values = new();
        snapshot.ApplyTo(values);
        AssertVector2(values, HlsxGlobalKeys.MouseHostPosition, new Vector2(100, 50));
        AssertVector2(values, HlsxGlobalKeys.MouseHostUV, new Vector2(0.25f, 0.25f));
        AssertVector2(values, HlsxGlobalKeys.MouseMonitorPosition, new Vector2(200, 150));
        AssertVector2(values, HlsxGlobalKeys.MouseMonitorUV, new Vector2(0.25f, 0.375f));
    }
    [Fact]
    public void ApplyTo_FallsBackToHostSizeWhenMonitorSizeIsInvalid()
    {
        HlsxFrameGlobalSnapshot snapshot = new()
        {
            HostPosition = new Vector2(10, 20),
            HostSize = new Vector2(400, 200),
            MonitorPosition = Vector2.Zero,
            MonitorSize = Vector2.Zero,
            MouseHostPosition = new Vector2(190, 80)
        };
        HlsxGlobalValueSet values = new();
        snapshot.ApplyTo(values);
        AssertVector2(values, HlsxGlobalKeys.MonitorSize, new Vector2(400, 200));
        AssertVector2(values, HlsxGlobalKeys.MouseMonitorPosition, new Vector2(200, 100));
        AssertVector2(values, HlsxGlobalKeys.MouseMonitorUV, new Vector2(0.5f, 0.5f));
    }
    [Fact]
    public void ApplyTo_UsesZeroDerivedValuesWhenSizesAreInvalid()
    {
        HlsxFrameGlobalSnapshot snapshot = new() { HostSize = Vector2.Zero, MonitorSize = Vector2.Zero, MouseHostPosition = new Vector2(50, 25) };
        HlsxGlobalValueSet values = new();
        snapshot.ApplyTo(values);
        AssertFloat(values, HlsxGlobalKeys.HostAspect, 0f);
        AssertVector2(values, HlsxGlobalKeys.HostPixelSize, Vector2.Zero);
        AssertVector2(values, HlsxGlobalKeys.MouseHostUV, Vector2.Zero);
        AssertFloat(values, HlsxGlobalKeys.MonitorAspect, 0f);
        AssertVector2(values, HlsxGlobalKeys.MonitorPixelSize, Vector2.Zero);
        AssertVector2(values, HlsxGlobalKeys.MouseMonitorUV, Vector2.Zero);
    }
    [Fact]
    public void Create_BuildsSnapshotFromCanonicalSpaces()
    {
        HlsxFrameGlobalSnapshot snapshot = HlsxFrameGlobalSnapshot.Create(1f, 0.1f, 2u, 10f, new Vector2(10, 20), new Vector2(800, 600), new Vector2(-1920, 0), new Vector2(1920, 1080), new Vector2(100, 200), 0.7f);
        HlsxGlobalValueSet values = new();
        snapshot.ApplyTo(values);
        AssertFloat(values, HlsxGlobalKeys.Time, 1f);
        AssertVector2(values, HlsxGlobalKeys.HostPosition, new Vector2(10, 20));
        AssertVector2(values, HlsxGlobalKeys.HostSize, new Vector2(800, 600));
        AssertVector2(values, HlsxGlobalKeys.MonitorPosition, new Vector2(-1920, 0));
        AssertVector2(values, HlsxGlobalKeys.MonitorSize, new Vector2(1920, 1080));
        AssertVector2(values, HlsxGlobalKeys.MouseHostPosition, new Vector2(100, 200));
        AssertFloat(values, HlsxGlobalKeys.RandomG, 0.7f);
    }
    static void AssertUInt(HlsxGlobalValueSet values, HlsxGlobalKey<uint> key, uint expected)
    {
        Assert.True(values.TryGet(key, out uint actual), $"Missing uint '{key.StorageName}'.");
        Assert.Equal(expected, actual);
    }
    static void AssertFloat(HlsxGlobalValueSet values, HlsxGlobalKey<float> key, float expected, float tolerance = 0f)
    {
        Assert.True(values.TryGet(key, out float actual), $"Missing float '{key.StorageName}'.");
        if(tolerance <= 0f)
            Assert.Equal(expected, actual);
        else
            Assert.InRange(actual, expected - tolerance, expected + tolerance);
    }
    static void AssertVector2(HlsxGlobalValueSet values, HlsxGlobalKey<Vector2> key, Vector2 expected, float tolerance = 0f)
    {
        Assert.True(values.TryGet(key, out Vector2 actual), $"Missing float2 '{key.StorageName}'.");
        if(tolerance <= 0f)
        {
            Assert.Equal(expected, actual);
            return;
        }
        Assert.InRange(actual.X, expected.X - tolerance, expected.X + tolerance);
        Assert.InRange(actual.Y, expected.Y - tolerance, expected.Y + tolerance);
    }
}