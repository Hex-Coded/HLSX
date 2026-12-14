using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class HlsxBareTimeContractTests
{
    [Fact]
    public void Registry_ExposesTimeAsValueAndNamespaceRoot()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec("Time", out GlobalParamSpec time));
        Assert.Equal(GlobalParamId.Time, time.Id);
        Assert.Equal("_time", time.Name);
        Assert.Equal("float", time.HlslType);

        Assert.True(HlsxEngineValuePaths.IsEngineValuePath("Time"));
        Assert.True(HlsxEngineValuePaths.IsEngineValuePathPrefix("Time"));

        Assert.Equal("Time", HlsxEngineValuePaths.GetGroupPath("Time"));
        Assert.Equal("Time", HlsxEngineValuePaths.GetGroupPath("_time"));
    }

    [Fact]
    public void Rewriter_RewritesTimeValueAndTimeMembersIndependently()
    {
        const string source = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float a = Time;
    float b = Time.Dt;
    float c = Time.Frame;
    float d = Time.Fps;

    return float4(a + b + c + d, 0.0, 0.0, 1.0);
}
""";

        string rewritten = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Contains("float a = _time;", rewritten, StringComparison.Ordinal);
        Assert.Contains("float b = _dt;", rewritten, StringComparison.Ordinal);
        Assert.Contains("float c = _frame;", rewritten, StringComparison.Ordinal);
        Assert.Contains("float d = _fps;", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void Rewriter_DoesNotRewriteTimeWhenItIsAnotherObjectsMember()
    {
        const string source = "float value = state.Time;";

        string rewritten = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source);

        Assert.Equal(source, rewritten);
    }

    [Fact]
    public void UsageIndex_DistinguishesTimeValueFromTimeDt()
    {
        HlsxSourceUsageIndex timeUsage = HlsxSourceUsageIndex.Build("float value = Time;");

        Assert.True(timeUsage.ReferencesGlobal(GlobalParamId.Time));
        Assert.False(timeUsage.ReferencesGlobal(GlobalParamId.Dt));
        Assert.True(timeUsage.RequiresContinuousRendering);

        HlsxSourceUsageIndex dtUsage = HlsxSourceUsageIndex.Build("float value = Time.Dt;");

        Assert.False(dtUsage.ReferencesGlobal(GlobalParamId.Time));
        Assert.True(dtUsage.ReferencesGlobal(GlobalParamId.Dt));
        Assert.True(dtUsage.RequiresContinuousRendering);
    }

    [Theory]
    [InlineData("Time.T")]
    [InlineData("Time" + ".Sin")]
    [InlineData("Time" + ".Cos")]
    public void RemovedTimeConveniencePaths_AreNeitherRegisteredNorRewritten(string removedPath)
    {
        string source = "float value = " + removedPath + ";";

        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec(removedPath, out _));
        Assert.False(HlsxEngineValuePaths.IsEngineValuePath(removedPath));
        Assert.Equal(source, HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source));
    }

    [Fact]
    public void Analyzer_RejectsUserParameterNamedTime()
    {
        const string source = """
cbuffer ShaderParams : register(b0)
{
    float Time = 0.0;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(Time, 0.0, 0.0, 1.0);
}
""";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);

        Assert.Contains(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.ReservedBuiltinName);
    }
}