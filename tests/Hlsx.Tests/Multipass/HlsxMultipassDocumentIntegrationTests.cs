
using System.Reflection;
using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Multipass;

namespace Hlsx.Language.Tests.Multipass;

public sealed class HlsxMultipassDocumentIntegrationTests
{
    [Fact]
    public void Analyze_ExposesPassGraphAndFeatureFlags()
    {
        const string source = """
Texture2D mediaTexture : register(t0); // [Media("Source")]
Texture2D historyTexture; // [PassTexture(Persistent, Scale=0.5, Format=RG32Float)]
float4 UpdateHistory(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=historyTexture)]
{
    return historyTexture.Load(int3(0, 0, 0)) + mediaTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return historyTexture.Load(int3(0, 0, 0));
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.False(document.HasErrors);
        Assert.Single(document.PassGraph.Textures);
        Assert.Single(document.PassGraph.Passes);
        Assert.True(document.Features.UsesMultipass);
        Assert.True(document.Features.UsesPersistentPassTextures);
        Assert.True(document.Features.RequiresMultipassRuntime);
        Assert.True(document.Features.RequiresTextureRuntime);
        Assert.Single(document.Resources);
        Assert.Equal("mediaTexture", document.Resources[0].Name);
        Assert.DoesNotContain(document.Resources, resource => resource.Name == "historyTexture");
        Assert.False(document.Bindings.TryGetResourceByHlsxName("historyTexture", out _));
    }

    [Fact]
    public void Analyze_IntegratesMultipassDiagnostics()
    {
        const string source = """
Texture2D transientTexture; // [PassTexture]
float4 UpdateTexture(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=transientTexture)]
{
    return transientTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassDependency);
    }

    [Fact]
    public void Analyze_OrdinaryShaderUsesEmptyPassGraph()
    {
        const string source = "float4 main(float4 position : SV_POSITION) : SV_TARGET { return 1.0; }";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.Same(HlsxPassGraph.Empty, document.PassGraph);
        Assert.False(document.Features.UsesMultipass);
        Assert.False(document.Features.UsesPersistentPassTextures);
        Assert.False(document.Features.RequiresMultipassRuntime);
    }

    [Fact]
    public void PassGraph_CollectionsAreReadOnlyAndModelsHaveNoPublicSetters()
    {
        const string source = """
Texture2D passTexture; // [PassTexture]
float4 BuildPass(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=passTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return passTexture.Load(int3(0, 0, 0));
}
""";
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source);
        IList<HlsxPassTextureDeclaration> textures = Assert.IsAssignableFrom<IList<HlsxPassTextureDeclaration>>(graph.Textures);
        IList<HlsxPassDeclaration> passes = Assert.IsAssignableFrom<IList<HlsxPassDeclaration>>(graph.Passes);
        Assert.Throws<NotSupportedException>(() => textures[0] = textures[0]);
        Assert.Throws<NotSupportedException>(() => passes[0] = passes[0]);
        AssertNoPublicSetters(typeof(HlsxPassGraph));
        AssertNoPublicSetters(typeof(HlsxPassTextureDeclaration));
        AssertNoPublicSetters(typeof(HlsxPassDeclaration));
    }

    [Fact]
    public void TryGetTexture_UsesOrdinalCaseSensitiveIdentity()
    {
        const string source = """
Texture2D passTexture; // [PassTexture]
float4 BuildPass(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=passTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return passTexture.Load(int3(0, 0, 0));
}
""";
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source);
        Assert.True(graph.TryGetTexture("passTexture", out HlsxPassTextureDeclaration exact));
        Assert.Equal("passTexture", exact.Name);
        Assert.False(graph.TryGetTexture("PassTexture", out _));
        Assert.False(graph.TryGetTexture("", out _));
    }

    static void AssertNoPublicSetters(Type type)
    {
        Assert.DoesNotContain(type.GetProperties(BindingFlags.Public | BindingFlags.Instance), property => property.SetMethod?.IsPublic == true);
    }
}
