using Hlsx.Language.Vertex;
using Xunit;

namespace Hlsx.Language.Tests.Vertex;

public sealed class HlsxVertexGeneratedAbiContractTests
{
    [Fact]
    public void GeneratedPublicTypes_ExposeCanonicalVertexPixelAndInstanceAbi()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Quad, 1, 1, 0, "instance", 2, 0);

        string generated = Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.InjectNativeSupport("", declaration, Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);

        Assert.Contains("struct VertexData", generated, StringComparison.Ordinal);
        Assert.Contains("uint Id;", generated, StringComparison.Ordinal);
        Assert.Contains("float2 UV;", generated, StringComparison.Ordinal);
        Assert.Contains("float2 Local;", generated, StringComparison.Ordinal);
        Assert.Contains("float2 Pixel;", generated, StringComparison.Ordinal);
        Assert.Contains("float Depth;", generated, StringComparison.Ordinal);
        Assert.Contains("float Perspective;", generated, StringComparison.Ordinal);
        Assert.Contains("float4 Color;", generated, StringComparison.Ordinal);
        Assert.Contains("float4 Custom0;", generated, StringComparison.Ordinal);
        Assert.Contains("float4 Custom1;", generated, StringComparison.Ordinal);
        Assert.Contains("struct InstanceData", generated, StringComparison.Ordinal);
        Assert.Contains("uint Count;", generated, StringComparison.Ordinal);
        Assert.Contains("float Index01;", generated, StringComparison.Ordinal);
        Assert.Contains("struct PixelData", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void HlslPixelTransport_UsesNativeSemanticsAndFlatInstanceInterpolation()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Quad, 1, 1, 0, "instance", 2, 0);

        string generated = Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.InjectNativeSupport("", declaration, Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);

        Assert.Contains("float4 Position : SV_POSITION;", generated, StringComparison.Ordinal);
        Assert.Contains("float2 UV : TEXCOORD0;", generated, StringComparison.Ordinal);
        Assert.Contains("float2 Local : TEXCOORD1;", generated, StringComparison.Ordinal);
        Assert.Contains("float2 Pixel : TEXCOORD2;", generated, StringComparison.Ordinal);
        Assert.Contains("float4 Color : COLOR0;", generated, StringComparison.Ordinal);
        Assert.Contains("float4 Custom0 : TEXCOORD3;", generated, StringComparison.Ordinal);
        Assert.Contains("float4 Custom1 : TEXCOORD4;", generated, StringComparison.Ordinal);
        Assert.Contains("nointerpolation uint InstanceId : TEXCOORD5;", generated, StringComparison.Ordinal);
        Assert.Contains("nointerpolation uint InstanceCount : TEXCOORD6;", generated, StringComparison.Ordinal);
        Assert.Contains("nointerpolation float InstanceIndex01 : TEXCOORD7;", generated, StringComparison.Ordinal);
    }
}
