
using System.Text;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Multipass;

namespace Hlsx.Language.Tests.Multipass;

public sealed class HlsxPassGraphValidationTests
{
    [Fact]
    public void Parse_ReportsDuplicateTextureNames()
    {
        const string source = """
Texture2D resultTexture; // [PassTexture]
Texture2D resultTexture; // [PassTexture]
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=resultTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return resultTexture.Load(int3(0, 0, 0));
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.DuplicatePassTextureName);
    }

    [Fact]
    public void Parse_ReportsDuplicateEntryPoints()
    {
        const string source = """
Texture2D firstTexture; // [PassTexture]
Texture2D secondTexture; // [PassTexture]
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=firstTexture)]
{
    return 0.0;
}
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=secondTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.DuplicatePassEntryPoint);
    }

    [Fact]
    public void Parse_ReportsUnknownOutputTexture()
    {
        const string source = """
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=missingTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.UnknownPassOutput);
    }

    [Fact]
    public void Parse_ReportsDuplicateOutputProducers()
    {
        const string source = """
Texture2D resultTexture; // [PassTexture]
float4 BuildFirst(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=resultTexture)]
{
    return 0.0;
}
float4 BuildSecond(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=resultTexture)]
{
    return 1.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return resultTexture.Load(int3(0, 0, 0));
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.DuplicatePassOutput);
    }

    [Fact]
    public void Parse_ReportsTextureWithoutProducer()
    {
        const string source = """
Texture2D resultTexture; // [PassTexture]
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.PassTextureWithoutProducer);
    }

    [Fact]
    public void Parse_RejectsTransientSelfRead()
    {
        const string source = """
Texture2D resultTexture; // [PassTexture]
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=resultTexture)]
{
    return resultTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return resultTexture.Load(int3(0, 0, 0));
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.InvalidPassDependency);
    }

    [Fact]
    public void Parse_AllowsPersistentPreviousFrameSelfRead()
    {
        const string source = """
Texture2D historyTexture; // [PassTexture(Persistent)]
float4 UpdateHistory(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=historyTexture)]
{
    return historyTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return historyTexture.Load(int3(0, 0, 0));
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Single(graph.Passes);
        Assert.Equal(new[] { "historyTexture" }, graph.Passes[0].ReadTextureNames);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
    }

    [Fact]
    public void Parse_RejectsForwardTransientDependency()
    {
        const string source = """
Texture2D firstTexture; // [PassTexture]
Texture2D laterTexture; // [PassTexture]
float4 BuildFirst(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=firstTexture)]
{
    return laterTexture.Load(int3(0, 0, 0));
}
float4 BuildLater(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=laterTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return firstTexture.Load(int3(0, 0, 0));
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.InvalidPassDependency);
    }

    [Fact]
    public void Parse_AllowsEarlierTransientDependency()
    {
        const string source = """
Texture2D firstTexture; // [PassTexture]
Texture2D secondTexture; // [PassTexture]
float4 BuildFirst(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=firstTexture)]
{
    return 0.0;
}
float4 BuildSecond(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=secondTexture)]
{
    return firstTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return secondTexture.Load(int3(0, 0, 0));
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Equal(new[] { "firstTexture" }, graph.Passes[1].ReadTextureNames);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
    }

    [Fact]
    public void Parse_FinalMainMayReadAnyProducedTexture()
    {
        const string source = """
Texture2D resultTexture; // [PassTexture]
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=resultTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return resultTexture.Load(int3(0, 0, 0));
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        _ = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
    }

    [Fact]
    public void Parse_OutputNamesAreCaseSensitive()
    {
        const string source = """
Texture2D resultTexture; // [PassTexture]
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=ResultTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return 0.0;
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.UnknownPassOutput);
    }

    [Fact]
    public void Parse_ReportsSlotExhaustion()
    {
        StringBuilder source = new();
        for(int slot = 0; slot <= 125; slot++)
            _ = source.AppendLine($"Texture2D userTexture{slot} : register(t{slot});");
        _ = source.AppendLine("Texture2D passTexture; // [PassTexture]");
        _ = source.AppendLine("float4 BuildPass(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=passTexture)]");
        _ = source.AppendLine("{");
        _ = source.AppendLine("    return 0.0;");
        _ = source.AppendLine("}");
        _ = source.AppendLine("float4 main(float4 position : SV_POSITION) : SV_TARGET");
        _ = source.AppendLine("{");
        _ = source.AppendLine("    return 0.0;");
        _ = source.AppendLine("}");
        AssertHasError(source.ToString(), HlsxDiagnosticCodes.PassTextureSlotUnavailable);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Parse_TracksIndirectSelfReadAndPreservesPersistentHistory(bool persistent)
    {
        string annotation = persistent ? "[PassTexture(Persistent)]" : "[PassTexture]";
        string source = $$"""
Texture2D historyTexture; // {{annotation}}
float4 UpdateHistory(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=historyTexture)]
{
    return ReadHistory();
}
float4 ReadHistory()
{
    return ReadTexel();
}
float4 ReadTexel()
{
    return historyTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return historyTexture.Load(int3(0, 0, 0));
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Equal(new[] { "historyTexture" }, Assert.Single(graph.Passes).ReadTextureNames);
        Assert.Equal(!persistent, diagnostics.Any(diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassDependency));
    }

    [Fact]
    public void Parse_RejectsForwardDependencyThroughQualifiedHelper()
    {
        const string source = """
Texture2D firstTexture; // [PassTexture]
Texture2D laterTexture; // [PassTexture]
namespace Reads
{
    float4 Later()
    {
        return laterTexture.Load(int3(0, 0, 0));
    }
}
float4 BuildFirst(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=firstTexture)]
{
    return Reads::Later();
}
float4 BuildLater(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=laterTexture)]
{
    return 0.0;
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return firstTexture.Load(int3(0, 0, 0));
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.InvalidPassDependency);
    }

    [Fact]
    public void Parse_CollectsReachableReadsOnceInDeclarationOrder()
    {
        const string source = """
Texture2D firstTexture; // [PassTexture]
Texture2D secondTexture; // [PassTexture]
Texture2D resultTexture; // [PassTexture]
float4 ReadFirst()
{
    return firstTexture.Load(int3(0, 0, 0));
}
float4 ReadSecond()
{
    return secondTexture.Load(int3(0, 0, 0)) + ReadFirst();
}
float4 Unused()
{
    return resultTexture.Load(int3(0, 0, 0));
}
float4 BuildFirst(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=firstTexture)]
{
    return 0.0;
}
float4 BuildSecond(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=secondTexture)]
{
    return 0.0;
}
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=resultTexture)]
{
    // Unused(); resultTexture.Load(int3(0, 0, 0));
    return ReadSecond() + ReadFirst();
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return resultTexture.Load(int3(0, 0, 0));
}
""";
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Equal(new[] { "firstTexture", "secondTexture" }, graph.Passes[2].ReadTextureNames);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
    }

    [Fact]
    public void Parse_ConservativelyIncludesUnresolvedOverloadReads()
    {
        const string source = """
Texture2D resultTexture; // [PassTexture]
float4 ReadResult(float value)
{
    return resultTexture.Load(int3(0, 0, 0));
}
float4 ReadResult(int value)
{
    return 0.0;
}
float4 BuildResult(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=resultTexture)]
{
    return ReadResult(sin(position.x));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return resultTexture.Load(int3(0, 0, 0));
}
""";
        AssertHasError(source, HlsxDiagnosticCodes.InvalidPassDependency);
    }

    static void AssertHasError(string source, string code)
    {
        List<HlsxDiagnostic> diagnostics = [];
        _ = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == code && diagnostic.Severity == HlsxDiagnosticSeverity.Error);
    }
}
