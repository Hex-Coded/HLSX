using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation;
using Xunit;

namespace Hlsx.Language.Tests.Compilation;

public sealed class HlsxSourcePreparationTests
{
    [Fact]
    public void PrepareForFlatStorageBackend_OwnsStandardLibraryRewriteAndRuntimeCBufferInjection()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { bool odd = Math.IsOdd(3); return float4(Time + Widget.IsSelected + (odd ? 1.0 : 0.0), 0.0, 0.0, 1.0); }";

        HlsxBackendSource result = HlsxSourcePreparation.PrepareForFlatStorageBackend(source);

        Assert.Contains("_Math_IsOdd(", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Math.IsOdd", result.Source, StringComparison.Ordinal);
        Assert.Contains("register(b1)", result.Source, StringComparison.Ordinal);
        Assert.Contains("register(b3)", result.Source, StringComparison.Ordinal);
        Assert.True(result.Usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.True(result.Usage.ReferencesDraw(DrawParamId.IsSelected));
    }

    [Fact]
    public void PrepareForFlatStorageBackend_LeavesApplicationRuntimePathsOutsideHlsxOwnership()
    {
        const string source = "float4 main(float4 p : SV_POSITION) : SV_TARGET { return float4(Card.IsSelected, Card.IsSelected, Card.IsSelected, 1.0); }";

        HlsxBackendSource result = HlsxSourcePreparation.PrepareForFlatStorageBackend(source);

        Assert.Contains("Card.IsSelected", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("register(b4)", result.Source, StringComparison.Ordinal);
        Assert.Empty(result.Usage.ReferencedGlobalIds);
        Assert.Empty(result.Usage.ReferencedDrawIds);
    }
}
