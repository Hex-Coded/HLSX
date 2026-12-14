using Hlsx.Language.Diagnostics;
using Hlsx.Language.Vertex;
using Xunit;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
namespace Hlsx.Language.Tests.Vertex;
public sealed class HlsxVertexSlangOwnershipTests
{
    [Fact]
    public void Parse_NestedSlangGeneratedNamesRemainSlangOwned()
    {
        string source = $$"""
struct SlangContainer
{
    struct VertexData { float value; }
    struct PixelData { float value; }
    struct InstanceData { float value; }
    float {{C.Vertex.GeneratedEntryPoint}}() { return 0.0; }
    float {{C.Vertex.GeneratedRequirementsFunction}}() { return 0.0; }
    float {{C.Vertex.GeneratedCornerFunction}}() { return 0.0; }
}

VertexData Build(VertexData vertex) // [Vertex]
{
    return vertex;
}
""";
        List<HlsxDiagnostic> diagnostics = [];

        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source, diagnostics));

        Assert.Equal("Build", declaration.EntryPoint);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.ReservedVertexGeneratedName);
    }

    [Fact]
    public void Parse_TopLevelGeneratedNameStillConflicts()
    {
        const string source = """
struct PixelData
{
    float value;
}

VertexData Build(VertexData vertex) // [Vertex]
{
    return vertex;
}
""";
        List<HlsxDiagnostic> diagnostics = [];

        Assert.NotNull(HlsxVertexDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.ReservedVertexGeneratedName);
    }

    [Fact]
    public void Parse_NestedVertexAnnotationIsRejectedAtModuleBoundary()
    {
        const string source = """
struct SlangContainer
{
    VertexData NestedBuild(VertexData vertex) // [Vertex]
    {
        return vertex;
    }
}
""";
        List<HlsxDiagnostic> diagnostics = [];

        Assert.Null(HlsxVertexDeclarationParser.Parse(source, diagnostics));
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidVertexAnnotation);
    }

    [Fact]
    public void Parse_NestedVertexAnnotationDoesNotStealTopLevelVertexStage()
    {
        const string source = """
struct SlangContainer
{
    VertexData NestedBuild(VertexData vertex) // [Vertex]
    {
        return vertex;
    }
}

VertexData Build(VertexData vertex) // [Vertex]
{
    return vertex;
}
""";
        List<HlsxDiagnostic> diagnostics = [];

        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source, diagnostics));

        Assert.Equal("Build", declaration.EntryPoint);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidVertexAnnotation);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.DuplicateVertexStage);
    }

    [Fact]
    public void VertexSourceTransform_PreservesSlangOwnedVertexHelpers()
    {
        const string source = """
interface IVertexScale
{
    static float Apply(float value);
}

struct DoubleVertexScale : IVertexScale
{
    static float Apply(float value) { return value * 2.0; }
}

typealias VertexScalar = float;

VertexScalar ScaleVertex<T>(VertexScalar value) where T : IVertexScale
{
    return T.Apply(value);
}

VertexData Build(VertexData vertex) // [Vertex]
{
    vertex.Depth = ScaleVertex<DoubleVertexScale>(vertex.Depth);
    return vertex;
}
""";
        HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(HlsxVertexDeclarationParser.Parse(source));

        string prepared = HlsxVertexSourceTransform.PrepareForBackend(source, declaration);
        string native = Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.InjectNativeSupport(prepared, declaration, Hlsx.Language.Vertex.Backends.Hlsl.HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);

        Assert.Contains("interface IVertexScale", prepared, StringComparison.Ordinal);
        Assert.Contains("typealias VertexScalar = float", prepared, StringComparison.Ordinal);
        Assert.Contains("ScaleVertex<T>", prepared, StringComparison.Ordinal);
        Assert.Contains("where T : IVertexScale", prepared, StringComparison.Ordinal);
        Assert.Contains("interface IVertexScale", native, StringComparison.Ordinal);
        Assert.Contains("ScaleVertex<DoubleVertexScale>(vertex.Depth)", native, StringComparison.Ordinal);
    }
}
