using System.Numerics;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests.Api;

public sealed class HlsxApiExpansionTests
{
    static readonly string[] NewAudioPaths =
    [
        "Audio.Onset",
        "Audio.Beat",
        "Audio.BeatPhase",
        "Audio.Bpm",
        "Audio.BeatConfidence",
        "Audio.LeftRms",
        "Audio.RightRms",
        "Audio.LeftPeak",
        "Audio.RightPeak",
        "Audio.Balance",
        "Audio.ChannelCount"
    ];

    static readonly string[] NewStandardLibraryPaths =
    [
        "Shapes.Union",
        "Shapes.Intersection",
        "Shapes.Subtract",
        "Shapes.SmoothUnion",
        "Shapes.SmoothIntersection",
        "Shapes.SmoothSubtract",
        "Shapes.Round",
        "Shapes.Onion",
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
        "Noise.WorleyInfo",
        "Noise.Curl"
    ];

    [Fact]
    public void Frame_IsAnUnsignedGlobal()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Time.Frame", out GlobalParamSpec spec));
        Assert.Equal("uint", spec.HlslType);
        Assert.Equal(HlsxValueDomain.Count, spec.ValueDomain);
        Assert.Equal(GlobalParamId.Frame, HlsxGlobalKeys.Frame.Id);
    }

    [Fact]
    public void NewAudioGlobals_AreRegisteredWithTypedKeysAndAudioRequirements()
    {
        for(int i = 0; i < NewAudioPaths.Length; i++)
        {
            string path = NewAudioPaths[i];
            Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec audioSpec), "Missing global: " + path);
            Assert.NotEqual(HlsxRuntimeMetricMask.None, audioSpec.RuntimeMetricMask & HlsxRuntimeMetricMask.Audio);
        }

        string source = "float value = Audio.Onset + Audio.Beat + Audio.BeatPhase + Audio.Bpm + Audio.BeatConfidence + Audio.LeftRms + Audio.RightRms + Audio.LeftPeak + Audio.RightPeak + Audio.Balance + Audio.ChannelCount;";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.True(usage.RequiresAudioRuntime);
        Assert.NotEqual(HlsxRuntimeMetricMask.None, usage.RuntimeMetrics & HlsxRuntimeMetricMask.Audio);

        HlsxDocumentFeatures features = HlsxDocumentFeatures.FromDocument(source, null, null);
        Assert.True(features.RequiresAudioRuntime);
    }

    [Fact]
    public void FrameSnapshot_WritesUnsignedFrame()
    {
        HlsxFrameGlobalSnapshot snapshot = HlsxFrameGlobalSnapshot.Create(1f, 1f / 60f, 42u, 60f, Vector2.Zero, new Vector2(800f, 600f), Vector2.Zero, new Vector2(1920f, 1080f), Vector2.Zero, 0.5f);
        HlsxGlobalValueSet values = new();

        snapshot.ApplyTo(values);

        Assert.True(values.TryGet(HlsxGlobalKeys.Frame, out uint frame));
        Assert.Equal(42u, frame);
    }

    [Fact]
    public void EveryRequestedStandardLibrarySymbol_IsRegistered()
    {
        for(int i = 0; i < NewStandardLibraryPaths.Length; i++)
        {
            string path = NewStandardLibraryPaths[i];
            Assert.True(HlsxStandardLibraryRegistry.TryGetSymbol(path, out HlsxStandardLibrarySymbol? symbol), "Missing standard-library symbol: " + path);
            Assert.NotNull(symbol);
            Assert.NotEmpty(symbol!.Signatures);
            Assert.False(string.IsNullOrWhiteSpace(symbol.Hlsl));
        }
    }

    [Theory]
    [InlineData("Shapes.Union(1.0, 2.0)", "_Shapes_Union")]
    [InlineData("Shapes.SmoothSubtract(1.0, 2.0, 0.1)", "_Shapes_SmoothSubtract")]
    [InlineData("UV.Pixelate(float2(0.5, 0.5), float2(160.0, 90.0))", "_UV_Pixelate")]
    [InlineData("Warp.Kaleidoscope(float2(0.5, 0.5), float2(1920.0, 1080.0), 8u)", "_Warp_Kaleidoscope")]
    [InlineData("Color.CompositeOver(float4(1.0, 0.0, 0.0, 0.5), float4(0.0, 0.0, 1.0, 1.0))", "_Color_CompositeOver")]
    [InlineData("Ease.InOutElastic(0.5)", "_Ease_InOutElastic")]
    [InlineData("Noise.Curl(float2(1.0, 2.0))", "_Noise_Curl")]
    public void NewStandardLibraryFunctions_RewriteAndInjectTheirHelpers(string expression, string helperName)
    {
        string rewritten = HlsxStandardLibraryTransform.Rewrite("float4 main(float4 pos : SV_POSITION) : SV_TARGET { return " + expression + "; }");
        Assert.Contains(helperName, rewritten);
        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(rewritten));
    }

    [Fact]
    public void DetailedWorley_InjectsItsPublicResultType()
    {
        string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { WorleyResult info = Noise.WorleyInfo(pos.xy); return float4(info.Nearest, info.SecondNearest, info.Edge, 1.0); }";
        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.Contains("struct WorleyResult", rewritten);
        Assert.Contains("_Noise_WorleyInfo", rewritten);
        Assert.Contains("uint CellId;", rewritten);
    }
}
