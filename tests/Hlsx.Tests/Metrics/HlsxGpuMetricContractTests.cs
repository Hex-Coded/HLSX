using Hlsx.Language.AutoParams;
using Hlsx.Language.ShaderLanguage;
using Xunit;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Tests.Metrics;

public sealed class HlsxGpuMetricContractTests
{
    [Theory]
    [InlineData("Metrics.Gpu.Available", C.Types.UInt, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Usage", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Self", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Graphics", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Compute", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Copy", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.VideoDecode", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.VideoEncode", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.VideoProcessing", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.HeatAvailable", C.Types.UInt, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Heat", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Power", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.PowerWatts", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Fan", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.FanRpm", C.Types.Float, HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Vram.Available", C.Types.UInt, HlsxRuntimeMetricMask.Vram)]
    [InlineData("Metrics.Vram.Usage", C.Types.Float, HlsxRuntimeMetricMask.Vram)]
    [InlineData("Metrics.Vram.Self", C.Types.Float, HlsxRuntimeMetricMask.Vram)]
    [InlineData("Metrics.Vram.Shared", C.Types.Float, HlsxRuntimeMetricMask.Vram)]
    [InlineData("Metrics.Vram.SelfShared", C.Types.Float, HlsxRuntimeMetricMask.Vram)]
    public void Registry_MapsScalarGpuAndVramPaths(string path, string expectedType, HlsxRuntimeMetricMask expectedMask)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec spec));
        Assert.Equal(expectedType, spec.HlslType);
        Assert.Equal(expectedMask, spec.RuntimeMetricMask);
    }

    [Theory]
    [InlineData("Metrics.Gpu.Hog0.Usage")]
    [InlineData("Metrics.Gpu.Hog0.ID")]
    [InlineData("Metrics.Vram.Hog15.Usage")]
    [InlineData("Metrics.Vram.Hog15.ID")]
    public void NumberedHogLeaves_AreNotScalarGlobals(string path)
    {
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out _));
    }
}
