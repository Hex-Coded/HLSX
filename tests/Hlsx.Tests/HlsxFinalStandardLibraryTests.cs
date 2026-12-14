using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxFinalStandardLibraryTests
{
    static readonly string[] ExpandedBranchlessPaths =
    [
        "Ease.InQuart",
        "Ease.OutQuart",
        "Ease.InOutQuart",
        "Ease.InQuint",
        "Ease.OutQuint",
        "Ease.InOutQuint",
        "Ease.InExpo",
        "Ease.OutExpo",
        "Ease.InOutExpo",
        "Ease.InCirc",
        "Ease.OutCirc",
        "Ease.InOutCirc",
        "Ease.InElastic",
        "Ease.OutElastic",
        "Ease.InOutElastic",
        "Ease.InBounce",
        "Ease.OutBounce",
        "Ease.InOutBounce",
        "UV.Center",
        "UV.Scale",
        "UV.Tile",
        "UV.Mirror",
        "UV.Pixelate",
        "Warp.PerspectiveFloor",
        "Warp.Tunnel",
        "Warp.Twirl",
        "Warp.LensDistort",
        "Warp.Kaleidoscope",
        "Color.Premultiply",
        "Color.Unpremultiply",
        "Color.CompositeOver",
        "Color.CompositeUnder",
        "Noise.WorleyInfo",
        "Noise.Curl",
        "Noise.Simplex",
        "Shapes.Union",
        "Shapes.Intersection",
        "Shapes.Subtract",
        "Shapes.SmoothUnion",
        "Shapes.SmoothIntersection",
        "Shapes.SmoothSubtract",
        "Shapes.Round",
        "Shapes.Onion",
        "Shapes.Hexagon",
        "Shapes.Star",
        "Shapes.RegularPolygon",
        "Shapes.Arc",
        "Shapes.Sector"
    ];

    [Fact]
    public void NewFoundationalLibraries_AreSourceBranchless()
    {
        HashSet<string> namespaces = new(StringComparer.Ordinal) { "AA", "Math", "Ease", "Wave", "UV", "Warp", "Blend", "Color", "Rand", "Normal" };

        foreach(HlsxStandardLibrarySymbol symbol in HlsxStandardLibraryRegistry.All)
        {
            if(symbol.Kind != HlsxStandardLibrarySymbolKind.Function || !namespaces.Contains(symbol.NamespaceName))
                continue;

            AssertBranchless(symbol);
        }
    }

    [Fact]
    public void ExpandedPublicHelpers_AreSourceBranchless()
    {
        for(int i = 0; i < ExpandedBranchlessPaths.Length; i++)
            AssertBranchless(HlsxStandardLibraryRegistry.ByPath[ExpandedBranchlessPaths[i]]);
    }

    [Fact]
    public void ExpandedHotPathHelpers_AvoidDuplicatedExpensiveWork()
    {
        string inOutExpo = HlsxStandardLibraryRegistry.ByPath["Ease.InOutExpo"].Hlsl;
        Assert.Equal(1, CountOccurrences(inOutExpo, "exp2("));

        string inOutCirc = HlsxStandardLibraryRegistry.ByPath["Ease.InOutCirc"].Hlsl;
        Assert.Equal(1, CountOccurrences(inOutCirc, "sqrt("));

        string inOutElastic = HlsxStandardLibraryRegistry.ByPath["Ease.InOutElastic"].Hlsl;
        Assert.Equal(1, CountOccurrences(inOutElastic, "exp2("));
        Assert.Equal(1, CountOccurrences(inOutElastic, "sin("));

        string outBounce = HlsxStandardLibraryRegistry.ByPath["Ease.OutBounce"].Hlsl;
        Assert.DoesNotContain("lerp(", outBounce, StringComparison.Ordinal);

        string inOutBounce = HlsxStandardLibraryRegistry.ByPath["Ease.InOutBounce"].Hlsl;
        Assert.Equal(1, CountOccurrences(inOutBounce, "_Ease_OutBounce("));

        string curl = HlsxStandardLibraryRegistry.ByPath["Noise.Curl"].Hlsl;
        Assert.Equal(16, CountOccurrences(curl, "_Noise_Simplex("));
        Assert.DoesNotContain("_Noise_CurlPotential", curl, StringComparison.Ordinal);

        string worleyInfo = HlsxStandardLibraryRegistry.ByPath["Noise.WorleyInfo"].Hlsl;
        Assert.Equal(4, CountOccurrences(worleyInfo, "[ForceUnroll]"));

        string star = HlsxStandardLibraryRegistry.ByPath["Shapes.Star"].Hlsl;
        Assert.DoesNotContain("[loop]", star, StringComparison.Ordinal);
        Assert.DoesNotContain("for(", star, StringComparison.Ordinal);
        Assert.Equal(2, CountOccurrences(star, "sincos("));
        Assert.Equal(1, CountOccurrences(star, "atan2("));

        string arc = HlsxStandardLibraryRegistry.ByPath["Shapes.Arc"].Hlsl;
        Assert.Equal(2, CountOccurrences(arc, "sincos("));
        Assert.Equal(1, CountOccurrences(arc, "atan2("));
        Assert.Equal(1, CountOccurrences(arc, "sqrt("));

        string sector = HlsxStandardLibraryRegistry.ByPath["Shapes.Sector"].Hlsl;
        Assert.Contains("_Shapes_EvaluateArc", sector, StringComparison.Ordinal);
        Assert.DoesNotContain("_Shapes_Arc(", sector, StringComparison.Ordinal);
        Assert.DoesNotContain("_Shapes_Segment(", sector, StringComparison.Ordinal);

        string wrapIndex = HlsxStandardLibraryRegistry.ByPath["Math.WrapIndex"].Hlsl;
        Assert.Equal(1, CountOccurrences(wrapIndex, "%"));
    }

    [Fact]
    public void MathSnap_IsBranchlessAndAvoidsNearZeroDivision()
    {
        string hlsl = HlsxStandardLibraryRegistry.ByPath["Math.Snap"].Hlsl;

        AssertBranchless(HlsxStandardLibraryRegistry.ByPath["Math.Snap"]);
        Assert.Equal(4, CountOccurrences(hlsl, "float applySnap = 1.0 - step(safeStep, _Math_Epsilon);"));
        Assert.Equal(4, CountOccurrences(hlsl, "float safeDivisor = lerp(1.0, safeStep, applySnap);"));
        Assert.Equal(4, CountOccurrences(hlsl, "round(value / safeDivisor)"));
        Assert.Equal(4, CountOccurrences(hlsl, "return lerp(value, snapped, applySnap);"));
        Assert.DoesNotContain("value / safeStep", hlsl, StringComparison.Ordinal);
    }

    [Fact]
    public void RichDocumentation_ProvidesEquivalentWarningAndExample()
    {
        HlsxStandardLibrarySymbol safeNormalize = HlsxStandardLibraryRegistry.ByPath["Math.SafeNormalize"];

        Assert.True(safeNormalize.Documentation.HasFacts);
        Assert.True(safeNormalize.Documentation.HasQuirks);
        Assert.True(safeNormalize.Documentation.HasExample);
        Assert.Contains(safeNormalize.Documentation.Facts, fact => fact.Label == "Raw HLSL" && fact.Value.Contains("normalize", StringComparison.Ordinal));

        HlsxStandardLibrarySymbol polar = HlsxStandardLibraryRegistry.ByPath["UV.ToPolar"];

        Assert.Contains(polar.Documentation.Quirks.SelectMany(quirk => quirk.Cases), item => item.Meaning.Contains("seam", StringComparison.OrdinalIgnoreCase));

        HlsxStandardLibrarySymbol perspective = HlsxStandardLibraryRegistry.ByPath["Warp.PerspectiveFloor"];

        Assert.Contains(perspective.Documentation.Quirks.SelectMany(quirk => quirk.Cases), item => item.Meaning.Contains("singularity", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(perspective.Documentation.Facts, fact => fact.Label == "foldAcrossHorizon = true" && fact.Value.Contains("same orientation", StringComparison.OrdinalIgnoreCase));

        HlsxStandardLibrarySymbol add = HlsxStandardLibraryRegistry.ByPath["Blend.Add"];

        Assert.Contains(add.Documentation.Facts, fact => fact.Label == "Raw HLSL" && fact.Value == "baseColor + blendColor");
    }

    [Fact]
    public void Transform_InjectsOverloadFamilyOnlyOnce()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 a = Math.SafeNormalize(pos.xy);
    float3 b = Math.SafeNormalize(float3(pos.xy, 1.0), float3(0.0, 0.0, 1.0));
    return float4(a, b.x, 1.0);
}
""";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.DoesNotContain("Math.SafeNormalize", rewritten, StringComparison.Ordinal);

        int definitionCount = CountOccurrences(HlsxStandardLibraryRegistry.ByPath["Math.SafeNormalize"].Hlsl, "_Math_SafeNormalize(");

        Assert.Equal(definitionCount + 2, CountOccurrences(rewritten, "_Math_SafeNormalize("));
    }

    [Fact]
    public void Transform_InjectsRandOverloadFamiliesOnlyOnce()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    uint scalarValue = Rand.Pcg((uint)pos.x);
    uint2 pairValue = Rand.Pcg(uint2(pos.xy));
    float scalarHash = Rand.Hash(pos.xy);
    float2 pairHash = Rand.Hash2(pos.xy);
    return float4(pairHash, scalarHash, float(scalarValue ^ pairValue.x) / 4294967295.0);
}
""";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.DoesNotContain("Rand.Pcg", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Rand.Hash", rewritten, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(rewritten, "uint _Rand_Pcg(uint value)"));
        Assert.Equal(1, CountOccurrences(rewritten, "uint2 _Rand_Pcg(uint2 value)"));
        Assert.Equal(1, CountOccurrences(rewritten, "uint3 _Rand_Pcg(uint3 value)"));
        Assert.Equal(1, CountOccurrences(rewritten, "float _Rand_Hash(float seed)"));
        Assert.Equal(1, CountOccurrences(rewritten, "float _Rand_Hash(float2 seed)"));
        Assert.Equal(1, CountOccurrences(rewritten, "float _Rand_Hash(float3 seed)"));
        Assert.Equal(1, CountOccurrences(rewritten, "float2 _Rand_Hash2(float2 seed)"));
    }

    [Fact]
    public void Transform_InjectsTransitiveDependencies()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / Size;
    float2 tunnel = Warp.Tunnel(uv, Size, Time, 4.0);
    return float4(frac(tunnel), 0.0, 1.0);
}
""";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.Contains("static const float _Math_Epsilon", rewritten, StringComparison.Ordinal);
        Assert.Contains("static const float _Math_InvPi", rewritten, StringComparison.Ordinal);
        Assert.Contains("float2 _Warp_Tunnel", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Warp.Tunnel", rewritten, StringComparison.Ordinal);
    }

    static void AssertBranchless(HlsxStandardLibrarySymbol symbol)
    {
        Assert.DoesNotContain("if(", symbol.Hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("if (", symbol.Hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("switch(", symbol.Hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("switch (", symbol.Hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("?", symbol.Hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("break;", symbol.Hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("continue;", symbol.Hlsl, StringComparison.Ordinal);
    }

    static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int start = 0;

        while(true)
        {
            int index = text.IndexOf(value, start, StringComparison.Ordinal);

            if(index < 0)
                return count;

            count++;
            start = index + value.Length;
        }
    }
}
