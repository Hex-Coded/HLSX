using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation;
using Hlsx.Language.Vertex;
using Xunit;

namespace Hlsx.Language.Tests.Vertex;

public sealed class HlsxVertexRasterTargetContractTests
{
    [Fact]
    public void PreparedCustomVertexSource_InjectsPrivateRasterTargetDrawStorage()
    {
        const string source = """
VertexData Build(VertexData vertex) // [Vertex]
{
    return vertex;
}

float4 main(PixelData pixel) : SV_TARGET
{
    return float4(pixel.UV, 0.0, 1.0);
}
""";
        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));

        string vertexPrepared = HlsxVertexSourceTransform.PrepareForBackend(source, declaration);
        HlsxBackendSource prepared = HlsxSourcePreparation.PrepareForFlatStorageBackend(vertexPrepared);

        Assert.True(prepared.Usage.ReferencesDraw(DrawParamId.RasterTargetPosition));
        Assert.True(prepared.Usage.ReferencesDraw(DrawParamId.RasterTargetSize));
        Assert.Contains("float2 _rasterTargetPosition", prepared.Source, StringComparison.Ordinal);
        Assert.Contains("float2 _rasterTargetSize", prepared.Source, StringComparison.Ordinal);
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec("_rasterTargetPosition", out _));
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec("_rasterTargetSize", out _));
    }
}
