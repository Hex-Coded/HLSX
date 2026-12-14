using Hlsx.Language.Compilation.WebGl;
using Xunit;

namespace Hlsx.Language.Tests.Compilation.WebGl;

public sealed class HlsxWebGlCBufferInitializerLoweringTests
{
    [Fact]
    public void UserInitializersAreRemovedWithoutChangingOtherRegistersOrMetadata()
    {
        const string source = """
            cbuffer ShaderParams : register(b0)
            {
                float3 color = float3(0.2, 0.7, 1.0); // [Color] [Group(Appearance)]
                float speed = 0.25; // [Range(0, 1)]
            };
            cbuffer Globals : register(b1) { float time = 0.9; };
            """;

        string lowered = HlsxWebGlCBufferInitializerLowering.RemoveUserInitializers(source);

        Assert.DoesNotContain("color =", lowered, StringComparison.Ordinal);
        Assert.DoesNotContain("speed =", lowered, StringComparison.Ordinal);
        Assert.Contains("float3 color", lowered, StringComparison.Ordinal);
        Assert.Contains("// [Color] [Group(Appearance)]", lowered, StringComparison.Ordinal);
        Assert.Contains("// [Range(0, 1)]", lowered, StringComparison.Ordinal);
        Assert.Contains("float time = 0.9;", lowered, StringComparison.Ordinal);
    }

    [Fact]
    public void CommentedOutUserBuffersAndUnrelatedTextStayUnchanged()
    {
        const string source = "// cbuffer Fake : register(b0) { float x = 4; };\nfloat4 main() : SV_TARGET { return float4(1, 1, 1, 1); }";

        Assert.Equal(source, HlsxWebGlCBufferInitializerLowering.RemoveUserInitializers(source));
    }

    [Fact]
    public void MultipleInitializersWithCommentsAndNestedCallsAreHandledIndependently()
    {
        const string source = """
            cbuffer ShaderParams : register(b0)
            {
                float a /* inline comment = ; */ = min(1.0, max(0.0, 0.5)); // [Step(0.1)]
                float b = 0.1;
            };
            """;

        string result = HlsxWebGlCBufferInitializerLowering.RemoveUserInitializers(source);

        Assert.Contains("float a /* inline comment = ; */", result, StringComparison.Ordinal);
        Assert.Contains("// [Step(0.1)]", result, StringComparison.Ordinal);
        Assert.DoesNotContain("min(1.0", result, StringComparison.Ordinal);
        Assert.DoesNotContain("b = 0.1", result, StringComparison.Ordinal);
    }
}
