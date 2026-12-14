using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Language.Tests.Materials;

public sealed class HlsxSamplerParserTests
{
    [Fact]
    public void Parse_DeclarationWithoutAnnotation_UsesCanonicalDefaults()
    {
        const string hlsl = "SamplerState samLinear : register(s0);";

        HlsxSamplerDeclaration sampler = Assert.Single(HlsxSamplerParser.Parse(hlsl));

        Assert.Equal("samLinear", sampler.Name);
        Assert.Equal(0, sampler.Slot);
        Assert.False(sampler.IsComparisonSampler);
        Assert.Equal(HlsxSamplerFilter.Linear, sampler.Settings.Filter);
        Assert.Equal(HlsxSamplerAddressMode.Clamp, sampler.Settings.AddressU);
        Assert.Equal(HlsxSamplerAddressMode.Clamp, sampler.Settings.AddressV);
        Assert.Equal(HlsxSamplerAddressMode.Clamp, sampler.Settings.AddressW);
    }

    [Fact]
    public void Parse_AddressShorthand_AllowsPerAxisOverride()
    {
        const string hlsl = "SamplerState sam : register(s2); // [Sampler(Address=Wrap, AddressV=Clamp)]";

        HlsxSamplerDeclaration sampler = Assert.Single(HlsxSamplerParser.Parse(hlsl));

        Assert.Equal(HlsxSamplerAddressMode.Wrap, sampler.Settings.AddressU);
        Assert.Equal(HlsxSamplerAddressMode.Clamp, sampler.Settings.AddressV);
        Assert.Equal(HlsxSamplerAddressMode.Wrap, sampler.Settings.AddressW);
    }

    [Fact]
    public void Parse_AnisotropicSettings()
    {
        const string hlsl = "SamplerState sam : register(s3); // [Sampler(Filter=Anisotropic, Address=Mirror, MaxAnisotropy=8, MipLodBias=-0.5)]";

        HlsxSamplerDeclaration sampler = Assert.Single(HlsxSamplerParser.Parse(hlsl));

        Assert.Equal(HlsxSamplerFilter.Anisotropic, sampler.Settings.Filter);
        Assert.Equal(HlsxSamplerAddressMode.Mirror, sampler.Settings.AddressU);
        Assert.Equal(8, sampler.Settings.MaxAnisotropy);
        Assert.Equal(-0.5f, sampler.Settings.MipLodBias);
    }

    [Fact]
    public void Parse_ComparisonSampler()
    {
        const string hlsl = "SamplerComparisonState shadowSampler : register(s1); // [Sampler(Filter=Linear, Address=Clamp, Comparison=LessEqual)]";

        HlsxSamplerDeclaration sampler = Assert.Single(HlsxSamplerParser.Parse(hlsl));

        Assert.True(sampler.IsComparisonSampler);
        Assert.Equal(HlsxSamplerComparisonFunction.LessEqual, sampler.Settings.ComparisonFunction);
    }

    [Fact]
    public void Parse_DuplicateSlot_ReportsDiagnostic()
    {
        const string hlsl = """
SamplerState a : register(s0);
SamplerState b : register(s0);
""";

        List<HlsxDiagnostic> diagnostics = [];

        _ = HlsxSamplerParser.Parse(hlsl, diagnostics);

        Assert.Contains(diagnostics, d => d.Code == HlsxDiagnosticCodes.DuplicateSamplerSlot);
    }
}