using System.Text.RegularExpressions;
using Hlsx.Language.StandardLibrary;
using Xunit;
namespace Hlsx.Tests;
public sealed class HlsxNoiseSdfLibraryTests
{
    static readonly string[] ExpectedNoisePaths =
    [
        "Noise.Value",
        "Noise.Perlin",
        "Noise.Simplex",
        "Noise.Fbm",
        "Noise.Turbulence",
        "Noise.Ridged",
        "Noise.DomainWarp",
        "Noise.Worley",
        "Noise.WorleyInfo",
        "Noise.Curl"
    ];
    static readonly string[] ExpectedShapesPaths =
    [
        "Shapes.Circle",
        "Shapes.Ellipse",
        "Shapes.Box",
        "Shapes.RoundedBox",
        "Shapes.Segment",
        "Shapes.Capsule",
        "Shapes.Hexagon",
        "Shapes.Triangle",
        "Shapes.EquilateralTriangle",
        "Shapes.Heart",
        "Shapes.Star",
        "Shapes.RegularPolygon",
        "Shapes.Arc",
        "Shapes.Sector",
        "Shapes.Union",
        "Shapes.Intersection",
        "Shapes.Subtract",
        "Shapes.SmoothUnion",
        "Shapes.SmoothIntersection",
        "Shapes.SmoothSubtract",
        "Shapes.Round",
        "Shapes.Onion"
    ];
    [Fact]
    public void NoiseRegistry_ContainsExpandedFinalSurface()
    {
        string[] actual = HlsxStandardLibraryRegistry.All.Where(x => x.NamespaceName == "Noise").Select(x => x.Path).ToArray();
        Assert.Equal(ExpectedNoisePaths, actual);
    }
    [Fact]
    public void NoiseRegistry_RemovesDimensionalSuffixAliases()
    {
        string[] removed =
        [
            "Noise.Value21",
            "Noise.Perlin21",
            "Noise.Simplex21",
            "Noise.Simplex31",
            "Noise.DomainWarp21",
            "Noise.Worley21"
        ];

        for(int i = 0; i < removed.Length; i++)
            Assert.False(HlsxStandardLibraryRegistry.ByPath.ContainsKey(removed[i]), "Retired Noise alias is still registered: " + removed[i]);
    }

    [Fact]
    public void ShapesRegistry_ContainsPrimitivesAndCompositionOperations()
    {
        string[] actual = HlsxStandardLibraryRegistry.All.Where(x => x.NamespaceName == "Shapes").Select(x => x.Path).ToArray();
        Assert.Equal(ExpectedShapesPaths, actual);
        Assert.DoesNotContain(actual, x => x.Contains("Fill", StringComparison.Ordinal) || x.Contains("Stroke", StringComparison.Ordinal));
    }
    [Fact]
    public void FractalFamilies_GroupTwoAndThreeDimensionalOverloads()
    {
        Assert.Equal(4, HlsxStandardLibraryRegistry.ByPath["Noise.Fbm"].Signatures.Count);
        Assert.Equal(4, HlsxStandardLibraryRegistry.ByPath["Noise.Turbulence"].Signatures.Count);
        Assert.Equal(4, HlsxStandardLibraryRegistry.ByPath["Noise.Ridged"].Signatures.Count);
        Assert.Equal(2, HlsxStandardLibraryRegistry.ByPath["Noise.Simplex"].Signatures.Count);
        Assert.Equal(2, HlsxStandardLibraryRegistry.ByPath["Noise.DomainWarp"].Signatures.Count);
        Assert.Equal(2, HlsxStandardLibraryRegistry.ByPath["Noise.Curl"].Signatures.Count);
    }
    [Fact]
    public void NoiseOptionalOverloads_AppendConfigurationParameters()
    {
        Assert.Equal(
            new[]
            {
                "float Noise.Fbm(float2 value)",
                "float Noise.Fbm(float3 value)",
                "float Noise.Fbm(float2 value, int octaves, float lacunarity, float gain)",
                "float Noise.Fbm(float3 value, int octaves, float lacunarity, float gain)"
            },
            HlsxStandardLibraryRegistry.ByPath["Noise.Fbm"].Signatures);

        Assert.Equal(
            new[]
            {
                "float Noise.Turbulence(float2 value)",
                "float Noise.Turbulence(float3 value)",
                "float Noise.Turbulence(float2 value, int octaves, float lacunarity, float gain)",
                "float Noise.Turbulence(float3 value, int octaves, float lacunarity, float gain)"
            },
            HlsxStandardLibraryRegistry.ByPath["Noise.Turbulence"].Signatures);

        Assert.Equal(
            new[]
            {
                "float Noise.Ridged(float2 value)",
                "float Noise.Ridged(float3 value)",
                "float Noise.Ridged(float2 value, int octaves, float lacunarity, float gain)",
                "float Noise.Ridged(float3 value, int octaves, float lacunarity, float gain)"
            },
            HlsxStandardLibraryRegistry.ByPath["Noise.Ridged"].Signatures);

        Assert.Equal(
            new[]
            {
                "float2 Noise.DomainWarp(float2 value, float strength)",
                "float2 Noise.DomainWarp(float2 value, float strength, int octaves)"
            },
            HlsxStandardLibraryRegistry.ByPath["Noise.DomainWarp"].Signatures);
    }

    [Fact]
    public void DefaultFbm_IsFixedFiveOctavesAndConfigurableFbmIsCappedAtEight()
    {
        string hlsl = HlsxStandardLibraryRegistry.ByPath["Noise.Fbm"].Hlsl;
        Assert.Contains("octave < 5", hlsl, StringComparison.Ordinal);
        Assert.Contains("clamp(octaves, 1, 8)", hlsl, StringComparison.Ordinal);
        Assert.Contains("_Noise_FbmAdvance2", hlsl, StringComparison.Ordinal);
        Assert.Contains("_Noise_FbmAdvance3", hlsl, StringComparison.Ordinal);
    }
    [Fact]
    public void DomainWarp_InjectsFbmAndSimplexDependencies()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / Size;
    float2 warped = Noise.DomainWarp(uv * 4.0, 0.7);
    return float4(Noise.Fbm(warped).xxx, 1.0);
}
""";
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.Contains("float2 _Noise_DomainWarp", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Noise_Fbm(float2 value)", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Noise_Simplex(float2 value)", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Noise.DomainWarp", rewritten, StringComparison.Ordinal);
    }
    [Fact]
    public void CapsuleAndEquilateralTriangle_InjectPrimitiveDependencies()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 value = pos.xy / Size - 0.5;
    float capsule = Shapes.Capsule(value, float2(-0.2, 0.0), float2(0.2, 0.0), 0.05);
    float triangle = Shapes.EquilateralTriangle(value, 0.3);
    return float4(capsule.xxx + triangle.xxx, 1.0);
}
""";
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.Contains("float _Shapes_Segment", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Capsule", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Triangle", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_EquilateralTriangle", rewritten, StringComparison.Ordinal);
    }
    [Fact]
    public void AddedShapesPrimitives_RewriteAndInjectDependencies()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 value = pos.xy / Size - 0.5;
    float ellipse = Shapes.Ellipse(value, float2(0.35, 0.2));
    float heart = Shapes.Heart(value, 0.3);
    float star = Shapes.Star(value, 0.35, 0.16, 5);
    float polygon = Shapes.RegularPolygon(value, 0.35, 7u);
    float arc = Shapes.Arc(value, 0.3, -Math.HalfPi, Math.Pi);
    float sector = Shapes.Sector(value, 0.4, -0.5, 1.0);
    return float4((ellipse + heart + star + polygon + arc + sector).xxx, 1.0);
}
""";
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.Contains("float _Shapes_Ellipse", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Heart", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Star", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_RegularPolygon", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Arc", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Sector", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Circle", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Triangle", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Shapes.Heart", rewritten, StringComparison.Ordinal);
    }
    [Fact]
    public void NoiseAndShapesOperations_RewriteToCanonicalNativeSymbols()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 value = pos.xy / Size - 0.5;
    float a = Shapes.Circle(value, 0.3);
    float b = Shapes.Box(value, float2(0.2, 0.2));
    float combined = Shapes.SmoothSubtract(Shapes.SmoothUnion(a, b, 0.04), Shapes.Onion(a, 0.02), 0.01);
    WorleyResult cells = Noise.WorleyInfo(value * 8.0);
    float2 flow = Noise.Curl(value * 3.0);
    return float4(combined, cells.Edge, length(flow), 1.0);
}
""";
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);
        Assert.Contains("float _Shapes_SmoothUnion", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_SmoothSubtract", rewritten, StringComparison.Ordinal);
        Assert.Contains("float _Shapes_Onion", rewritten, StringComparison.Ordinal);
        Assert.Contains("WorleyResult _Noise_WorleyInfo", rewritten, StringComparison.Ordinal);
        Assert.Contains("float2 _Noise_Curl", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Shapes.SmoothUnion", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Noise.WorleyInfo", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void NoiseAndShapesDocumentation_ContainsRangesWarningsAndExamples()
    {
        string[] paths = ExpectedNoisePaths.Concat(ExpectedShapesPaths).ToArray();
        for(int i = 0; i < paths.Length; i++)
        {
            HlsxStandardLibrarySymbol symbol = HlsxStandardLibraryRegistry.ByPath[paths[i]];
            Assert.True(symbol.Documentation.HasSummary, paths[i]);
            Assert.True(symbol.Documentation.HasQuirks, paths[i]);
            Assert.True(symbol.Documentation.HasExample, paths[i]);
        }
    }
    [Fact]
    public void EmittedHlslAndSignatures_AvoidReservedIdentifiers()
    {
        Regex reservedIdentifier = new(@"\b(point|line|linear)\b", RegexOptions.CultureInvariant);
        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All.Where(x => x.NamespaceName is "Noise" or "Shapes"))
        {
            for(int i = 0; i < symbol.Signatures.Count; i++)
                Assert.False(reservedIdentifier.IsMatch(symbol.Signatures[i]), "Reserved HLSL identifier in signature: " + symbol.Signatures[i]);
            Assert.False(reservedIdentifier.IsMatch(symbol.Hlsl), "Reserved HLSL identifier in emitted source for " + symbol.Path);
        }
    }
}
