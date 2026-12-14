using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxStandardLibraryValidationTests
{
    [Fact]
    public void CommentMentions_AreNotUnrewrittenReferences()
    {
        const string source = @"
// This shader relies on Math.Band and Math.Pulse for masks.
/* Math.Oscillate is a retired migration-era name. */
float4 main(float4 value : SV_POSITION) : SV_TARGET { return 0; }";

        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(source));
    }

    [Fact]
    public void CodeReferences_AreDetected_WithTheOffendingPath()
    {
        const string source = "float4 main(float4 value : SV_POSITION) : SV_TARGET { return Math.Band(value.x, 0.5, 0.0, 0.1); }";

        Assert.True(HlsxStandardLibraryTransform.TryFindUnrewrittenReference(source, out string reference));
        Assert.Equal("Math.Band", reference);
    }

    [Fact]
    public void ConstantReferences_AreDetected()
    {
        const string source = "float value = Math.Pi;";

        Assert.True(HlsxStandardLibraryTransform.TryFindUnrewrittenReference(source, out string reference));
        Assert.Equal("Math.Pi", reference);
    }

    [Fact]
    public void UnknownNamespaces_AreIgnored()
    {
        const string source = "float value = Foo.Bar(1.0) + state.Size;";

        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(source));
    }

    [Fact]
    public void EngineValuesUnderKnownNamespaces_AreIgnored()
    {
        const string source = "float value = Rand.Global + Rand.Widget;";

        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(source));
    }

    [Fact]
    public void RewrittenOutput_HasNoUnrewrittenReferences_EvenWithStdlibCommentMentions()
    {
        const string source = @"
// Math.Oscillate is intentionally mentioned only as migration history.
float4 main(float4 value : SV_POSITION) : SV_TARGET { return Wave.Sine01(value.x); }";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.Contains("_Wave_Sine01(value.x)", rewritten, StringComparison.Ordinal);
        Assert.Contains("Math.Oscillate is intentionally mentioned only as migration history", rewritten, StringComparison.Ordinal);
        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(rewritten));
    }
}
