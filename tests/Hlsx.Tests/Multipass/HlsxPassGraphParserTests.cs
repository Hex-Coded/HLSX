
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Multipass;

namespace Hlsx.Language.Tests.Multipass;

public sealed class HlsxPassGraphParserTests
{
    [Fact]
    public void Parse_EmptySourceReturnsEmptyGraph()
    {
        HlsxPassGraph graph = HlsxPassGraphParser.Parse("");
        Assert.Same(HlsxPassGraph.Empty, graph);
        Assert.False(graph.HasPasses);
        Assert.False(graph.HasPersistentTextures);
    }

    [Fact]
    public void Parse_DefaultDeclarationBuildsOneTransientPass()
    {
        const string source = """
Texture2D blurTexture; // [PassTexture]
float4 BuildBlur(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=blurTexture)]
{
    return float4(0.25, 0.5, 0.75, 1.0);
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return blurTexture.Load(int3(0, 0, 0));
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
        HlsxPassTextureDeclaration texture = Assert.Single(graph.Textures);
        HlsxPassDeclaration pass = Assert.Single(graph.Passes);
        Assert.Equal("blurTexture", texture.Name);
        Assert.False(texture.Persistent);
        Assert.Equal(1f, texture.Scale);
        Assert.Null(texture.Width);
        Assert.Null(texture.Height);
        Assert.Equal(HlsxPassTextureFormat.RGBA16Float, texture.Format);
        Assert.Equal(124, texture.Slot);
        Assert.Equal("BuildBlur", pass.EntryPoint);
        Assert.Equal("blurTexture", pass.OutputTextureName);
        Assert.Empty(pass.ReadTextureNames);
        Assert.True(graph.HasPasses);
        Assert.False(graph.HasPersistentTextures);
    }

    [Fact]
    public void Parse_FixedPersistentAndScaledTexturesPreserveSourceOrder()
    {
        const string source = """
Texture2D stateTexture; // [PassTexture(Persistent, Width=1, Height=2, Format=RG32Float)]
Texture2D reducedTexture; // [PassTexture(Scale=0.5, Format=RGBA32Float)]
float4 UpdateState(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=stateTexture)]
{
    return float4(1.0, 0.0, 0.0, 0.0);
}
float4 BuildReduced(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=reducedTexture)]
{
    return stateTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return reducedTexture.Load(int3(0, 0, 0));
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
        Assert.Equal(2, graph.Textures.Count);
        Assert.Equal(2, graph.Passes.Count);
        HlsxPassTextureDeclaration state = graph.Textures[0];
        HlsxPassTextureDeclaration reduced = graph.Textures[1];
        Assert.Equal("stateTexture", state.Name);
        Assert.True(state.Persistent);
        Assert.True(state.UsesFixedSize);
        Assert.Equal(1, state.Width);
        Assert.Equal(2, state.Height);
        Assert.Equal(HlsxPassTextureFormat.RG32Float, state.Format);
        Assert.Equal(124, state.Slot);
        Assert.Equal("reducedTexture", reduced.Name);
        Assert.False(reduced.Persistent);
        Assert.False(reduced.UsesFixedSize);
        Assert.Equal(0.5f, reduced.Scale);
        Assert.Equal(HlsxPassTextureFormat.RGBA32Float, reduced.Format);
        Assert.Equal(123, reduced.Slot);
        Assert.Equal(new[] { "stateTexture" }, graph.Passes[1].ReadTextureNames);
        Assert.True(graph.HasPersistentTextures);
    }

    [Theory]
    [InlineData("R32Float", HlsxPassTextureFormat.R32Float)]
    [InlineData("RG32Float", HlsxPassTextureFormat.RG32Float)]
    [InlineData("RGBA16Float", HlsxPassTextureFormat.RGBA16Float)]
    [InlineData("RGBA32Float", HlsxPassTextureFormat.RGBA32Float)]
    [InlineData("rgba32float", HlsxPassTextureFormat.RGBA32Float)]
    public void Parse_AcceptsEveryNamedFormat(string text, HlsxPassTextureFormat expected)
    {
        string source = $$"""
Texture2D outputTexture; // [PassTexture(Format={{text}})]
float4 BuildOutput(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=outputTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return outputTexture.Load(int3(0, 0, 0));
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
        Assert.Equal(expected, Assert.Single(graph.Textures).Format);
    }

    [Fact]
    public void Parse_RejectsNumericFormatValues()
    {
        const string source = """
Texture2D outputTexture; // [PassTexture(Format=0)]
float4 BuildOutput(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=outputTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        _ = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassTextureAnnotation && diagnostic.Message.Contains("Unknown pass texture format", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_BarePersistentAndExplicitFalseAreSupported()
    {
        const string source = """
Texture2D persistentTexture; // [PassTexture(Persistent)]
Texture2D transientTexture; // [PassTexture(Persistent=false)]
float4 BuildPersistent(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=persistentTexture)]
{
    return 0.0;
}
float4 BuildTransient(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=transientTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return persistentTexture.Load(int3(0, 0, 0)) + transientTexture.Load(int3(0, 0, 0));
}
""";
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source);
        Assert.True(graph.Textures[0].Persistent);
        Assert.False(graph.Textures[1].Persistent);
    }

    [Fact]
    public void Parse_AllocatesBelowExplicitUserSlotsAndPrivateReservations()
    {
        const string source = """
Texture2D userTextureA : register(t125);
Texture2D userTextureB : register(t124);
// register(t123) inside a comment is not a binding.
Texture2D firstPassTexture; // [PassTexture]
Texture2D secondPassTexture; // [PassTexture]
float4 BuildFirst(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=firstPassTexture)]
{
    return 0.0;
}
float4 BuildSecond(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=secondPassTexture)]
{
    return firstPassTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return secondPassTexture.Load(int3(0, 0, 0));
}
""";
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source);
        Assert.Equal(123, graph.Textures[0].Slot);
        Assert.Equal(122, graph.Textures[1].Slot);
        Assert.DoesNotContain(graph.Textures, texture => texture.Slot is 125 or 126 or 127);
    }

    [Fact]
    public void ResolveDimensions_UsesFixedSizeOrRoundedScaleAndClamps()
    {
        const string source = """
Texture2D fixedTexture; // [PassTexture(Width=3, Height=5)]
Texture2D scaledTexture; // [PassTexture(Scale=0.5)]
float4 BuildFixed(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=fixedTexture)]
{
    return 0.0;
}
float4 BuildScaled(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=scaledTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return fixedTexture.Load(int3(0, 0, 0)) + scaledTexture.Load(int3(0, 0, 0));
}
""";
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source);
        HlsxPassTextureDeclaration fixedTexture = graph.Textures[0];
        HlsxPassTextureDeclaration scaledTexture = graph.Textures[1];
        Assert.Equal(3, fixedTexture.ResolveWidth(999));
        Assert.Equal(5, fixedTexture.ResolveHeight(999));
        Assert.Equal(51, scaledTexture.ResolveWidth(101));
        Assert.Equal(1, scaledTexture.ResolveWidth(0));
        Assert.Equal(HlsxPassTextureDeclaration.MaximumDimension, scaledTexture.ResolveWidth(100000));
    }

    [Fact]
    public void Parse_RequiresAttributesOnTheDeclarationLine()
    {
        const string source = """
Texture2D outputTexture;
// [PassTexture]
float4 BuildOutput(float4 position : SV_POSITION) : SV_TARGET
// [Pass(Output=outputTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Empty(graph.Textures);
        Assert.Empty(graph.Passes);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassTextureAnnotation);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassAnnotation);
    }

    [Fact]
    public void Parse_RejectsRegisteredPassTextureDeclarations()
    {
        const string source = """
Texture2D outputTexture : register(t4); // [PassTexture]
float4 BuildOutput(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=outputTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        _ = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassTextureAnnotation);
    }

    [Fact]
    public void Parse_IgnoresFullyCommentedOutMultipassDeclarations()
    {
        const string source = """
// Texture2D oldTexture; // [PassTexture(Persistent)]
// float4 OldPass(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=oldTexture)]
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Empty(graph.Textures);
        Assert.Empty(graph.Passes);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Code is HlsxDiagnosticCodes.InvalidPassTextureAnnotation or HlsxDiagnosticCodes.InvalidPassAnnotation);
    }

    [Theory]
    [InlineData("Scale=0")]
    [InlineData("Scale=-0.5")]
    [InlineData("Scale=8.1")]
    [InlineData("Scale=NaN")]
    [InlineData("Width=0, Height=1")]
    [InlineData("Width=1, Height=16385")]
    [InlineData("Width=1")]
    [InlineData("Height=1")]
    [InlineData("Scale=0.5, Width=1, Height=1")]
    [InlineData("Format=Unknown")]
    [InlineData("Unknown=1")]
    [InlineData("Persistent=maybe")]
    [InlineData("Scale=0.5, Scale=0.25")]
    public void Parse_RejectsInvalidTextureOptions(string options)
    {
        string source = $$"""
Texture2D outputTexture; // [PassTexture({{options}})]
float4 BuildOutput(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=outputTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        _ = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassTextureAnnotation);
    }

    [Fact]
    public void Parse_RejectsMainAsIntermediatePass()
    {
        const string source = """
Texture2D outputTexture; // [PassTexture]
float4 main(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=outputTexture)]
{
    return 0.0;
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        _ = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassAnnotation && diagnostic.Message.Contains("final `main`", StringComparison.Ordinal));
    }
    [Theory]
    [InlineData("[Pass]")]
    [InlineData("[Pass(Unknown=outputTexture)]")]
    [InlineData("[Pass(Output=)]")]
    [InlineData("[Pass(Output=outputTexture, Output=outputTexture)]")]
    [InlineData("[Pass(Output=not-valid)]")]
    public void Parse_RejectsInvalidPassOptions(string annotation)
    {
        string source = $$"""
Texture2D outputTexture; // [PassTexture]
float4 BuildOutput(float4 position : SV_POSITION) : SV_TARGET // {{annotation}}
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        _ = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassAnnotation);
    }

    [Fact]
    public void Parse_IgnoresMultipassTextInsideBlockCommentsAndStrings()
    {
        const string source = """
/* Texture2D oldTexture; // [PassTexture(Persistent)] */
static const char* metadataText = "// [PassTexture] // [Pass(Output=oldTexture)]";
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Empty(graph.Textures);
        Assert.Empty(graph.Passes);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Code is HlsxDiagnosticCodes.InvalidPassTextureAnnotation or HlsxDiagnosticCodes.InvalidPassAnnotation);
    }

}
