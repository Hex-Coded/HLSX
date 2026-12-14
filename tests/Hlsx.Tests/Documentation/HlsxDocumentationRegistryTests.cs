using Hlsx.Language.AutoParams;
using Hlsx.Language.Documentation;
using Xunit;

namespace Hlsx.Language.Tests.Documentation;

public sealed class HlsxDocumentationRegistryTests
{
    [Fact]
    public void EveryGlobalAndDrawValue_HasCanonicalDocumentation()
    {
        Assert.All(ShaderGlobalParamRegistry.ShaderSpecs, spec => Assert.False(string.IsNullOrWhiteSpace(HlsxEngineDocumentationRegistry.Get(spec).Summary), spec.ShaderPath));
        Assert.All(ShaderDrawParamRegistry.ShaderSpecs, spec => Assert.False(string.IsNullOrWhiteSpace(HlsxEngineDocumentationRegistry.Get(spec).Summary), spec.ShaderPath));
    }

    [Fact]
    public void TimeUnhovered_DocumentsSentinelNeutralAndActiveStates()
    {
        Assert.True(ShaderDrawParamRegistry.TryGetSpec(DrawParamId.TimeUnhovered, out DrawParamSpec spec));

        HlsxDocumentation documentation = HlsxEngineDocumentationRegistry.Get(spec);
        HlsxDocumentationQuirk quirk = Assert.Single(documentation.Quirks);

        Assert.Equal("-1 / 0 / +sec", quirk.Preview);
        Assert.Contains(quirk.Cases, item => item.Value == "-1.0" && item.Tone == HlsxDocumentationTone.Sentinel);
        Assert.Contains(quirk.Cases, item => item.Value == "0.0" && item.Tone == HlsxDocumentationTone.Neutral);
        Assert.Contains(quirk.Cases, item => item.Value == ">0.0" && item.Tone == HlsxDocumentationTone.Positive);
    }

    [Theory]
    [InlineData("Time" + ".Sin")]
    [InlineData("Time" + ".Cos")]
    public void PackedTimeWavePaths_AreNotRegistered(string path)
    {
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out _));
    }

    [Fact]
    public void UvValues_DocumentThatTheyAreNotClamped()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.MouseHostUV, out GlobalParamSpec globalSpec));
        Assert.True(ShaderDrawParamRegistry.TryGetSpec(DrawParamId.MouseUV, out DrawParamSpec drawSpec));

        Assert.Equal("unclamped", HlsxEngineDocumentationRegistry.Get(globalSpec).Range);
        Assert.Equal("unclamped", HlsxEngineDocumentationRegistry.Get(drawSpec).Range);
    }
}
