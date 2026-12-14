using Hlsx.Language.AutoParams;
using Xunit;
namespace Hlsx.Tests.AutoParams;
public sealed class HlsxAudioRuntimeApiTests
{
    [Theory]
    [InlineData("Audio.Available", GlobalParamId.AudioAvailable, "uint")]
    [InlineData("Audio.Volume", GlobalParamId.AudioVolume, "float")]
    [InlineData("Audio.MaxVolume", GlobalParamId.AudioMaxVolume, "float")]
    [InlineData("Audio.Muted", GlobalParamId.AudioMuted, "uint")]
    [InlineData("Audio.Bass", GlobalParamId.AudioBass, "float")]
    [InlineData("Audio.Mid", GlobalParamId.AudioMid, "float")]
    [InlineData("Audio.Treble", GlobalParamId.AudioTreble, "float")]
    [InlineData("Audio.SampleRate", GlobalParamId.AudioSampleRate, "uint")]
    [InlineData("Audio.BinCount", GlobalParamId.AudioBinCount, "uint")]
    [InlineData("Audio.Nyquist", GlobalParamId.AudioNyquist, "float")]
    public void AudioGlobals_AreRegistered(string path, GlobalParamId id, string type)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec spec));
        Assert.Equal(id, spec.Id);
        Assert.Equal(type, spec.HlslType);
        Assert.Equal(HlsxRuntimeMetricMask.Audio, spec.RuntimeMetricMask);
    }
    [Fact]
    public void SpectrumFunctions_InjectOnlyPrivateSpectrumBinding()
    {
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Audio.Bar(0u, 32u).xxxx; }";
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        Assert.True(result.RequiresAudioRuntime);
        Assert.True((result.RequiredMetricMask & HlsxRuntimeMetricMask.Audio) != 0);
        Assert.Contains("register(t127)", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("register(t125)", result.Source, StringComparison.Ordinal);
        Assert.Contains("register(s15)", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Audio_Bar(0u, 32u)", result.Source, StringComparison.Ordinal);
        Assert.Contains("_audioMaxVolume", result.Source, StringComparison.Ordinal);
        Assert.Contains("_audioMuted", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Audio.Bar", result.Source, StringComparison.Ordinal);
    }
    [Fact]
    public void Wave_InjectsOnlyPrivateTimeDomainBinding()
    {
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Audio.Wave(31u, 64u).xxxx; }";
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        Assert.True(result.RequiresAudioRuntime);
        Assert.Contains("register(t125)", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("register(t127)", result.Source, StringComparison.Ordinal);
        Assert.Contains("register(s15)", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Audio_Wave(31u, 64u)", result.Source, StringComparison.Ordinal);
        Assert.Contains("clamp(sample * endpointScale, -1.0, 1.0)", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Audio.Wave", result.Source, StringComparison.Ordinal);
    }
    [Fact]
    public void WaveAndSpectrum_InjectBothPrivateTexturesAndOneSharedSampler()
    {
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return (Audio.Wave(0u, 64u) + Audio.Bar(0u, 16u)).xxxx; }";
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        Assert.Equal(1, Count(result.Source, "register(t125)"));
        Assert.Equal(1, Count(result.Source, "register(t127)"));
        Assert.Equal(1, Count(result.Source, "register(s15)"));
    }
    [Theory]
    [InlineData("Audio.Sample(0.5)")]
    [InlineData("Audio.SampleHz(60.0)")]
    [InlineData("Audio.SampleBand(20.0, 250.0)")]
    [InlineData("Audio.SampleBand(20.0, 250.0, 12u)")]
    [InlineData("Audio.Bar(0u, 32u)")]
    [InlineData("Audio.Wave(0u, 256u)")]
    public void AudioFunctions_RequestEveryInjectedHelperGlobal(string expression)
    {
        string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return " + expression + ".xxxx; }";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.Contains(GlobalParamId.AudioAvailable, usage.ReferencedGlobalIds);
        Assert.Contains(GlobalParamId.AudioMaxVolume, usage.ReferencedGlobalIds);
        Assert.Contains(GlobalParamId.AudioMuted, usage.ReferencedGlobalIds);
        Assert.Contains(GlobalParamId.AudioBinCount, usage.ReferencedGlobalIds);
        Assert.Contains(GlobalParamId.AudioNyquist, usage.ReferencedGlobalIds);
    }
    [Fact]
    public void AudioPropertyOnly_DoesNotRequestSpectrumHelperGlobals()
    {
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Audio.Volume.xxxx; }";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.Contains(GlobalParamId.AudioVolume, usage.ReferencedGlobalIds);
        Assert.DoesNotContain(GlobalParamId.AudioBinCount, usage.ReferencedGlobalIds);
        Assert.DoesNotContain(GlobalParamId.AudioNyquist, usage.ReferencedGlobalIds);
    }
    [Fact]
    public void AudioPropertyScalarSwizzle_IsDetectedAndRewritten()
    {
        const string source = "float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Audio.Volume.xxxx; }";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        Assert.Contains(GlobalParamId.AudioVolume, usage.ReferencedGlobalIds);
        Assert.Contains("_audioVolume.xxxx", backend.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Audio.Volume", backend.Source, StringComparison.Ordinal);
    }
    [Theory]
    [InlineData("Texture2D tex : register(t125);")]
    [InlineData("Texture2D tex : register(t127);")]
    [InlineData("SamplerState sampler : register(s15);")]
    public void ScalarAudioRuntime_RejectsEveryPrivateAudioBinding(string declaration)
    {
        string source = declaration + " float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Audio.Volume.xxxx; }";
        Assert.Throws<InvalidOperationException>(() => HlsxBackendSourceTransform.ForFlatStorageBackend(source));
    }
    [Theory]
    [InlineData("Texture2D tex : register(t125);")]
    [InlineData("Texture2D tex : register(t127);")]
    [InlineData("SamplerState sampler : register(s15);")]
    public void PrivateAudioSlots_RemainAvailableWhenAudioRuntimeIsNotUsed(string declaration)
    {
        string source = declaration + " float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 1.0.xxxx; }";
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        Assert.Contains(declaration, result.Source, StringComparison.Ordinal);
        Assert.False(result.RequiresAudioRuntime);
    }
    [Fact]
    public void SpectrumFunctions_RejectReservedSpectrumResourceSlot()
    {
        const string source = "Texture2D tex : register(t127); float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Audio.Sample(0.5).xxxx; }";
        Assert.Throws<InvalidOperationException>(() => HlsxBackendSourceTransform.ForFlatStorageBackend(source));
    }
    [Fact]
    public void Wave_RejectsReservedWaveformResourceSlot()
    {
        const string source = "Texture2D tex : register(t125); float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Audio.Wave(0u, 256u).xxxx; }";
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => HlsxBackendSourceTransform.ForFlatStorageBackend(source));
        Assert.Contains("Audio.Wave", error.Message, StringComparison.Ordinal);
        Assert.Contains("t125", error.Message, StringComparison.Ordinal);
    }
    [Fact]
    public void ReservedBindingMention_InComment_DoesNotBlockAudioFunctions()
    {
        const string source = "// register(t127) and register(t125) are reserved internally.\nfloat4 main(float4 pos : SV_POSITION) : SV_TARGET { return (Audio.Sample(0.5) + Audio.Wave(0u, 64u)).xxxx; }";
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);
        Assert.Contains("Hlsx_Audio_Sample(0.5)", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Audio_Wave(0u, 64u)", result.Source, StringComparison.Ordinal);
    }
    [Fact]
    public void Wave_RegistersSignedOldestToNewestContract()
    {
        Assert.Equal("float Audio.Wave(uint index, uint count)", HlsxRuntimeAudioFunctionRegistry.Wave.Signature);
        Assert.Contains("-1 to 1", HlsxRuntimeAudioFunctionRegistry.Wave.Documentation.Range, StringComparison.Ordinal);
        Assert.Contains("oldest", HlsxRuntimeAudioFunctionRegistry.Wave.Documentation.Range, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("newest", HlsxRuntimeAudioFunctionRegistry.Wave.Documentation.Range, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(HlsxRuntimeAudioFunctionRegistry.Wave, HlsxRuntimeAudioFunctionRegistry.All);
    }
    [Fact]
    public void SampleBand_Overloads_PreserveRequiredPrefix()
    {
        Assert.Contains(HlsxRuntimeAudioFunctionRegistry.All, x => x.Signature == "float Audio.SampleBand(float hzMin, float hzMax)");
        Assert.Contains(HlsxRuntimeAudioFunctionRegistry.All, x => x.Signature == "float Audio.SampleBand(float hzMin, float hzMax, uint sampleCount)");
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
