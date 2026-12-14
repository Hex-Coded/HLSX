using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Language.Tests.Materials;

public sealed class ShaderResourceDeclarationTests
{
    [Fact]
    public void BindPoint_IsAliasForSlot()
    {
        ShaderResourceDeclaration resource = new();

        resource.BindPoint = 3;

        Assert.Equal(3, resource.Slot);
        Assert.Equal(3, resource.BindPoint);

        resource.Slot = 7;

        Assert.Equal(7, resource.BindPoint);
    }

    [Fact]
    public void SourceOrder_DefaultsToMaxValue()
    {
        ShaderResourceDeclaration resource = new();

        Assert.Equal(int.MaxValue, resource.SourceOrder);
    }

    [Fact]
    public void HasDefaultAssetPath_ReflectsNonEmptyPath()
    {
        ShaderResourceDeclaration resource = new();

        Assert.False(resource.HasDefaultAssetPath);

        resource.DefaultAssetPath = "Textures/Test.png";

        Assert.True(resource.HasDefaultAssetPath);
    }
}