using Hlsx.Language.AutoParams;
using Hlsx.Language.Documentation;
using Xunit;

namespace Hlsx.Tests.Documentation;

public sealed class HlsxMetricValueDomainDocumentationTests
{
    [Theory]
    [InlineData(GlobalParamId.HasCpu)]
    [InlineData(GlobalParamId.HasGpu)]
    [InlineData(GlobalParamId.HasRam)]
    [InlineData(GlobalParamId.HasVram)]
    [InlineData(GlobalParamId.HasBattery)]
    [InlineData(GlobalParamId.HasNet)]
    public void AvailabilityMetric_UsesBooleanDocumentation(GlobalParamId id)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(id, out GlobalParamSpec spec));
        Assert.Equal(HlsxValueDomain.Availability, spec.ValueDomain);

        HlsxDocumentation documentation = HlsxMetricDocumentationSemantics.Resolve(spec, HlsxEngineDocumentationRegistry.Get(spec));

        Assert.Equal(HlsxValueUnit.Boolean, documentation.Unit);
        Assert.Equal("0 or 1", documentation.Range);
        Assert.Equal("Whether this metric family is available from the active provider.", documentation.Summary);
        Assert.DoesNotContain(documentation.Facts, static fact => string.Equals(fact.Label, "Availability", StringComparison.Ordinal));
    }

    [Fact]
    public void Charging_UsesBooleanDocumentation()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.Charging, out GlobalParamSpec spec));
        Assert.Equal(HlsxValueDomain.Boolean, spec.ValueDomain);

        HlsxDocumentation documentation = HlsxMetricDocumentationSemantics.Resolve(spec, HlsxEngineDocumentationRegistry.Get(spec));

        Assert.Equal(HlsxValueUnit.Boolean, documentation.Unit);
        Assert.Equal("0 or 1", documentation.Range);
    }

    [Theory]
    [InlineData(GlobalParamId.Cpu)]
    [InlineData(GlobalParamId.Gpu)]
    [InlineData(GlobalParamId.Ram)]
    [InlineData(GlobalParamId.Vram)]
    public void NumericMetric_RemainsNormalized(GlobalParamId id)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(id, out GlobalParamSpec spec));
        Assert.Equal(HlsxValueDomain.Normalized, spec.ValueDomain);

        HlsxDocumentation documentation = HlsxMetricDocumentationSemantics.Resolve(spec, HlsxEngineDocumentationRegistry.Get(spec));

        Assert.Equal(HlsxValueUnit.Normalized, documentation.Unit);
    }
}
