using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;

namespace Hlsx.Language.Tests.Materials;

public sealed class HlsxSamplerIntegrationTests
{
    [Fact]
    public void Analyze_CollectsSamplerDeclarations()
    {
        const string hlsl = """
SamplerState samLinear : register(s0);
SamplerState samWrap : register(s1); // [Sampler(Filter=Point, Address=Wrap)]

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return 1;
}
""";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(hlsl, _ => []);

        Assert.Equal(2, document.Samplers.Count);

        HlsxSamplerDeclaration linear = document.Samplers[0];
        Assert.Equal("samLinear", linear.Name);
        Assert.Equal(0, linear.Slot);
        Assert.Equal(HlsxSamplerFilter.Linear, linear.Settings.Filter);
        Assert.Equal(HlsxSamplerAddressMode.Clamp, linear.Settings.AddressU);

        HlsxSamplerDeclaration wrap = document.Samplers[1];
        Assert.Equal("samWrap", wrap.Name);
        Assert.Equal(1, wrap.Slot);
        Assert.Equal(HlsxSamplerFilter.Point, wrap.Settings.Filter);
        Assert.Equal(HlsxSamplerAddressMode.Wrap, wrap.Settings.AddressU);
        Assert.Equal(HlsxSamplerAddressMode.Wrap, wrap.Settings.AddressV);
        Assert.Equal(HlsxSamplerAddressMode.Wrap, wrap.Settings.AddressW);
    }

    [Fact]
    public void Parse_IgnoresCommentedAndStringLiteralDeclarations()
    {
        const string hlsl = """
// SamplerState lineComment : register(s0);
/*
SamplerState blockComment : register(s1);
*/
static const string fake = "SamplerState inString : register(s2);";
SamplerState realSampler : register(s3); // [Sampler(Address=Wrap)]
""";

        IReadOnlyList<HlsxSamplerDeclaration> samplers = HlsxSamplerParser.Parse(hlsl);

        HlsxSamplerDeclaration sampler = Assert.Single(samplers);
        Assert.Equal("realSampler", sampler.Name);
        Assert.Equal(3, sampler.Slot);
    }

    [Fact]
    public void Parse_UndefinedNumericEnumValueWarnsAndUsesDefault()
    {
        const string hlsl = """
SamplerState sam : register(s0); // [Sampler(Filter=999, Address=999, Comparison=999)]
""";

        List<HlsxDiagnostic> diagnostics = [];
        HlsxSamplerDeclaration sampler = Assert.Single(HlsxSamplerParser.Parse(hlsl, diagnostics));

        Assert.Equal(HlsxSamplerFilter.Linear, sampler.Settings.Filter);
        Assert.Equal(HlsxSamplerAddressMode.Clamp, sampler.Settings.AddressU);
        Assert.Equal(HlsxSamplerComparisonFunction.Never, sampler.Settings.ComparisonFunction);
        Assert.Equal(3, diagnostics.Count(d => d.Code == HlsxDiagnosticCodes.InvalidSamplerAnnotation));
    }

    [Fact]
    public void Parse_DuplicateNameAndSlotProduceDiagnostics()
    {
        const string hlsl = """
SamplerState same : register(s0);
SamplerState same : register(s1);
SamplerState other : register(s1);
""";

        List<HlsxDiagnostic> diagnostics = [];
        IReadOnlyList<HlsxSamplerDeclaration> samplers = HlsxSamplerParser.Parse(hlsl, diagnostics);

        Assert.Equal(3, samplers.Count);
        Assert.Contains(diagnostics, d => d.Code == HlsxDiagnosticCodes.DuplicateSamplerName);
        Assert.Contains(diagnostics, d => d.Code == HlsxDiagnosticCodes.DuplicateSamplerSlot);
    }

    [Fact]
    public void Parse_PerAxisAddressOverridesSharedAddress()
    {
        const string hlsl = """
SamplerState sam : register(s4); // [Sampler(Address=Wrap, AddressV=Clamp, AddressW=MirrorOnce)]
""";

        HlsxSamplerDeclaration sampler = Assert.Single(HlsxSamplerParser.Parse(hlsl));

        Assert.Equal(HlsxSamplerAddressMode.Wrap, sampler.Settings.AddressU);
        Assert.Equal(HlsxSamplerAddressMode.Clamp, sampler.Settings.AddressV);
        Assert.Equal(HlsxSamplerAddressMode.MirrorOnce, sampler.Settings.AddressW);
    }

    [Fact]
    public void GetOrParse_ReturnsSameImmutableSnapshot()
    {
        const string hlsl = """
SamplerComparisonState shadow : register(s3); // [Sampler(Filter=Linear, Comparison=LessEqual)]
""";

        HlsxSamplerParser.EvictParseCache();

        IReadOnlyList<HlsxSamplerDeclaration> first = HlsxSamplerParser.GetOrParse(hlsl);
        IReadOnlyList<HlsxSamplerDeclaration> second = HlsxSamplerParser.GetOrParse(hlsl);

        Assert.Same(first, second);
        Assert.IsAssignableFrom<IReadOnlyList<HlsxSamplerDeclaration>>(first);
        Assert.True(first[0].IsComparisonSampler);
        Assert.Equal(HlsxSamplerComparisonFunction.LessEqual, first[0].Settings.ComparisonFunction);
    }
}
