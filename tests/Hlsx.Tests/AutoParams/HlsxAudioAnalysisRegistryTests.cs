using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxAudioAnalysisRegistryTests
{
    [Theory]
    [InlineData("Audio.Rms", "float", HlsxValueDomain.Normalized)]
    [InlineData("Audio.Peak", "float", HlsxValueDomain.Normalized)]
    [InlineData("Audio.SpectralCentroid", "float", HlsxValueDomain.Normalized)]
    [InlineData("Audio.SpectralCentroidHz", "float", HlsxValueDomain.Frequency)]
    [InlineData("Audio.Flux", "float", HlsxValueDomain.Normalized)]
    public void FinalAudioAnalysisValues_AreRegistered(string path, string type, HlsxValueDomain domain)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec spec));
        Assert.Equal(type, spec.HlslType);
        Assert.Equal(domain, spec.ValueDomain);
        Assert.True((spec.RuntimeMetricMask & HlsxRuntimeMetricMask.Audio) != 0);
    }

    [Fact]
    public void AudioAnalysisValues_AreTypedGlobalKeys()
    {
        Assert.Equal(GlobalParamId.AudioRms, HlsxGlobalKeys.AudioRms.Id);
        Assert.Equal(GlobalParamId.AudioPeak, HlsxGlobalKeys.AudioPeak.Id);
        Assert.Equal(GlobalParamId.AudioSpectralCentroid, HlsxGlobalKeys.AudioSpectralCentroid.Id);
        Assert.Equal(GlobalParamId.AudioSpectralCentroidHz, HlsxGlobalKeys.AudioSpectralCentroidHz.Id);
        Assert.Equal(GlobalParamId.AudioFlux, HlsxGlobalKeys.AudioFlux.Id);
    }
}
