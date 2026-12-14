using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxRegistryProjectionTests
{
    [Fact]
    public void AudioDefinitions_PreservePublicSignaturesAndHelperDeclarations()
    {
        string[] signatures =
        [
            "float Audio.Sample(float t)",
            "float Audio.SampleHz(float hz)",
            "float Audio.SampleBand(float hzMin, float hzMax)",
            "float Audio.SampleBand(float hzMin, float hzMax, uint sampleCount)",
            "float Audio.Bar(uint index, uint count)",
            "float Audio.BarDb(uint index, uint count)",
            "float Audio.BarDb(uint index, uint count, float floorDb, float ceilingDb)",
            "float Audio.VisualBar(uint index, uint count)",
            "float Audio.Wave(uint index, uint count)"
        ];
        var functions = HlsxRuntimeAudioFunctionRegistry.All;
        Assert.Equal(signatures, functions.Select(spec => spec.Signature));
        foreach(var group in functions.GroupBy(spec => spec.Path))
        {
            Assert.True(HlsxRuntimeAudioFunctionRegistry.TryResolve(group.Key, out var qualified));
            Assert.True(HlsxRuntimeAudioFunctionRegistry.TryResolve(group.First().Name, out var simple));
            Assert.Same(group.First(), qualified);
            Assert.Same(qualified, simple);
            foreach(var spec in group)
            {
                Assert.Equal("Audio." + spec.Name, spec.Path);
                Assert.Equal("Hlsx_Audio_" + spec.Name, spec.HelperName);
                Assert.Contains(spec.ReturnType + " " + spec.HelperName + "(" + string.Join(", ", spec.Parameters) + ")", HlsxRuntimeAudioFunctionRegistry.RuntimeHlsl);
            }
        }
        Assert.False(HlsxRuntimeAudioFunctionRegistry.TryResolve("Audio.sample", out _));
    }

    [Fact]
    public void ParameterProjections_PreserveStorageOrderAndExcludeHiddenPaths()
    {
        var globals = ShaderGlobalParamRegistry.StorageSpecs.Where(spec => !string.IsNullOrWhiteSpace(spec.ShaderPath)).ToArray();
        var draws = ShaderDrawParamRegistry.StorageSpecs.Where(spec => !string.IsNullOrWhiteSpace(spec.ShaderPath)).ToArray();
        Assert.Equal(globals.Select(spec => spec.Id), ShaderGlobalParamRegistry.ShaderSpecs.Select(spec => spec.Id));
        Assert.Equal(draws.Select(spec => spec.Id), ShaderDrawParamRegistry.ShaderSpecs.Select(spec => spec.Id));
        Assert.Equal(globals.Select(spec => spec.ShaderPath), ShaderGlobalParamRegistry.ShaderPaths);
        Assert.Equal(draws.Select(spec => spec.ShaderPath), ShaderDrawParamRegistry.ShaderPaths);
        foreach(var spec in globals)
        {
            Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(spec.ShaderPath, out var found));
            Assert.Equal(spec.Id, found.Id);
        }
        foreach(var spec in draws)
        {
            Assert.True(ShaderDrawParamRegistry.TryGetShaderSpec(spec.ShaderPath, out var found));
            Assert.Equal(spec.Id, found.Id);
        }
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec("", out _));
        Assert.False(ShaderDrawParamRegistry.TryGetShaderSpec("", out _));
    }

    [Theory]
    [InlineData(GlobalParamId.AudioOnset, "Strength of the most recent detected spectral onset.")]
    [InlineData(GlobalParamId.AudioBeat, "Short normalized pulse emitted for a detected musical beat.")]
    [InlineData(GlobalParamId.AudioBeatPhase, "Estimated progress from the most recent beat toward the next beat.")]
    [InlineData(GlobalParamId.AudioBpm, "Estimated musical tempo of the live audio source.")]
    [InlineData(GlobalParamId.AudioBeatConfidence, "Confidence in the current beat and tempo estimate.")]
    [InlineData(GlobalParamId.AudioLeftRms, "Root-mean-square energy of the analyzed left channel.")]
    [InlineData(GlobalParamId.AudioRightRms, "Root-mean-square energy of the analyzed right channel.")]
    [InlineData(GlobalParamId.AudioLeftPeak, "Strongest recent absolute sample in the analyzed left channel.")]
    [InlineData(GlobalParamId.AudioRightPeak, "Strongest recent absolute sample in the analyzed right channel.")]
    [InlineData(GlobalParamId.AudioChannelCount, "Number of source channels represented by the live audio analysis.")]
    public void AudioDocumentation_PreservesSharedSummary(GlobalParamId id, string summary)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(id, out var spec));
        Assert.Equal(summary, Hlsx.Language.Documentation.HlsxEngineDocumentationRegistry.Get(spec).Summary);
        Assert.Equal(summary, Hlsx.Language.Documentation.HlsxMetricDocumentationSemantics.Resolve(spec, null).Summary);
    }

    [Fact]
    public void AudioBalance_PreservesDistinctDocumentationWording()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.AudioBalance, out var spec));
        Assert.Equal("Relative stereo energy balance.", Hlsx.Language.Documentation.HlsxEngineDocumentationRegistry.Get(spec).Summary);
        Assert.Equal("Relative stereo energy balance where -1 is left, 0 is centered, and 1 is right.", Hlsx.Language.Documentation.HlsxMetricDocumentationSemantics.Resolve(spec, null).Summary);
    }
}
