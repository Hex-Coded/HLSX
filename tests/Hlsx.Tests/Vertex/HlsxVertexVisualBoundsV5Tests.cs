
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Vertex;
using Xunit;

namespace Hlsx.Language.Tests.Vertex;

public sealed class HlsxVertexVisualBoundsV5Tests
{
    [Fact]
    public void Parse_DefaultVisualBounds_AreIdentity()
    {
        const string source = """
VertexData Build(VertexData vertex) // [Vertex]
{
    return vertex;
}
""";

        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));

        Assert.Equal(1f, declaration.BoundsScale);
        Assert.Equal(0f, declaration.BoundsPadding);
        Assert.False(declaration.HasVisualOverflow);
    }

    [Fact]
    public void Parse_ExplicitVisualBounds_ArePreserved()
    {
        const string source = """
VertexData Build(VertexData vertex) // [Vertex(Topology=Ribbon, Segments=64, BoundsScale=1.25, BoundsPadding=18)]
{
    return vertex;
}
""";

        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));

        Assert.Equal(1.25f, declaration.BoundsScale);
        Assert.Equal(18f, declaration.BoundsPadding);
        Assert.True(declaration.HasVisualOverflow);
    }

    [Theory]
    [InlineData("BoundsScale=0.99")]
    [InlineData("BoundsScale=17")]
    [InlineData("BoundsPadding=-1")]
    [InlineData("BoundsPadding=9000")]
    public void Parse_InvalidVisualBounds_AreRejected(string option)
    {
        string source = $$"""
VertexData Build(VertexData vertex) // [Vertex({{option}})]
{
    return vertex;
}
""";
        List<HlsxDiagnostic> diagnostics = [];

        Assert.Null(HlsxVertexDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidVertexAnnotation);
    }

    [Fact]
    public void GeneratedVertexWrapper_MapsResolvedDrawSpaceAfterAuthoredStage()
    {
        HlsxVertexDeclaration declaration = new("Build", "vertex", HlsxVertexTopology.Quad, 1, 1, 0);

        string generated = Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.InjectNativeSupport("", declaration, Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);

        int authoredCall = generated.IndexOf("vertex = Build(vertex);", StringComparison.Ordinal);
        int hostPosition = generated.IndexOf("float2 hostPixel = _Position + vertex.Pixel;", StringComparison.Ordinal);
        int rasterPosition = generated.IndexOf("float2 rasterPixel = hostPixel - _rasterTargetPosition;", StringComparison.Ordinal);
        int clipMapping = generated.IndexOf("rasterPixel.x / safeRasterTargetSize.x", StringComparison.Ordinal);

        Assert.True(authoredCall >= 0);
        Assert.True(hostPosition > authoredCall);
        Assert.True(rasterPosition > hostPosition);
        Assert.True(clipMapping > rasterPosition);
        Assert.DoesNotContain("safeHostSize", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("widgetVisual", generated, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Widget.Visual", generated, StringComparison.Ordinal);
    }
}
