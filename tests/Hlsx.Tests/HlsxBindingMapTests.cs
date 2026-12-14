using Hlsx.Language.Analysis;
using Xunit;

namespace Hlsx.Language.Tests;

public sealed class HlsxBindingMapTests
{
	[Fact]
	public void Analyze_BuildsGenericAndDx11Bindings()
	{
		string hlsl = """
Texture2D mediaA : register(t0); // [Media("Layer A")]
Texture2D audioTex : register(t2); // [AudioTexture("FFT Audio")]

cbuffer Params : register(b0)
{
    float split = 0.5; // [Range(0,1)]
    float audioStrength = 1.0;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / Size;
    return float4(split.xxx * Time, audioStrength);
}
""";

		HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

		Assert.True(doc.Bindings.TryGetParameterByHlsxName("split", out var split));
		Assert.Equal("split", split.HlsxName);
		Assert.Equal("split", split.Dx11Name);
		Assert.False(split.IsAutomatic);

		Assert.True(doc.Bindings.TryGetParameterByHlsxName("_time", out var time));
		Assert.Equal("_time", time.Dx11Name);
		Assert.True(time.IsAutomatic);

		Assert.True(doc.Bindings.TryGetParameterByHlsxName("_Size", out var size));
		Assert.Equal("_Size", size.Dx11Name);
		Assert.True(size.IsAutomatic);

		Assert.True(doc.Bindings.TryGetResourceByHlsxName("mediaA", out var mediaA));
		Assert.Equal(0, mediaA.Dx11Slot);
		Assert.Equal("t0", mediaA.Dx11Register);
	}
}