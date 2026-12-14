using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxUsageAwareRewriteTests
{
    [Fact]
    public void Analyzer_PublishesCanonicalUsageIndex()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = Mouse . UV;
    return float4(Time.xxx + uv.x, 1.0);
}
""";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);

        Assert.True(document.Usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.True(document.Usage.ReferencesDraw(DrawParamId.MouseUV));
        Assert.True(document.Usage.RequiresContinuousRendering);
    }

    [Fact]
    public void Build_IgnoresCommentsPreprocessorAndCBufferDeclarations_WhilePreservingExecutableWhitespacePaths()
    {
        const string source = """
#define FUTURE_TIME Time
// Mouse.UV should not count here.
cbuffer ShaderParams : register(b0)
{
    float Aspect;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = Mouse . UV;
    return float4(uv, 0.0, 1.0);
}
""";

        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);

        Assert.False(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.False(usage.ReferencesDraw(DrawParamId.Aspect));
        Assert.True(usage.ReferencesDraw(DrawParamId.MouseUV));
    }

    [Fact]
    public void UsageAwareRewrite_PreservesCommentsAndRewritesOnlyExecutableReferences()
    {
        const string source = """
// Time and Mouse.UV remain documentation here.
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = Mouse . UV;
    return float4(Time.xxx + uv.x, 1.0);
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);

        string rewritten = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source, usage);

        Assert.Contains("// Time and Mouse.UV remain documentation here.", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Mouse . UV", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Time.xxx", rewritten, StringComparison.Ordinal);
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.Time, out GlobalParamSpec time));
        Assert.True(ShaderDrawParamRegistry.TryGetSpec(DrawParamId.MouseUV, out DrawParamSpec mouseUv));
        Assert.Contains(time.Name + ".xxx", rewritten, StringComparison.Ordinal);
        Assert.Contains(mouseUv.Name, rewritten, StringComparison.Ordinal);
    }


    [Fact]
    public void UsageAwareRewrite_MatchesBroadRewriteForValidShaderSource()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / Size;
    float2 mouse = Mouse . UV;
    float pulse = Time.xxx.x;
    return float4(uv + mouse, pulse, 1.0);
}
""";

        string broad = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        string optimized = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source, usage);

        Assert.Equal(broad, optimized);
    }

    [Fact]
    public void UsageAwareBackendOverload_MatchesDefaultBackendOutput()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / Size;
    float pulse = sin(Time * 2.0);
    return float4(uv, pulse, 1.0);
}
""";

        HlsxBackendSource baseline = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        HlsxBackendSource optimized = HlsxBackendSourceTransform.ForFlatStorageBackend(source, usage);

        Assert.Equal(baseline.Source, optimized.Source);
        Assert.Equal(baseline.RequiredMetricMask, optimized.RequiredMetricMask);
        Assert.Equal(baseline.RequiresContinuousRendering, optimized.RequiresContinuousRendering);
        Assert.Equal(baseline.RequiresAudioRuntime, optimized.RequiresAudioRuntime);
        Assert.Equal(
            baseline.Usage.ReferencedGlobalIds.OrderBy(id => id),
            optimized.Usage.ReferencedGlobalIds.OrderBy(id => id));
        Assert.Equal(
            baseline.Usage.ReferencedDrawIds.OrderBy(id => id),
            optimized.Usage.ReferencedDrawIds.OrderBy(id => id));
    }
}
