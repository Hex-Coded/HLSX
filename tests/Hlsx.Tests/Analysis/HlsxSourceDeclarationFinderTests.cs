using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.Analysis;

public sealed class HlsxSourceDeclarationFinderTests
{
    // Corrected replacements for the three half-swept tests. The rule applied:
    // FindNameIndex / ReplacePath arguments and expectations must agree on WHICH
    // side of the rename they sit — source identifiers stay as written in the
    // source, replacement targets are the underscore-prefixed backing names.

    [Fact]
    public void FindNameIndex_MatchesExactIdentifierOnly()
    {
        // FindNameIndex locates a literal identifier as written in source.
        // The declared identifier here is 'cpu' (a legal USER name now);
        // '_cpu' is the backing field and does not appear in this source.
        string source = """
float cpuFake;
float cpu;
float mycpu;
""";
        int index = HlsxSourceDeclarationFinder.FindNameIndex(source, "cpu");
        Assert.True(index >= 0);
        Assert.Equal(source.IndexOf("cpu;", StringComparison.Ordinal), index);

        // And the backing name is genuinely absent.
        Assert.Equal(-1, HlsxSourceDeclarationFinder.FindNameIndex(source, "_cpu"));
    }

    [Fact]
    public void ReplacePath_DoesNotRewriteLongerMemberPath()
    {
        string source = """
float a = Metrics.Cpu.Usage;
float b = Metrics.Cpu.Usage.extra;
float c = Metrics.Cpu.UsageExtra;
""";
        // The replacement is the backing name, so the expectation is too.
        string rewritten = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_cpu");
        Assert.Contains("float a = _cpu;", rewritten);
        Assert.Contains("Metrics.Cpu.Usage.extra", rewritten);
        Assert.Contains("Metrics.Cpu.UsageExtra", rewritten);
    }

 

    [Fact]
    public void FindParameterDeclarationIndex_FindsScalarAndVectorParameterDeclarations()
    {
        string source = """
cbuffer Params : register(b0)
{
    float amount;
    float2 offset;
};
""";

        Assert.True(HlsxSourceDeclarationFinder.FindParameterDeclarationIndex(source, "amount") >= 0);
        Assert.True(HlsxSourceDeclarationFinder.FindParameterDeclarationIndex(source, "offset") >= 0);
        Assert.Equal(-1, HlsxSourceDeclarationFinder.FindParameterDeclarationIndex(source, "amountExtra"));
    }

    [Fact]
    public void FindResourceDeclarationIndex_FindsTextureDeclarations()
    {
        string source = """
Texture2D tex : register(t0);
TextureCube sky : register(t1);
RWTexture2D<float4> target : register(u0);
""";

        Assert.True(HlsxSourceDeclarationFinder.FindResourceDeclarationIndex(source, "tex") >= 0);
        Assert.True(HlsxSourceDeclarationFinder.FindResourceDeclarationIndex(source, "sky") >= 0);
        Assert.True(HlsxSourceDeclarationFinder.FindResourceDeclarationIndex(source, "target") >= 0);
        Assert.Equal(-1, HlsxSourceDeclarationFinder.FindResourceDeclarationIndex(source, "texExtra"));
    }

    [Fact]
    public void FindTextureRegisterIndex_FindsExactTextureSlot()
    {
        string source = """
Texture2D a : register(t10);
Texture2D b : register(t1);
""";

        int index = HlsxSourceDeclarationFinder.FindTextureRegisterIndex(source, 1);

        Assert.True(index >= 0);
        Assert.Equal(source.IndexOf("t1)", StringComparison.Ordinal), index);
    }

    [Fact]
    public void FindTextureRegisterIndex_DoesNotMatchSlotPrefix()
    {
        string source = """
Texture2D a : register(t10);
""";

        Assert.Equal(-1, HlsxSourceDeclarationFinder.FindTextureRegisterIndex(source, 1));
    }

    [Fact]
    public void FindSamplerAndCBufferRegisterIndex_FindExpectedSlots()
    {
        string source = """
SamplerState samp : register(s0);

cbuffer Params : register(b3)
{
    float amount;
};
""";

        Assert.True(HlsxSourceDeclarationFinder.FindSamplerRegisterIndex(source, 0) >= 0);
        Assert.True(HlsxSourceDeclarationFinder.FindCBufferRegisterIndex(source, 3) >= 0);
    }
}