using Hlsx.Language.AutoParams;
using Hlsx.Language.Documentation;
using Xunit;
namespace Hlsx.Tests.AutoParams;
public sealed class HlsxAudioPresentationApiTests
{
    [Fact]
    public void PresentationApi_RegistersDeterministicAndAdaptiveLayers()
    {
        Assert.Contains(HlsxRuntimeAudioFunctionRegistry.All, x => x.Signature == "float Audio.BarDb(uint index, uint count)");
        Assert.Contains(HlsxRuntimeAudioFunctionRegistry.All, x => x.Signature == "float Audio.BarDb(uint index, uint count, float floorDb, float ceilingDb)");
        Assert.Contains(HlsxRuntimeAudioFunctionRegistry.All, x => x.Signature == "float Audio.VisualBar(uint index, uint count)");
        Assert.Contains("deterministic", HlsxRuntimeAudioFunctionRegistry.BarDb.Documentation.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("shared", HlsxRuntimeAudioFunctionRegistry.VisualBar.Documentation.Summary, StringComparison.OrdinalIgnoreCase);
    }
    [Fact]
    public void VisualGain_IsRuntimeOnlyStorageForVisualBar()
    {
        string removedPath = "Audio" + ".VisualGain";
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec(removedPath, out _));
        Assert.DoesNotContain(removedPath, ShaderGlobalParamRegistry.ShaderPaths);
        Assert.DoesNotContain(ShaderGlobalParamRegistry.Audio, spec => spec.Id == GlobalParamId.AudioVisualGain);
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.AudioVisualGain, out GlobalParamSpec spec));
        Assert.Equal("", spec.ShaderPath);
        Assert.Equal("_audioVisualGain", spec.Name);
        Assert.Equal("float", spec.HlslType);
        Assert.Equal(HlsxRuntimeMetricMask.Audio, spec.RuntimeMetricMask);
        Assert.Equal(GlobalParamId.AudioVisualGain, HlsxGlobalKeys.AudioVisualGain.Id);
        Assert.False(ShaderPreviewParamValueProvider.TryGetEditorPreviewValue(removedPath, 0f, 0u, default, default, out _));
        Assert.True(ShaderGlobalParamRegistry.Layout.OffsetOf(spec.Name) > ShaderGlobalParamRegistry.Layout.OffsetOf(ShaderGlobalParamRegistry.StorageName(GlobalParamId.AudioChannelCount)));
    }
    [Fact]
    public void AnalyticalBar_RemainsLinearDeterministicAndNonAdaptive()
    {
        Assert.Equal("float Audio.Bar(uint index, uint count)", HlsxRuntimeAudioFunctionRegistry.Bar.Signature);
        Assert.Contains("deterministic", HlsxRuntimeAudioFunctionRegistry.Bar.Documentation.Range, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("return Hlsx_Audio_SampleBand(lowHz, upperHz, 4u);", HlsxRuntimeAudioFunctionRegistry.RuntimeHlsl, StringComparison.Ordinal);
        int barStart = HlsxRuntimeAudioFunctionRegistry.RuntimeHlsl.IndexOf("float Hlsx_Audio_Bar(uint index, uint count)", StringComparison.Ordinal);
        int barEnd = HlsxRuntimeAudioFunctionRegistry.RuntimeHlsl.IndexOf("float Hlsx_Audio_AmplitudeToDbNormalized", StringComparison.Ordinal);
        Assert.True(barStart >= 0 && barEnd > barStart);
        Assert.DoesNotContain("_audioVisualGain", HlsxRuntimeAudioFunctionRegistry.RuntimeHlsl.Substring(barStart, barEnd - barStart), StringComparison.Ordinal);
    }
    [Fact]
    public void PresentationFunctions_RewriteToPrivateHelpersAndRequestSharedGain()
    {
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { float a = Audio.BarDb(0u, 32u); float b = Audio.BarDb(1u, 32u, -80.0, -3.0); float c = Audio.VisualBar(2u, 32u); return (a + b + c).xxxx; }";
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.Contains("Hlsx_Audio_BarDb(0u, 32u)", backend.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Audio_BarDb(1u, 32u, -80.0, -3.0)", backend.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Audio_VisualBar(2u, 32u)", backend.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Audio.BarDb", backend.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Audio.VisualBar", backend.Source, StringComparison.Ordinal);
        Assert.Contains(GlobalParamId.AudioVisualGain, usage.ReferencedGlobalIds);
        Assert.Contains("_audioVisualGain", backend.Source, StringComparison.Ordinal);
    }
    [Fact]
    public void VisualBar_RejectsThePrivateSpectrumBindingSlots()
    {
        const string source = "Texture2D tex : register(t127); float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Audio.VisualBar(0u, 32u).xxxx; }";
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => HlsxBackendSourceTransform.ForFlatStorageBackend(source));
        Assert.Contains("Audio.VisualBar", error.Message, StringComparison.Ordinal);
    }
    [Fact]
    public void RuntimeHlsl_UsesDocumentedMappingWithoutPerFrameMaximumNormalization()
    {
        string hlsl = HlsxRuntimeAudioFunctionRegistry.RuntimeHlsl;
        Assert.Contains("Hlsx_Audio_BarDb(index, count, -72.0, -6.0)", hlsl, StringComparison.Ordinal);
        Assert.Contains("min(floorDb, ceilingDb)", hlsl, StringComparison.Ordinal);
        Assert.Contains("max(0.001, maximumDb - minimumDb)", hlsl, StringComparison.Ordinal);
        Assert.Contains("lerp(0.72, 1.55, normalized)", hlsl, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Audio_SoftLimit01", hlsl, StringComparison.Ordinal);
        Assert.DoesNotContain("maximumBarThisFrame", hlsl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("maximumSpectrumThisFrame", hlsl, StringComparison.OrdinalIgnoreCase);
    }
}
