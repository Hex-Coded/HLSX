using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Xunit;
namespace Hlsx.Tests;
public sealed class HlsxSourceUsageIndexTests
{
    [Fact]
    public void Build_RuntimeMetrics_MatchesMaskResolver()
    {
        string[] corpus =
        [
            "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Metrics.Cpu.Usage; }",
            "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Metrics.Ram.Hog7 + Metrics.Gpu.Heat; }",
            "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Host.Size.x + Mouse.Position.x; }",
            "",
        ];
        foreach(string shader in corpus)
            Assert.Equal(HlsxRuntimeMetricMaskResolver.FromSource(shader), HlsxSourceUsageIndex.Build(shader).RuntimeMetrics);
    }
    [Fact]
    public void Build_NullOrWhitespace_ReturnsEmpty()
    {
        Assert.False(HlsxSourceUsageIndex.Build(null).HasAnyReferences);
        Assert.False(HlsxSourceUsageIndex.Build("   \n\t").HasAnyReferences);
        Assert.Empty(HlsxSourceUsageIndex.Build("").ReferencedGlobalIds);
    }
    [Fact]
    public void Build_CollectsCanonicalGlobalAndDrawReferences_InOnePass()
    {
        const string shader = @"
cbuffer ShaderParams : register(b0)
{
    float speed = 1.0;
    float timeHovered = 2.0;
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(Time + Host.Size.x + Mouse.Position.x + Widget.TimeHovered, Metrics.Cpu.Usage, timeHovered, 1.0);
}";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(shader);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.True(usage.ReferencesGlobal(GlobalParamId.HostSize));
        Assert.True(usage.ReferencesGlobal(GlobalParamId.Cpu));
        Assert.True(usage.ReferencesDraw(DrawParamId.MousePosition));
        Assert.True(usage.ReferencesDraw(DrawParamId.TimeHovered));
        Assert.Equal(HlsxRuntimeMetricMask.Cpu, usage.RuntimeMetrics);
        Assert.DoesNotContain("speed", usage.UsageSource);
        Assert.Contains("timeHovered", usage.UsageSource);
    }
}
