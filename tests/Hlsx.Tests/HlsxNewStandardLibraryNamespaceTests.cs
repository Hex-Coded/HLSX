using System.Linq;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public class HlsxNewStandardLibraryNamespaceTests
{
    [Fact]
    public void Sdf_Rand_Noise_Symbols_RewriteAndInject()
    {
        const string shader = @"
float4 main(float4 p : SV_POSITION) : SV_TARGET
{
    float distanceValue = Shapes.RoundedBox(p.xy, float2(0.4, 0.2), 0.05);
    float noiseValue = Noise.Fbm(p.xy, 4, 2.0, 0.5);
    float2 randomValue = Rand.Hash2(p.xy);
    return float4(distanceValue, noiseValue, randomValue.x, 1.0);
}";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(shader);

        Assert.Contains("_Shapes_RoundedBox(p.xy", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_RoundedBox(float2 value, float2 halfSize, float radius)", rewritten, StringComparison.Ordinal);
        Assert.Contains("_Noise_Fbm(p.xy", rewritten, StringComparison.Ordinal);
        Assert.Contains("_Rand_Hash2(p.xy)", rewritten, StringComparison.Ordinal);
        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(rewritten));
    }

    [Fact]
    public void CrossNamespaceDependencies_AreInjected_InDefinitionOrder()
    {
        string rewritten = HlsxStandardLibraryTransform.Rewrite("float4 main() : SV_TARGET { return Noise.Fbm(float2(1, 1), 4, 2.0, 0.5) + Rand.Direction2(0.5).x; }");

        int tau = rewritten.IndexOf("static const float _Math_Tau", StringComparison.Ordinal);
        int pcg = rewritten.IndexOf("uint _Rand_Pcg(uint value)", StringComparison.Ordinal);
        int hash = rewritten.IndexOf("float _Rand_Hash(float seed)", StringComparison.Ordinal);
        int hash3 = rewritten.IndexOf("float3 _Rand_Hash3(float3 seed)", StringComparison.Ordinal);
        int direction2 = rewritten.IndexOf("float2 _Rand_Direction2(float seed)", StringComparison.Ordinal);
        int simplex = rewritten.IndexOf("float _Noise_Simplex(float2 value)", StringComparison.Ordinal);
        int fbm = rewritten.IndexOf("float _Noise_Fbm(float2 value)", StringComparison.Ordinal);

        Assert.True(tau >= 0, "Math.Tau dependency was not injected.");
        Assert.True(pcg >= 0, "Rand.Pcg dependency was not injected.");
        Assert.True(hash > pcg, "Rand.Hash must be defined after its Rand.Pcg dependency.");
        Assert.True(hash3 > pcg, "Rand.Hash3 must be defined after its Rand.Pcg dependency.");
        Assert.True(direction2 > hash && direction2 > tau, "Rand.Direction2 must follow Rand.Hash and Math.Tau.");
        Assert.True(simplex > hash && simplex > hash3 && simplex > tau, "Noise.Simplex must follow Rand.Hash, Rand.Hash3, and Math.Tau.");
        Assert.True(fbm > simplex, "Noise.Fbm must follow Noise.Simplex.");
    }

    [Fact]
    public void EngineValuePaths_WinOverStdlibResolution()
    {
        string rewritten = HlsxStandardLibraryTransform.Rewrite("float4 main() : SV_TARGET { return Rand.Hash(float2(Rand.Global, Time)) + sin(Time); }");

        Assert.Contains("_Rand_Hash(float2(Rand.Global, Time))", rewritten, StringComparison.Ordinal);
        Assert.Contains("Rand.Global", rewritten, StringComparison.Ordinal);
        Assert.Contains("sin(Time)", rewritten, StringComparison.Ordinal);
        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(rewritten));
    }

    [Fact]
    public void UnknownSymbol_UnderKnownNamespace_StillThrows()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => HlsxStandardLibraryTransform.Rewrite("float x = Rand.Bogus(1.0);"));

        Assert.Contains("Unknown HLSX standard-library symbol", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Rand.Bogus", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Analyze_MetricPaths_SetRuntimeMetricMask_AndInjectStorageParams()
    {
        const string shader = @"
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float cpu = Metrics.Cpu.Usage;
    float battery = Metrics . Battery . Level;
    return float4(cpu, battery, 0, 1);
}";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);

        Assert.Equal(HlsxRuntimeMetricMask.Cpu | HlsxRuntimeMetricMask.Battery, doc.Features.RuntimeMetrics);
        Assert.True(doc.Features.RequiresRuntimeMetrics);
        Assert.Contains(doc.Parameters, parameter => parameter.Name == "_cpu" && parameter.Role == ShaderParamRole.Global);
        Assert.Contains(doc.Parameters, parameter => parameter.Name == "_battery" && parameter.Role == ShaderParamRole.Global);
    }

    [Fact]
    public void EngineGroupPath_DerivesSectionsFromShaderPaths()
    {
        Assert.Equal("Rand", HlsxEngineValuePaths.GetGroupPath("_randomG"));
        Assert.Equal("Rand", HlsxEngineValuePaths.GetGroupPath("_randomW"));
        Assert.Equal("Rand", HlsxEngineValuePaths.GetGroupPath("Rand.Global"));
        Assert.Equal("Time", HlsxEngineValuePaths.GetGroupPath("_time"));
        Assert.Equal("Metrics.Cpu", HlsxEngineValuePaths.GetGroupPath("_cpu"));
        Assert.Null(HlsxEngineValuePaths.GetGroupPath("Size"));
        Assert.Null(HlsxEngineValuePaths.GetGroupPath("_Size"));
        Assert.Null(HlsxEngineValuePaths.GetGroupPath("mouse"));
        Assert.Null(HlsxEngineValuePaths.GetGroupPath("speed"));
    }

    [Fact]
    public void StorageName_ResolvesUnderscoredBackingNamesById()
    {
        Assert.Equal("_time", ShaderGlobalParamRegistry.StorageName(GlobalParamId.Time));
        Assert.Equal("_randomG", ShaderGlobalParamRegistry.StorageName(GlobalParamId.RandomG));
        Assert.Equal("_hostSize", ShaderGlobalParamRegistry.StorageName(GlobalParamId.HostSize));
        Assert.Equal("_Size", ShaderDrawParamRegistry.StorageName(DrawParamId.Resolution));
        Assert.Equal("_randomW", ShaderDrawParamRegistry.StorageName(DrawParamId.RandomW));
        Assert.True(ShaderDrawParamRegistry.Layout.OffsetOf(ShaderDrawParamRegistry.StorageName(DrawParamId.Resolution)) >= 0);
    }

    [Fact]
    public void ConstantSymbols_ExposeTheirLiteralValueText()
    {
        HlsxStandardLibrarySymbol pi = HlsxStandardLibraryRegistry.ByPath["Math.Pi"];
        HlsxStandardLibrarySymbol tau = HlsxStandardLibraryRegistry.ByPath["Math.Tau"];
        HlsxStandardLibrarySymbol function = HlsxStandardLibraryRegistry.ByPath["Rand.Hash"];

        Assert.Equal(HlsxStandardLibrarySymbolKind.Constant, pi.Kind);
        Assert.Equal(HlsxStandardLibrarySymbolKind.Constant, tau.Kind);
        Assert.StartsWith("3.14159265", pi.ConstantValueText);
        Assert.StartsWith("6.28318", tau.ConstantValueText);

        Assert.Equal(HlsxStandardLibrarySymbolKind.Function, function.Kind);
        Assert.Equal("", function.ConstantValueText);
    }

    [Fact]
    public void NamespaceAndEngineValuePaths_NeverCollide()
    {
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
            Assert.False(HlsxEngineValuePaths.IsEngineValuePath(symbol.Path), symbol.Path);
    }
}
