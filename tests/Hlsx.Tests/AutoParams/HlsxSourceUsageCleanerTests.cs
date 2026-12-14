using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxSourceUsageCleanerTests
{
    [Fact]
    public void RemoveComments_RemovesLineAndBlockComments()
    {
        string source = """
float a = 1; // Metrics.Cpu.Usage
/* Metrics.Ram.Usage */
float b = 2;
""";

        string result = HlsxSourceUsageCleaner.RemoveComments(source);

        Assert.Contains("float a = 1;", result);
        Assert.Contains("float b = 2;", result);
        Assert.DoesNotContain("Metrics.Cpu.Usage", result);
        Assert.DoesNotContain("Metrics.Ram.Usage", result);
    }

    [Fact]
    public void RemoveDeclarations_RemovesTexturesSamplersAndCbuffers()
    {
        string source = """
Texture2D tex : register(t0); // [Media("Tex")]
SamplerState samp : register(s0);

cbuffer Params : register(b0)
{
    float amount = 1.0;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return tex.Sample(samp, pos.xy) * amount;
}
""";

        string result = HlsxSourceUsageCleaner.RemoveDeclarations(source);

        Assert.DoesNotContain("Texture2D tex", result);
        Assert.DoesNotContain("SamplerState samp", result);
        Assert.DoesNotContain("cbuffer Params", result);
        Assert.Contains("float4 main", result);
        Assert.Contains("tex.Sample", result);
        Assert.Contains("amount", result);
    }

    [Fact]
    public void RemoveNonUsageSource_RemovesCommentsAndDeclarationsButKeepsBody()
    {
        string source = """
// Metrics.Cpu.Usage
Texture2D tex : register(t0);
SamplerState samp : register(s0);

cbuffer Params : register(b0)
{
    float fake = Metrics.Ram.Usage;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float real = Metrics.Gpu.Usage;
    return float4(real.xxx, 1.0);
}
""";

        string result = HlsxSourceUsageCleaner.RemoveNonUsageSource(source);

        Assert.DoesNotContain("Metrics.Cpu.Usage", result);
        Assert.DoesNotContain("Metrics.Ram.Usage", result);
        Assert.Contains("Metrics.Gpu.Usage", result);
        Assert.DoesNotContain("Texture2D tex", result);
        Assert.DoesNotContain("SamplerState samp", result);
        Assert.DoesNotContain("cbuffer Params", result);
    }
}