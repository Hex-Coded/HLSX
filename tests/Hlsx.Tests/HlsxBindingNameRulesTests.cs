using Hlsx.Language.Binding;
using Xunit;

namespace Hlsx.Language.Tests.Binding;

public sealed class HlsxBindingNameRulesTests
{
    [Fact]
    public void ToDx11Name_ReturnsOriginalName()
    {
        Assert.Equal("amount", HlsxBindingNameRules.ToDx11Name("amount"));
    }

    [Theory]
    [InlineData(0, "t0")]
    [InlineData(7, "t7")]
    [InlineData(-1, "")]
    public void ToDx11TextureRegister_FormatsTextureRegister(int slot, string expected)
    {
        Assert.Equal(expected, HlsxBindingNameRules.ToDx11TextureRegister(slot));
    }
}