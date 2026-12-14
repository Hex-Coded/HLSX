using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Tests.Api;

public sealed class ShaderResourceKindNamespaceTests
{
    [Fact]
    public void ShaderResourceKind_IsOwnedByMaterialsNamespace()
    {
        Assert.Equal("Hlsx.Language.Materials", typeof(ShaderResourceKind).Namespace);
        Assert.Equal("Hlsx.Language.Materials.ShaderResourceKind", typeof(ShaderResourceKind).FullName);
    }
}
