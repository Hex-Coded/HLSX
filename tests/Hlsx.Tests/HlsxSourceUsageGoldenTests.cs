using System.Linq;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Tests;

// Golden tests for the single-pass source-usage index refactor and the shared
// texture-pattern consolidation. These were written against the pre-refactor
// implementation and must keep passing unchanged after it.
public class HlsxSourceUsageGoldenTests
{
	const string GlobalsAndDrawsShader = @"
cbuffer ShaderParams : register(b0)
{
    float speed = 1.0; // [Range(0,10)]
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float t = Time * speed;
    float2 uv = pos.xy / Size;
    float2 m = Mouse.Position / Size;
    float d = Mouse.Delta.x + Aspect;
    return float4(uv, t, 1.0);
}";

	[Fact]
	public void Analyze_GlobalAndDrawUsage_InjectsReferencedImplicitParameters()
	{
		HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(GlobalsAndDrawsShader);

		AssertAutomaticParameter(doc, ShaderGlobalParamRegistry.StorageName(GlobalParamId.Time), ShaderParamRole.Global);

		AssertAutomaticParameter(doc, ShaderDrawParamRegistry.StorageName(DrawParamId.Resolution), ShaderParamRole.Draw);
		AssertAutomaticParameter(doc, ShaderDrawParamRegistry.StorageName(DrawParamId.MousePosition), ShaderParamRole.Draw);
		AssertAutomaticParameter(doc, ShaderDrawParamRegistry.StorageName(DrawParamId.MouseDelta), ShaderParamRole.Draw);
		AssertAutomaticParameter(doc, ShaderDrawParamRegistry.StorageName(DrawParamId.Aspect), ShaderParamRole.Draw);

		Assert.DoesNotContain(doc.Parameters, p => p.Name == ShaderGlobalParamRegistry.StorageName(GlobalParamId.Fps));
		Assert.DoesNotContain(doc.Parameters, p => p.Name == ShaderDrawParamRegistry.StorageName(DrawParamId.RandomW));

		HlsxParameterSnapshot speed = Assert.Single(doc.Parameters, p => p.Name == "speed");
		Assert.Equal(ShaderParamRole.User, speed.Role);
		Assert.False(speed.IsAutomatic);
	}
	static void AssertAutomaticParameter(HlsxDocument document, string storageName, ShaderParamRole expectedRole)
	{
		HlsxParameterSnapshot parameter = Assert.Single(document.Parameters, p => string.Equals(p.Name, storageName, StringComparison.Ordinal));

		Assert.Equal(expectedRole, parameter.Role);
		Assert.True(parameter.IsAutomatic);
	}

	[Fact]
	public void Analyze_WidgetDrawReferences_SetWidgetAndScrollFeatures()
	{
		const string shader = @"
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(Widget.TimeHovered, Widget.ScrollDelta, 0, 1);
}";

		HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);

		Assert.True(doc.Features.UsesWidgetState);
		Assert.True(doc.Features.UsesScrollState);

		Assert.Contains(doc.Parameters, p => p.Name == "_widgetTimeHovered" && p.Role == ShaderParamRole.Draw && p.IsAutomatic);
		Assert.Contains(doc.Parameters, p => p.Name == "_widgetScrollDelta" && p.Role == ShaderParamRole.Draw && p.IsAutomatic);
	}

	[Fact]
	public void Analyze_LegacyAutoNameDeclaredInB0_IsUserOwned()
	{
		const string shader = @"
cbuffer ShaderParams : register(b0)
{
    float timeHovered;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(timeHovered, 0, 0, 1);
}";

		HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
		HlsxParameterSnapshot parameter = Assert.Single(doc.Parameters, p => p.Name == "timeHovered");

		Assert.Equal(ShaderParamRole.User, parameter.Role);
		Assert.False(parameter.IsAutomatic);
		Assert.False(doc.Features.UsesWidgetState);
		Assert.DoesNotContain(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.ReservedBuiltinName);
	}

	[Fact]
    public void Analyze_GlobalAndDrawUsage_SetsFeatures()
    {
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(GlobalsAndDrawsShader);
        Assert.True(doc.Features.UsesTime);
        Assert.True(doc.Features.UsesResolution);
        Assert.True(doc.Features.UsesMouse);
        Assert.True(doc.Features.UsesMouseDelta);
        Assert.True(doc.Features.UsesScreenState); // via 'Aspect'
        Assert.True(doc.Features.RequiresMouseRuntime);
        Assert.False(doc.Features.UsesDt);
        Assert.False(doc.Features.UsesWidgetState);
        Assert.Equal(HlsxRuntimeMetricMask.None, doc.Features.RuntimeMetrics);
    }

  

    [Fact]
    public void Analyze_MetricPaths_SetRuntimeMetricMask_AndInjectStorageParams()
    {
        const string shader = @"
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float c = Metrics.Cpu.Usage;
    float b = Metrics . Battery . Level;
    return float4(c, b, 0, 1);
}";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);

        Assert.Equal(HlsxRuntimeMetricMask.Cpu | HlsxRuntimeMetricMask.Battery, doc.Features.RuntimeMetrics);
        Assert.True(doc.Features.RequiresRuntimeMetrics);
        Assert.Contains(doc.Parameters, p => p.Name == "_cpu" && p.Role == ShaderParamRole.Global);
        Assert.Contains(doc.Parameters, p => p.Name == "_battery" && p.Role == ShaderParamRole.Global);
    }

    [Fact]
    public void Analyze_CommentOnlyReferences_DoNotCount()
    {
        const string shader = @"
// mentions Time here
/* and Size in a block comment
   plus Metrics.Cpu.Usage */
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(0, 0, 0, 1);
}";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        Assert.False(doc.Features.UsesTime);
        Assert.False(doc.Features.UsesResolution);
        Assert.Equal(HlsxRuntimeMetricMask.None, doc.Features.RuntimeMetrics);
        Assert.DoesNotContain(doc.Parameters, p => p.Name == "_time");
        Assert.DoesNotContain(doc.Parameters, p => p.Name == "_Size");
    }

    [Fact]
    public void Analyze_DeclaredBuiltinName_ErrorsWithoutDoubleInjection()
    {
        const string shader = @"
cbuffer ShaderParams : register(b0)
{
    float _time; // backing field behind Time -> reserved
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(Time, 0, 0, 1);
}";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        HlsxDiagnostic reserved = Assert.Single(
            doc.Diagnostics,
            d => d.Code == HlsxDiagnosticCodes.ReservedBuiltinName);
        Assert.Equal("_time", reserved.TargetName);
        Assert.Equal(HlsxDiagnosticSeverity.Error, reserved.Severity);
        // The declared parameter is kept; no second implicit '_time' is injected.
        Assert.Single(doc.Parameters, p => p.Name == "_time");
        // Body usage still lights up the feature flag.
        Assert.True(doc.Features.UsesTime);
    }

    [Fact]
    public void Analyze_BareStorageWords_AreOrdinaryUserParameters()
    {
        // The whole point of underscore-prefixed backing fields: 'time',
        // 'fps', and 'cpu' are free for users again.
        const string userShader = @"
cbuffer ShaderParams : register(b0)
{
    float time = 0.5; // [Range(0,1)]
    float fps = 30.0;
    float cpu = 0.0;
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(time, fps, cpu, 1);
}";
        HlsxDocument userDoc = HlsxDocumentAnalyzer.Analyze(userShader);
        Assert.DoesNotContain(userDoc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.ReservedBuiltinName);
        Assert.Contains(userDoc.Parameters, p => p.Name == "time" && p.Role == ShaderParamRole.User && !p.IsAutomatic);
        Assert.Contains(userDoc.Parameters, p => p.Name == "fps" && p.Role == ShaderParamRole.User);
        Assert.Contains(userDoc.Parameters, p => p.Name == "cpu" && p.Role == ShaderParamRole.User);
        // Their bare names are NOT engine references anymore.
        Assert.False(userDoc.Features.UsesTime);
        // But the bare DRAW reference forms stay reserved.
        HlsxDocument reservedDoc = HlsxDocumentAnalyzer.Analyze(
            "cbuffer P : register(b0) { float Size; };" + "\n" + "float4 main(float4 p : SV_POSITION) : SV_TARGET { return 0; }");
        Assert.Contains(reservedDoc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.ReservedBuiltinName);
    }

    [Fact]
    public void Analyze_MetricPathPrefixesAndExtensions_DoNotMatch()
    {
        const string shader = @"
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float a = foo.metrics.Cpu.Usage;
    float b = Metrics.Cpu.UsageExtra;
    float c = Metrics.Cpu.Usage.something;
    return float4(a, b, c, 1);
}";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        Assert.Equal(HlsxRuntimeMetricMask.None, doc.Features.RuntimeMetrics);
        Assert.DoesNotContain(doc.Parameters, p => p.Name == "_cpu");
    }

    [Fact]
    public void MaskResolver_AgreesWithAnalyzerFeatures_AcrossCorpus()
    {
        string[] corpus =
        [
            GlobalsAndDrawsShader,
            "float4 main(float4 p : SV_POSITION) : SV_TARGET { return float4(Metrics.Gpu.Usage, Metrics.Net.Up, 0, 1); }",
            "float4 main(float4 p : SV_POSITION) : SV_TARGET { return float4(Metrics.Cpu.Core3, Metrics.Cpu.heat, 0, 1); }",
            "// Metrics.vram.Usage only in a comment\nfloat4 main(float4 p : SV_POSITION) : SV_TARGET { return 0; }",
            "",
        ];
        foreach(string shader in corpus)
        {
            HlsxRuntimeMetricMask fromResolver = HlsxRuntimeMetricMaskResolver.FromSource(shader);
            HlsxRuntimeMetricMask fromAnalyzer = HlsxDocumentAnalyzer.Analyze(shader).Features.RuntimeMetrics;
            Assert.Equal(fromResolver, fromAnalyzer);
        }
    }

    //[Fact]
    //public void FlatStorageBackend_RewritesMetricPaths_AndReportsMask()
    //{
    //    const string shader = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return float4(Metrics.Cpu.Usage, Metrics.Cpu.Heat, 0, 1); }";

    //    HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(shader);

    //    Assert.Contains("_cpu", backend.Source, StringComparison.Ordinal);
    //    Assert.DoesNotContain("Metrics.Cpu.Usage", backend.Source, StringComparison.Ordinal);

    //    Assert.Contains("_heatCpu", backend.Source, StringComparison.Ordinal);
    //    Assert.DoesNotContain("Metrics.Cpu.Heat", backend.Source, StringComparison.Ordinal);

    //    Assert.Equal(HlsxRuntimeMetricMask.Cpu | HlsxRuntimeMetricMask.CpuHeat, backend.RequiredMetricMask);
    //}

    [Fact]
    public void Analyze_EmptySource_ProducesEmptyFeaturesAndNoParameters()
    {
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze("");
        Assert.Empty(doc.Parameters);
        Assert.Empty(doc.Resources);
        Assert.Equal(HlsxRuntimeMetricMask.None, doc.Features.RuntimeMetrics);
        Assert.False(doc.Features.UsesTime);
    }
}

public class HlsxTexturePatternGoldenTests
{
    [Fact]
    public void MediaTexture_IsParsedWithLabel_AndSetsFeatures()
    {
        const string shader = @"
Texture2D albedoTex : register(t0); // [Media(""Cool Texture"")]
SamplerState samp0 : register(s0);
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return albedoTex.Sample(samp0, pos.xy);
}";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        HlsxResourceSnapshot resource = Assert.Single(doc.Resources);
        Assert.Equal("albedoTex", resource.Name);
        Assert.Equal(0, resource.Slot);
        Assert.Equal(ShaderResourceKind.MediaFile, resource.Kind);
        Assert.Equal("Cool Texture", resource.DisplayName);
        Assert.True(doc.Features.UsesMediaTextures);
        Assert.True(doc.Features.RequiresTextureRuntime);
        Assert.False(doc.Features.RequiresAudioRuntime);
    }

    [Fact]
    public void AudioTextures_ResolveKinds_AndDefaultAssetPaths()
    {
        const string shader = @"
Texture2D audioTex : register(t1); // [AudioTexture(""Spectrum"", ""audio/clip.wav"")]
Texture2D liveTex : register(t2); // [LiveAudio(""Live"")]
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        HlsxResourceSnapshot audioFile = Assert.Single(doc.Resources, r => r.Name == "audioTex");
        Assert.Equal(ShaderResourceKind.AudioFile, audioFile.Kind);
        Assert.Equal("audio/clip.wav", audioFile.DefaultAssetPath);
        HlsxResourceSnapshot live = Assert.Single(doc.Resources, r => r.Name == "liveTex");
        Assert.Equal(ShaderResourceKind.LiveAudio, live.Kind);
        Assert.True(doc.Features.UsesAudioFileTexture);
        Assert.True(doc.Features.UsesLiveAudioTexture);
        Assert.True(doc.Features.UsesDefaultAssetPaths);
        Assert.True(doc.Features.RequiresAudioRuntime);
    }

    [Fact]
    public void GenericTextureArguments_AreAccepted()
    {
        const string shader = @"
Texture2D<float4> dataTex : register(t4); // [Media(""Data"")]
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        HlsxResourceSnapshot resource = Assert.Single(doc.Resources);
        Assert.Equal("dataTex", resource.Name);
        Assert.Equal(4, resource.Slot);
    }

    [Fact]
    public void TextureCube_IsNotABindableResource_ButIsStrippedFromUsage()
    {
        const string shader = @"
TextureCube envMap : register(t3); // [Media(""Env"")]
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        // Current, now-explicit contract: only Texture2D declarations bind as resources.
        Assert.Empty(doc.Resources);
        // But the usage cleaner strips ALL texture declaration lines, so the
        // declared name never counts as a "usage" reference.
        string cleaned = HlsxSourceUsageCleaner.RemoveNonUsageSource(shader);
        Assert.DoesNotContain("envMap", cleaned);
        // And the declaration finder still locates it (full texture-type set).
        Assert.True(HlsxSourceDeclarationFinder.FindResourceDeclarationIndex(shader, "envMap") >= 0);
        Assert.True(HlsxSourceDeclarationFinder.FindTextureRegisterIndex(shader, 3) >= 0);
    }

    [Fact]
    public void SamplerDeclarations_AreStrippedFromUsage()
    {
        const string shader = @"
SamplerState mySampler : register(s0);
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";
        string cleaned = HlsxSourceUsageCleaner.RemoveNonUsageSource(shader);
        Assert.DoesNotContain("mySampler", cleaned);
    }

    [Fact]
    public void DuplicateTextureSlot_ProducesWarning()
    {
        const string shader = @"
Texture2D texA : register(t0); // [Media(""A"")]
Texture2D texB : register(t0); // [Media(""B"")]
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        HlsxDiagnostic warning = Assert.Single(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.DuplicateResourceSlot);
        Assert.Equal(HlsxDiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("t0", warning.TargetName);
    }

    [Fact]
    public void EmptyMediaLabel_ProducesWarning()
    {
        const string shader = @"
Texture2D badTex : register(t5); // [Media("""")]
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        HlsxDiagnostic warning = Assert.Single(doc.Diagnostics, d => d.Code == HlsxDiagnosticCodes.EmptyResourceLabel);
        Assert.Equal("badTex", warning.TargetName);
    }

    [Fact]
    public void UntaggedTexture2D_IsNotAResource_AndGetsNoAnnotationDiagnostics()
    {
        const string shader = @"
Texture2D plainTex : register(t6);
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";
        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(shader);
        Assert.Empty(doc.Resources);
        Assert.Empty(doc.Diagnostics);
        Assert.False(doc.Features.RequiresTextureRuntime);
    }

    [Fact]
    public void Unreferenced_global_is_not_reflected()
    {
        string hlsl = """
cbuffer Params : register(b0)
{
    float split = 0.5;
};

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return split.xxxx;
}
""";

        HlsxDocument doc = HlsxDocumentAnalyzer.Analyze(hlsl);

        Assert.DoesNotContain(doc.Parameters, p => p.Name == "_time");
        Assert.False(doc.Features.UsesTime);
    }
}