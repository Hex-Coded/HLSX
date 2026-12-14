using Hlsx.Language.AutoParams;
using Hlsx.Language.Documentation;
using Xunit;

namespace Hlsx.Tests.Documentation;

public sealed class HlsxBitMaskDocumentationTests
{
    [Fact]
    public void InstalledSlotMask_UsesBinaryFlagDocumentation()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetSpec(GlobalParamId.RamInstalledSlotMask, out GlobalParamSpec spec));
        Assert.Equal(HlsxValueDomain.BitMask, spec.ValueDomain);

        HlsxDocumentation documentation = HlsxMetricDocumentationSemantics.Resolve(spec, HlsxEngineDocumentationRegistry.Get(spec));

        Assert.True(documentation.HasQuirks);
        Assert.Equal("binary flags", documentation.QuirkPreview);
        Assert.Contains(documentation.Quirks[0].Cases, static item => string.Equals(item.Value, "bit N = 1", StringComparison.Ordinal));
        Assert.Contains("Metrics.Ram.Slots.InstalledSlotMask", documentation.Example, StringComparison.Ordinal);
    }
}
