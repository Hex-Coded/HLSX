using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxProcessHogPathRewriterTests
{
    [Fact]
    public void RewriteGlobalsToStorageNames_RewritesCollectionSummary()
    {
        const string source = "uint count = Metrics.Cpu.Hogs.Count; float total = Metrics.Cpu.Hogs.TotalUsage; float other = Metrics.Cpu.Hogs.OtherUsage;";
        string result = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);
        Assert.Equal("uint count = _cpuHogCount; float total = _cpuHogTotalUsage; float other = _cpuHogOtherUsage;", result);
    }

    [Theory]
    [InlineData("Metrics.Cpu.Hog0.Usage")]
    [InlineData("Metrics.Ram.Hog15.ID")]
    [InlineData("Metrics.Gpu.Hog0.Usage")]
    [InlineData("Metrics.Vram.Hog15.ID")]
    public void RewriteGlobalsToStorageNames_DoesNotSupportNumberedHogPaths(string path)
    {
        string source = "float x = " + path + ";";
        Assert.Equal(source, HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source));
    }
}
