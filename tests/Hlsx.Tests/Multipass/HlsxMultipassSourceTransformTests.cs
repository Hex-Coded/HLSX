
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Multipass;

namespace Hlsx.Language.Tests.Multipass;

public sealed class HlsxMultipassSourceTransformTests
{
    [Fact]
    public void RewritePassTextureRegisters_InsertsAssignedPrivateSlots()
    {
        const string source = """
Texture2D firstTexture; // [PassTexture]
Texture2D secondTexture; // [PassTexture(Persistent)]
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
        HlsxPassGraph graph = ParseValid(source);
        string rewritten = HlsxMultipassSourceTransform.RewritePassTextureRegisters(source, graph);
        Assert.Contains("Texture2D firstTexture : register(t124); // [PassTexture]", rewritten, StringComparison.Ordinal);
        Assert.Contains("Texture2D secondTexture : register(t123); // [PassTexture(Persistent)]", rewritten, StringComparison.Ordinal);
        Assert.Contains("// [Pass(Output=firstTexture)]", rewritten, StringComparison.Ordinal);
        Assert.Contains("// [Pass(Output=secondTexture)]", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void RewritePassTextureRegisters_PreservesExplicitUserBindings()
    {
        const string source = """
Texture2D userTexture : register(t125);
Texture2D passTexture; // [PassTexture]
float4 BuildPass(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=passTexture)]
{
    return userTexture.Load(int3(0, 0, 0));
}
float4 main(float4 position : SV_POSITION) : SV_TARGET
{
    return passTexture.Load(int3(0, 0, 0));
}
""";
        HlsxPassGraph graph = ParseValid(source);
        string rewritten = HlsxMultipassSourceTransform.RewritePassTextureRegisters(source, graph);
        Assert.Contains("Texture2D userTexture : register(t125);", rewritten, StringComparison.Ordinal);
        Assert.Contains("Texture2D passTexture : register(t124);", rewritten, StringComparison.Ordinal);
        Assert.Equal(1, Count(rewritten, "register(t125)"));
        Assert.Equal(1, Count(rewritten, "register(t124)"));
    }

    [Fact]
    public void RewritePassTextureRegisters_EmptyOrNullGraphLeavesSourceUnchanged()
    {
        const string source = "float4 main(float4 position : SV_POSITION) : SV_TARGET { return 0.0; }";
        Assert.Equal(source, HlsxMultipassSourceTransform.RewritePassTextureRegisters(source, HlsxPassGraph.Empty));
        Assert.Equal(source, HlsxMultipassSourceTransform.RewritePassTextureRegisters(source, null));
    }

    [Fact]
    public void RewritePassTextureRegisters_DoesNotRewriteCommentedDeclarations()
    {
        const string source = """
// Texture2D oldTexture; // [PassTexture]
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
        HlsxPassGraph graph = ParseValid(source);
        string rewritten = HlsxMultipassSourceTransform.RewritePassTextureRegisters(source, graph);
        Assert.Contains("// Texture2D oldTexture; // [PassTexture]", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("oldTexture : register", rewritten, StringComparison.Ordinal);
        Assert.Contains("Texture2D passTexture : register(t124);", rewritten, StringComparison.Ordinal);
    }

    static HlsxPassGraph ParseValid(string source)
    {
        List<HlsxDiagnostic> diagnostics = [];
        HlsxPassGraph graph = HlsxPassGraphParser.Parse(source, diagnostics);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);
        return graph;
    }

    static int Count(string source, string value)
    {
        int count = 0;
        int index = 0;
        while((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }
}
