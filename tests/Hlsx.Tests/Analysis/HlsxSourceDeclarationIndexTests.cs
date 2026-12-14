using Hlsx.Language.Analysis;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxSourceDeclarationIndexTests
{
    [Fact]
    public void Build_IndexesUserParametersAndResourcesFromOneSourceView()
    {
        const string source = """
// float hiddenParameter;
// Texture2D HiddenTexture;
cbuffer ShaderParams : register(b0)
{
    float secondValue;
    float firstValue;
};
Texture2D MainTexture : register(t0);
Texture2D<float4> DetailTexture : register(t1);
""";
        HlsxSourceDeclarationIndex index = HlsxSourceDeclarationIndex.Build(source);

        Assert.Equal(source.IndexOf("float secondValue", StringComparison.Ordinal), index.FindParameterDeclarationIndex("secondValue"));
        Assert.Equal(source.IndexOf("float firstValue", StringComparison.Ordinal), index.FindParameterDeclarationIndex("firstValue"));
        Assert.Equal(source.IndexOf("Texture2D MainTexture", StringComparison.Ordinal), index.FindResourceDeclarationIndex("MainTexture"));
        Assert.Equal(source.IndexOf("Texture2D<float4> DetailTexture", StringComparison.Ordinal), index.FindResourceDeclarationIndex("DetailTexture"));
        Assert.Equal(-1, index.FindParameterDeclarationIndex("FIRSTVALUE"));
        Assert.Equal(-1, index.FindResourceDeclarationIndex("detailtexture"));
        Assert.Equal(-1, index.FindParameterDeclarationIndex("hiddenParameter"));
        Assert.Equal(-1, index.FindResourceDeclarationIndex("HiddenTexture"));
    }

    [Fact]
    public void Build_FallsBackToTopLevelParameterDeclarationsWhenUserCBufferIsAbsent()
    {
        const string source = """
float firstValue = 1.0;
float4 main(float2 uv)
{
    float nestedValue = 2.0;
    return float4(uv, firstValue, 1.0);
}
""";
        HlsxSourceDeclarationIndex index = HlsxSourceDeclarationIndex.Build(source);

        Assert.Equal(source.IndexOf("float firstValue", StringComparison.Ordinal), index.FindParameterDeclarationIndex("firstValue"));
        Assert.Equal(-1, index.FindParameterDeclarationIndex("nestedValue"));
    }
    [Fact]
    public void Build_IndexesDefaultSpaceRegistersAcrossResourceKinds()
    {
        const string source = """
Texture2D MainTexture : register(t4);
SamplerState MainSampler : register(s2);
cbuffer RuntimeValues : register(b3)
{
    float value;
};
Texture2D Ignored : register(t5, space1);
""";
        HlsxSourceDeclarationIndex index = HlsxSourceDeclarationIndex.Build(source);

        Assert.Equal(source.IndexOf("t4", StringComparison.Ordinal), index.FindTextureRegisterIndex(4));
        Assert.Equal(source.IndexOf("s2", StringComparison.Ordinal), index.FindSamplerRegisterIndex(2));
        Assert.Equal(source.IndexOf("b3", StringComparison.Ordinal), index.FindCBufferRegisterIndex(3));
        Assert.Equal(-1, index.FindTextureRegisterIndex(5));
    }

}
