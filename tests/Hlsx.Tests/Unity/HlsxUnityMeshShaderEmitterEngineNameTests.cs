using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxSourceIdentifierRewriterEngineNameTests
{
    [Theory]
    [InlineData("float x = Time;", "Time")]
    [InlineData("float x = Size.x;", "Size")]
    [InlineData("float x = mouse.xy;", "mouse")]
    public void SourceReferencesName_MatchesPlainAndSwizzledNames(string source, string name)
    {
        Assert.True(HlsxSourceIdentifierRewriter.SourceReferencesName(source, name));
    }

    [Theory]
    [InlineData("float x = cpuSelf;", "_cpu")]
    [InlineData("float x = cpu2;", "_cpu")]
    [InlineData("float x = mytime;", "Time")]
    [InlineData("float x = state.time;", "Time")]
    [InlineData("float x = state . time;", "Time")]
    public void SourceReferencesName_DoesNotMatchPartialsOrStructMembers(string source, string name)
    {
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesName(source, name));
    }

    [Theory]
    [InlineData("float x = Metrics.Cpu;", "Metrics.Cpu")]
    [InlineData("float x = Metrics . Cpu;", "Metrics.Cpu")]
    [InlineData("float x = Metrics.Cpu.Usage;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics . Cpu . Usage;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics\n.\tCpu\r\n.\tUsage;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics.Ram.CommitPeak;", "Metrics.Ram.CommitPeak")]
    [InlineData("float x = Metrics . Ram . Hog0;", "Metrics.Ram.Hog0")]
    public void SourceReferencesPath_MatchesPlainAndDottedPaths(string source, string path)
    {
        Assert.True(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, path));
    }

    [Theory]
    [InlineData("float x = mymetrics.Cpu.Usage;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics.Cpu.UsageFake;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics.Cpu.Usage.extra;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics.Cpu2.Usage;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics.Cpu.Usage2;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics_cpu_usage;", "Metrics.Cpu.Usage")]
    [InlineData("float x = Metrics.Cpuusage;", "Metrics.Cpu.Usage")]
    public void SourceReferencesPath_DoesNotMatchPartialsOrDeeperPaths(string source, string path)
    {
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, path));
    }

    [Fact]
    public void ReplacePath_ReplacesNestedPath()
    {
        string source = "float x = Metrics.Cpu.Usage + Metrics . Cpu . Usage;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_HlsxCpu");

        Assert.Equal("float x = _HlsxCpu + _HlsxCpu;", result);
    }

    [Fact]
    public void ReplacePath_DoesNotReplacePartialNestedPaths()
    {
        string source = "float a = Metrics.Cpu.UsageFake; float b = mymetrics.Cpu.Usage; float c = Metrics.Cpu.Usage; float d = Metrics.Cpu.Usage.extra;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_HlsxCpu");

        Assert.Contains("Metrics.Cpu.UsageFake", result);
        Assert.Contains("mymetrics.Cpu.Usage", result);
        Assert.Contains("float c = _HlsxCpu;", result);
        Assert.Contains("Metrics.Cpu.Usage.extra", result);
    }

    [Fact]
    public void ReplacePath_DoesNotReplaceNonMatchingCase()
    {
        const string source = "float x = MetrICS . CPU . USAGE;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, "Metrics.Cpu.Usage", "_HlsxCpu");

        Assert.Equal(source, result);
    }

    [Fact]
    public void ReplaceName_ReplacesPlainNameAndSwizzle()
    {
        string source = "float2 uv = Size.xy + Size;";
        string result = HlsxSourceIdentifierRewriter.ReplaceName(source, "Size", "_HlsxSize");

        Assert.Equal("float2 uv = _HlsxSize.xy + _HlsxSize;", result);
    }

    [Fact]
    public void ReplaceName_DoesNotReplaceStructMember()
    {
        string source = "float2 uv = state.Size + state . Size + Size;";
        string result = HlsxSourceIdentifierRewriter.ReplaceName(source, "Size", "_HlsxSize");

        Assert.Equal("float2 uv = state.Size + state . Size + _HlsxSize;", result);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("Metrics.")]
    [InlineData(".Cpu")]
    [InlineData("Metrics..Cpu")]
    [InlineData("Metrics.123cpu")]
    [InlineData("Metrics.Cpu-usage")]
    public void SourceReferencesPath_InvalidPathsReturnFalse(string path)
    {
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath("float x = Metrics.Cpu.Usage;", path));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("Metrics.")]
    [InlineData(".Cpu")]
    [InlineData("Metrics..Cpu")]
    [InlineData("Metrics.123cpu")]
    [InlineData("Metrics.Cpu-usage")]
    public void ReplacePath_InvalidPathsLeaveSourceUnchanged(string path)
    {
        string source = "float x = Metrics.Cpu.Usage;";
        string result = HlsxSourceIdentifierRewriter.ReplacePath(source, path, "_HlsxCpu");

        Assert.Equal(source, result);
    }
}