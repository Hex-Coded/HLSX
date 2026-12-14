using Hlsx.Language.Analysis;
using Xunit;

namespace Hlsx.Language.Tests;

public sealed class HlsxDocumentFeatureTests
{
	[Fact]
	public void Analyze_FeaturesDetectReferencedGlobalsAndResources()
	{
		string hlsl = """
Texture2D mediaA : register(t0); // [Media("Layer A", "C:/Images/a.png")] [Group(Media)]
Texture2D audioTex : register(t1); // [AudioTexture("FFT Audio")] [Group(Audio)]

cbuffer Params : register(b0)
{
    float showBars = 1.0; // [Bool]
    float split = 0.5; // [Range(0,1)] [HideIf(showBars == 0)]
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / Size;
    float2 m = Mouse.Position;
    return float4(uv, sin(Time), split);
}
""";

		HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

		Assert.True(doc.Features.UsesTime);
		Assert.True(doc.Features.UsesResolution);
		Assert.True(doc.Features.UsesMouse);

		Assert.True(doc.Features.UsesMediaTextures);
		Assert.True(doc.Features.UsesLiveAudioTexture);
		Assert.True(doc.Features.UsesDefaultAssetPaths);

		Assert.True(doc.Features.HasConditionalParameters);
		Assert.True(doc.Features.HasDynamicVisibility);
	}

	[Fact]
    public void Analyze_FeaturesStayFalseForSimpleShader()
    {
        string hlsl = """
cbuffer Params : register(b0)
{
    float amount = 1.0;
};
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.False(doc.Features.UsesTime);
        Assert.False(doc.Features.UsesResolution);
        Assert.False(doc.Features.UsesMouse);
        Assert.False(doc.Features.RequiresTextureRuntime);
        Assert.False(doc.Features.RequiresAudioRuntime);
        Assert.False(doc.Features.HasDynamicVisibility);
    }
}