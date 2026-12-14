using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Tests.ShaderLanguage;

public sealed class HlsxScreenSpaceConventionTests
{
    [Fact]
    public void AuthorCoordinates_AreTopLeftWithYIncreasingDown()
    {
        Assert.Equal(HlsxScreenOrigin.TopLeft, HlsxScreenSpaceConvention.AuthorOrigin);
        Assert.True(HlsxScreenSpaceConvention.AuthorYIncreasesDown);
    }

    [Fact]
    public void BottomLeftPixelPosition_IsConvertedToTopLeft()
    {
        Assert.Equal(0.5f, HlsxScreenSpaceConvention.ToAuthorPixelY(99.5f, 100.0f, HlsxScreenOrigin.BottomLeft), 4);
        Assert.Equal(99.5f, HlsxScreenSpaceConvention.ToAuthorPixelY(0.5f, 100.0f, HlsxScreenOrigin.BottomLeft), 4);
    }

    [Fact]
    public void BottomLeftUvAndDelta_AreFlipped()
    {
        Assert.Equal(0.25f, HlsxScreenSpaceConvention.ToAuthorUvY(0.75f, HlsxScreenOrigin.BottomLeft), 4);
        Assert.Equal(-3.0f, HlsxScreenSpaceConvention.ToAuthorDeltaY(3.0f, HlsxScreenOrigin.BottomLeft), 4);
    }

    [Fact]
    public void ExpressionBuilders_AreBackendNeutral()
    {
        Assert.Equal("(height) - (nativeY)", HlsxScreenSpaceConvention.ToAuthorPixelYExpression("nativeY", "height", HlsxScreenOrigin.BottomLeft));
        Assert.Equal("1.0 - (nativeUvY)", HlsxScreenSpaceConvention.ToAuthorUvYExpression("nativeUvY", HlsxScreenOrigin.BottomLeft));
    }
}
