using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxSourceIdentifierRewriterTests
{
    [Fact]
    public void ReplacePath_IsCaseSensitive()
    {
        const string source = "float x = metrics.cpu.usage;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_cpu");

        Assert.Equal(source, result);
    }

    [Fact]
    public void SourceReferencesPath_IsCaseSensitive()
    {
        Assert.True(HlsxSourceIdentifierRewriter.SourceReferencesPath("float x = Metrics.Cpu.Usage;", "Metrics.Cpu.Usage"));
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath("float x = metrics.cpu.usage;", "Metrics.Cpu.Usage"));
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath("float x = MetrICS.Cpu.USAGE;", "Metrics.Cpu.Usage"));
    }

    [Fact]
    public void ReplaceName_IsCaseSensitive()
    {
        const string source = "float x = Resolution.x;";
        string result = HlsxSourceIdentifierRewriter.ReplaceName(source, "Size", "_Size");

        Assert.Equal(source, result);
    }

    [Fact]
    public void ReplacePath_RewritesNestedMetricPath()
    {
        string source = "float x = Metrics.Cpu.Usage + Metrics.Ram.Self;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_cpu");
        result = HlsxSourceIdentifierRewriter.ReplacePath(result, "Metrics.Ram.Self", "_ramSelf");

        Assert.Equal("float x = _cpu + _ramSelf;", result);
    }

    [Fact]
    public void ReplacePath_AllowsWhitespaceAroundDots()
    {
        string source = "float x = Metrics . Cpu . Usage;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_cpu");

        Assert.Equal("float x = _cpu;", result);
    }

    [Fact]
    public void ReplacePath_DoesNotRewriteTrailingMemberAccess()
    {
        string source = "float x = Metrics.Cpu.Usage.extra + Metrics.Cpu.UsageFake;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_cpu");

        Assert.Equal(source, result);
    }

    [Fact]
    public void ReplacePath_DoesNotRewriteMemberAccessBeforePath()
    {
        string source = "float x = wrapper.Metrics.Cpu.Usage + wrapper . Metrics . Cpu . Usage;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_cpu");

        Assert.Equal(source, result);
    }

    [Fact]
    public void ReplaceName_RewritesPlainIdentifierAndSwizzle()
    {
        string source = "float x = Size.x + Size.y;";
        string result = HlsxSourceIdentifierRewriter.ReplaceName(source, "Size", "_HlsxSize");

        Assert.Equal("float x = _HlsxSize.x + _HlsxSize.y;", result);
    }

    [Fact]
    public void ReplaceName_DoesNotRewriteStructMember()
    {
        string source = "float x = state.Size + state . Size;";
        string result = HlsxSourceIdentifierRewriter.ReplaceName(source, "Size", "_HlsxSize");

        Assert.Equal(source, result);
    }

    [Fact]
    public void SourceReferencesPath_RejectsPartialPaths()
    {
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath("Metrics.Cpu.Usage.extra", "Metrics.Cpu.Usage"));
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath("Metrics.Cpu.UsageFake", "Metrics.Cpu.Usage"));
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath("wrapper.Metrics.Cpu.Usage", "Metrics.Cpu.Usage"));
    }

    [Fact]
    public void SourceReferencesName_AllowsSwizzleButRejectsMemberAccessBefore()
    {
        Assert.True(HlsxSourceIdentifierRewriter.SourceReferencesName("float x = Size.x;", "Size"));
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesName("float x = state.Size;", "Size"));
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesName("float x = state . Size;", "Size"));
    }
}