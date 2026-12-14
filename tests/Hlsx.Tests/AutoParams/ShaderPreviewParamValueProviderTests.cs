using System.Numerics;
using Hlsx.Language.AutoParams;
using Xunit;
namespace Hlsx.Language.Tests.AutoParams;
public sealed class ShaderPreviewParamValueProviderTests
{
    [Fact]
    public void TryGetEditorPreviewValue_FrameReturnsUInt()
    {
        const uint expected = 4_294_967_000u;
        bool found = ShaderPreviewParamValueProvider.TryGetEditorPreviewValue(HlsxGlobalKeys.Frame.StorageName, 12.5f, expected, new Vector2(1920f, 1080f), new Vector2(100f, 50f), out object? value);
        Assert.True(found);
        uint actual = Assert.IsType<uint>(value);
        Assert.Equal(expected, actual);
    }
}
