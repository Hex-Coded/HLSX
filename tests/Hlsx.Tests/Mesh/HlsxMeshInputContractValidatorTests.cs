using Hlsx.Language.Mesh;
using Hlsx.Language.Mesh.Backends.Hlsl;
using Xunit;

namespace Hlsx.Tests.Mesh;

public sealed class HlsxMeshInputContractValidatorTests
{
    static readonly HlsxMeshTransformBindings Transforms = new("HostObjectToWorld", "HostWorldToClip", "HostNormalMatrix");

    [Fact]
    public void UvOnlyShader_AllowsExtraHostAttributesWithoutDemandingThem()
    {
        HlsxMeshPreparedHlsl shader = Prepare("float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }");
        HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("TEXCOORD0", "float2"),
            new HlsxMeshProvidedInput("NORMAL0", "float3"),
            new HlsxMeshProvidedInput("TEXCOORD2", "float4")
        ]);
        HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("position0", "float3"),
            new HlsxMeshProvidedInput("texcoord0", "float2")
        ]);
    }

    [Fact]
    public void MissingRequiredInput_ExplainsFieldSemanticAndExpectedType()
    {
        HlsxMeshPreparedHlsl shader = Prepare("float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }");
        InvalidDataException failure = Assert.Throws<InvalidDataException>(() => HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
            [new HlsxMeshProvidedInput("POSITION0", "float3")]));
        Assert.Contains("UV0", failure.Message);
        Assert.Contains("TEXCOORD0", failure.Message);
        Assert.Contains("float2", failure.Message);
    }

    [Fact]
    public void MismatchedFormat_FailsInsteadOfReinterpretingTheVertexBytes()
    {
        HlsxMeshPreparedHlsl shader = Prepare("float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.WorldNormal, 1.0); }");
        InvalidDataException failure = Assert.Throws<InvalidDataException>(() => HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("NORMAL0", "float2")
        ]));
        Assert.Contains("LocalNormal", failure.Message);
        Assert.Contains("NORMAL0", failure.Message);
        Assert.Contains("requires float3", failure.Message);
        Assert.Contains("provides float2", failure.Message);
    }

    [Fact]
    public void CustomAttribute_UsesDeclaredSemanticAndDoesNotSubstituteStandardUv()
    {
        const string source = """
struct Extra { float2 Unused; float2 UV0; };
MeshVertexData Shift(MeshVertexData vertex, Extra extra) // [Vertex]
{
    vertex.LocalPosition.xy += extra.UV0;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }
""";
        HlsxMeshPreparedHlsl shader = Prepare(source);
        Assert.Contains(shader.VertexBindings, x => x.Input.IsCustom && x.Input.Name == "UV0" && x.Semantic == "TEXCOORD3");
        InvalidDataException failure = Assert.Throws<InvalidDataException>(() => HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("TEXCOORD0", "float2"),
            new HlsxMeshProvidedInput("TEXCOORD2", "float2")
        ]));
        Assert.Contains("TEXCOORD3", failure.Message);
        HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("TEXCOORD0", "float2"),
            new HlsxMeshProvidedInput("TEXCOORD3", "float2")
        ]);
    }

    [Fact]
    public void DuplicateHostSemantics_FailEvenWhenFieldWidthsMatch()
    {
        HlsxMeshPreparedHlsl shader = Prepare("float4 main(MeshPixelData pixel) : SV_TARGET { return float4(1,1,1,1); }");
        InvalidDataException failure = Assert.Throws<InvalidDataException>(() => HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("position0", "float3")
        ]));
        Assert.Contains("more than once", failure.Message);
    }

    [Fact]
    public void InvalidHostFormat_DoesNotPassAsFloatThroughImplicitConversion()
    {
        HlsxMeshPreparedHlsl shader = Prepare("float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }");
        InvalidDataException failure = Assert.Throws<InvalidDataException>(() => HlsxMeshInputContractValidator.Validate(shader.VertexBindings,
        [
            new HlsxMeshProvidedInput("POSITION0", "float3"),
            new HlsxMeshProvidedInput("TEXCOORD0", "unsupported graphics format 'UNorm8x2'")
        ]));
        Assert.Contains("unsupported graphics format", failure.Message);
    }

    static HlsxMeshPreparedHlsl Prepare(string source)
    {
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        return HlsxHlslMeshSourceTransform.Prepare(source, declaration, Transforms);
    }
}
