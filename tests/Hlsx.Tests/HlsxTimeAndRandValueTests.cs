using System.Linq;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Diagnostics;
using Xunit;

namespace Hlsx.Tests;

// The framework's two canonical mechanisms, now covering the new namespaces:
// values ride the Metrics-style path pipeline (specs with dotted shader
// paths), functions ride the Math-style stdlib pipeline. No third system.
public class HlsxTimeAndRandValueTests
{
    [Fact]
    public void TimePaths_ResolveInjectAndFlagFeatures()
    {
        const string shader = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return float4(Time, Time.Dt, Time.Frame, Time.Fps); }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        Assert.True(doc.Features.UsesTime);
        // Injected implicit params keep their flat storage names.
        foreach(string storage in new[] { "_time", "_dt", "_frame", "_fps" })
            Assert.Contains(doc.Parameters, p => p.Name == storage && p.IsAutomatic);
    }

    [Fact]
    public void DirectSinAndCosOfTime_UseOnlyTheScalarTimeGlobal()
    {
        const string shader = "float4 main(float4 p : SV_POSITION) : SV_TARGET { float wave = sin(Time) + cos(Time * 0.5); return p * wave; }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        Assert.True(doc.Features.UsesTime);
        Assert.Contains(doc.Parameters, p => p.Name == "_time" && p.Type == "float" && p.IsAutomatic);
        Assert.DoesNotContain(doc.Parameters, p => p.Type == "float4" && p.IsAutomatic);
    }

    [Fact]
    public void ScalarPaths_StayStrict_AboutTrailingMembers()
    {
        // Vector values allow swizzles; scalar paths must not treat a longer
        // dotted chain as a reference (pinned for Metrics by the golden
        // tests; pinned here for the new scalar Time value).
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(
            "float4 main() : SV_TARGET { return Time.something; }");
        Assert.False(usage.ReferencesGlobal(GlobalParamId.Time));
    }

    [Fact]
    public void FlatStorageRewrite_MapsTimeAndRandPathsToStorageNames()
    {
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(
            "float a = Time + Rand.Global; float b = sin(Time); float c = Rand.Widget;");
        Assert.Equal("float a = _time + _randomG; float b = sin(_time); float c = _randomW;", backend.Source);
    }

    [Fact]
    public void RandWidget_IsADrawPath_AndInjectsTheDrawParam()
    {
        const string shader = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return Rand.Widget + Rand.Global; }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        Assert.Contains(doc.Parameters, p => p.Name == "_randomW" && p.Role == Hlsx.Language.Materials.ShaderParamRole.Draw);
        Assert.Contains(doc.Parameters, p => p.Name == "_randomG" && p.Role == Hlsx.Language.Materials.ShaderParamRole.Global);
    }

    [Fact]
    public void BareStorageNames_AreNoLongerReferences_ButStayReservedAsDeclarations()
    {
        // Hard rename: bare 'time' in code is not a global reference anymore...
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(
            "float4 main() : SV_TARGET { return time; }");
        Assert.False(usage.ReferencesGlobal(GlobalParamId.Time));
        // ...but declaring it (or any flat storage name, like a Metric's) is
        // still an error because the injected cbuffer field would collide.
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(
            "cbuffer P : register(b0) { float _cpu; };\nfloat4 main(float4 p : SV_POSITION) : SV_TARGET { return _cpu; }");
        Assert.Contains(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.ReservedBuiltinName);
    }
}

