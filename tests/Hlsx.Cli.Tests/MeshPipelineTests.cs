using System.Text;
using Hlsx.Compiler;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Mesh;
using Hlsx.Language.Mesh.Backends.Hlsl;
using Xunit;
using Hlsx.Language.Compilation.Spirv;

namespace Hlsx.Cli.Tests;

public sealed class MeshPipelineTests
{
    static readonly HlsxMeshTransformBindings Transforms = new("HostObjectToWorld", "HostWorldToClip", "HostNormalMatrix");

    const string HostMatrices = """
        cbuffer HostMatrices : register(b12)
        {
            float4x4 HostObjectToWorld;
            float4x4 HostWorldToClip;
            float3x3 HostNormalMatrix;
        };
        """;

    const string UvSource = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }";

    const string CustomSource = """
        struct Extra { float2 First; float2 Second; };
        MeshVertexData Shift(MeshVertexData vertex, Extra extra) // [Vertex]
        {
            vertex.LocalPosition.xy += extra.Second;
            return vertex;
        }
        float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }
        """;

    [NativeSlangFact]
    public void SuppliedMeshParticipatesInProgramReflection()
    {
        var result = HlsxCompiler.CompileMeshPipeline(HostMatrices + "\n" + UvSource, ShaderTarget.Spirv, Transforms, null, true);
        Assert.True(result.Succeeded, result.NativeDiagnostics);
        Assert.Equal(2, result.Reflection!.SpirvStages.Count);
        Assert.NotNull(result.Pipeline!.Mesh);
    }

    [NativeSlangFact]
    public void SuppliedMeshEmitsLinkedSourceAndVulkanWithMinimalInputs()
    {
        foreach(ShaderTarget target in new[] { ShaderTarget.Hlsl, ShaderTarget.Spirv, ShaderTarget.Glsl, ShaderTarget.Metal, ShaderTarget.Wgsl })
        {
            HlsxGraphicsPipeline pipeline = Compile(HostMatrices + "\n" + UvSource, target, Transforms);
            HlsxMeshPipelineLayout mesh = Assert.IsType<HlsxMeshPipelineLayout>(pipeline.Mesh);
            Assert.Equal(new[] { "LocalPosition", "UV0" }, mesh.Requirements.VertexInputs.Select(input => input.Name));
            Assert.Equal(new[] { "POSITION0", "TEXCOORD0" }, mesh.VertexBindings.Select(binding => binding.Semantic));
            Assert.Equal(new[] { "UV0" }, mesh.Requirements.PixelFields);
            Assert.Equal(Transforms, mesh.Transforms);
            Assert.Null(mesh.Instances);
            Assert.False(mesh.Declaration.HasVertexDeformation);
            HlsxMeshInputContractValidator.Validate(mesh.VertexBindings, new[] { new HlsxMeshProvidedInput("POSITION0", "float3"), new HlsxMeshProvidedInput("TEXCOORD0", "float2") });
            Assert.Throws<InvalidDataException>(() => HlsxMeshInputContractValidator.Validate(mesh.VertexBindings, new[] { new HlsxMeshProvidedInput("POSITION0", "float3") }));
            if(target == ShaderTarget.Spirv)
            {
                Assert.Equal(0x07230203u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pipeline.VertexCode));
                Assert.Equal(0x07230203u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pipeline.FragmentCode));
                Assert.Collection(mesh.SpirvVertexBindings!,
                    binding => { Assert.Equal("LocalPosition", binding.Binding.Input.Name); Assert.Equal(0u, binding.Location); Assert.Equal<ulong?>(3, binding.TypeLayout.ElementCount); },
                    binding => { Assert.Equal("UV0", binding.Binding.Input.Name); Assert.Equal(1u, binding.Location); Assert.Equal<ulong?>(2, binding.TypeLayout.ElementCount); });
            }
            else Assert.Null(mesh.SpirvVertexBindings);
        }
    }

    [NativeSlangFact]
    public void SparseCustomDeformationKeepsItsDeclaredSemantic()
    {
        HlsxGraphicsPipeline pipeline = Compile(HostMatrices + "\n" + CustomSource, ShaderTarget.Spirv, Transforms);
        HlsxMeshPipelineLayout mesh = Assert.IsType<HlsxMeshPipelineLayout>(pipeline.Mesh);
        Assert.True(mesh.Declaration.HasVertexDeformation);
        Assert.Contains(mesh.VertexBindings, binding => binding.Input.IsCustom && binding.Input.Name == "Second" && binding.Semantic == "TEXCOORD3");
        Assert.DoesNotContain(mesh.VertexBindings, binding => binding.Input.Name == "First");
        Assert.Collection(mesh.SpirvVertexBindings!,
            binding => { Assert.Equal("LocalPosition", binding.Binding.Input.Name); Assert.Equal(0u, binding.Location); },
            binding => { Assert.Equal("UV0", binding.Binding.Input.Name); Assert.Equal(1u, binding.Location); },
            binding => { Assert.Equal("Second", binding.Binding.Input.Name); Assert.True(binding.Binding.Input.IsCustom); Assert.Equal("TEXCOORD3", binding.Binding.Semantic); Assert.Equal(2u, binding.Location); });
    }

    [NativeSlangFact]
    public void SignedAndUnsignedCustomAttributesRetainTheirPhysicalTypes()
    {
        const string source = """
            struct Extra { int2 Offset; uint2 Mask; };
            MeshVertexData Shift(MeshVertexData vertex, Extra extra) // [Vertex]
            {
                vertex.LocalPosition.xy += float2(extra.Offset) + float2(extra.Mask);
                return vertex;
            }
            float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }
            """;
        HlsxGraphicsPipeline pipeline = Compile(HostMatrices + "\n" + source, ShaderTarget.Spirv, Transforms);
        IReadOnlyList<HlsxMeshSpirvInputBinding> inputs = pipeline.Mesh!.SpirvVertexBindings!;
        HlsxMeshSpirvInputBinding offset = Assert.Single(inputs.Where(binding => binding.Binding.Input.Name == "Offset"));
        HlsxMeshSpirvInputBinding mask = Assert.Single(inputs.Where(binding => binding.Binding.Input.Name == "Mask"));
        Assert.Equal(2u, offset.Location);
        Assert.Equal(3u, mask.Location);
        Assert.Equal(HlsxSpirvTypeKind.SignedInteger, offset.TypeLayout.ElementType!.Kind);
        Assert.Equal(HlsxSpirvTypeKind.UnsignedInteger, mask.TypeLayout.ElementType!.Kind);
        Assert.Equal<uint?>(32, offset.TypeLayout.ElementType.BitWidth);
        Assert.Equal<uint?>(32, mask.TypeLayout.ElementType.BitWidth);
        Assert.Equal<ulong?>(2, offset.TypeLayout.ElementCount);
        Assert.Equal<ulong?>(2, mask.TypeLayout.ElementCount);
    }

    [NativeDxbcFact]
    public void MeshEmitsDxbcStages()
    {
        HlsxGraphicsPipeline pipeline = Compile(HostMatrices + "\n" + CustomSource, ShaderTarget.Dxbc, Transforms);
        Assert.True(pipeline.VertexCode.AsSpan(0, 4).SequenceEqual("DXBC"u8));
        Assert.True(pipeline.FragmentCode.AsSpan(0, 4).SequenceEqual("DXBC"u8));
    }

    [NativeDxilFact]
    public void MeshEmitsDxilStagesWithWorldNormal()
    {
        const string shader = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(normalize(pixel.WorldNormal) * 0.5 + 0.5, 1.0); }";
        HlsxGraphicsPipeline pipeline = Compile(HostMatrices + "\n" + shader, ShaderTarget.Dxil, Transforms);
        Hlsx.Slang.SlangDxilContainer.Validate(pipeline.VertexCode);
        Hlsx.Slang.SlangDxilContainer.Validate(pipeline.FragmentCode);
        Assert.Contains(pipeline.Mesh!.VertexBindings, binding => binding.Input.Name == "LocalNormal" && binding.Semantic == "NORMAL0");
    }

    [NativeSlangFact]
    public void InstanceTransformsReuseTheExistingIndexedVertexContract()
    {
        const string host = """
            cbuffer HostMatrices : register(b12) { row_major float4x4 HostWorldToClip; };
            struct SceneInstance { row_major float4x4 world; row_major float4x4 normalToWorld; };
            cbuffer SceneInstanceConstants : register(b10) { SceneInstance sceneInstances[4]; };
            """;
        const string shader = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.WorldNormal * 0.5 + 0.5, 1.0); }";
        HlsxMeshTransformBindings transforms = new("InstanceWorld", "HostWorldToClip", "InstanceNormal");
        HlsxMeshInstanceBindings instances = new("sceneInstances", "world", "normalToWorld");
        HlsxGraphicsPipeline hlsl = Compile(host + "\n" + shader, ShaderTarget.Hlsl, transforms, instances);
        Assert.Contains("SV_InstanceID", Encoding.UTF8.GetString(hlsl.VertexCode), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(instances, hlsl.Mesh!.Instances);
        HlsxGraphicsPipeline spirv = Compile(host + "\n" + shader, ShaderTarget.Spirv, transforms, instances);
        Assert.Equal(instances, spirv.Mesh!.Instances);
        Assert.Equal(transforms, spirv.Mesh.Transforms);
        Assert.Collection(spirv.Mesh.SpirvVertexBindings!,
            binding => { Assert.Equal("LocalPosition", binding.Binding.Input.Name); Assert.Equal(0u, binding.Location); },
            binding => { Assert.Equal("LocalNormal", binding.Binding.Input.Name); Assert.Equal(1u, binding.Location); });
        Assert.Null(hlsl.Mesh.SpirvVertexBindings);
    }

    [NativeSlangFact]
    public void WebGlMeshPreservesPhysicalLocationsAndTransformBufferLayout()
    {
        const string shader = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.WorldNormal * 0.5 + 0.5, 1.0); }";
        foreach(string matrices in new[] { HostMatrices, HostMatrices.Replace("float4x4", "row_major float4x4", StringComparison.Ordinal).Replace("float3x3", "row_major float3x3", StringComparison.Ordinal) })
        {
            HlsxGraphicsPipeline pipeline = Compile(matrices + "\n" + shader, ShaderTarget.GlslEs, Transforms);
            HlsxMeshPipelineLayout mesh = pipeline.Mesh!;
            Assert.Null(mesh.SpirvVertexBindings);
            Assert.Collection(mesh.WebGlVertexBindings!,
                input => { Assert.Equal("LocalPosition", input.Binding.Input.Name); Assert.Equal(0u, input.Location); Assert.Equal("vec3", input.GlslType); },
                input => { Assert.Equal("LocalNormal", input.Binding.Input.Name); Assert.Equal(1u, input.Location); Assert.Equal("vec3", input.GlslType); });
            HlsxWebGlPipeline webGl = pipeline.WebGl!;
            Assert.Contains("#version 300 es", webGl.VertexSource);
            Assert.Contains("#version 300 es", webGl.FragmentSource);
            foreach(HlsxMeshWebGlInputBinding input in mesh.WebGlVertexBindings!) Assert.Contains(input.Name, webGl.VertexSource);
            HlsxWebGlMeshUniformLayout buffer = Assert.Single(mesh.WebGlUniformLayouts!.Where(item => item.Block.SourceName == "HostMatrices"));
            Assert.Equal(12, buffer.Block.SourceRegister);
            Assert.Equal(176UL, buffer.ByteCount);
            Assert.Collection(buffer.Layout.Members,
                member => { Assert.Equal("HostObjectToWorld", member.Name); Assert.Equal<uint?>(0, member.Offset); Assert.Equal<uint?>(16, member.MatrixStride); Assert.NotNull(member.MatrixMajor); },
                member => { Assert.Equal("HostWorldToClip", member.Name); Assert.Equal<uint?>(64, member.Offset); Assert.Equal<uint?>(16, member.MatrixStride); Assert.NotNull(member.MatrixMajor); },
                member => { Assert.Equal("HostNormalMatrix", member.Name); Assert.Equal<uint?>(128, member.Offset); Assert.Equal<uint?>(16, member.MatrixStride); Assert.NotNull(member.MatrixMajor); });
        }
    }

    [NativeSlangFact]
    public void WebGlMeshPreservesSparseAndIntegerAttributeIdentities()
    {
        const string source = """
            struct Extra { float2 Unused; int2 Offset; uint2 Mask; };
            MeshVertexData Shift(MeshVertexData vertex, Extra extra) // [Vertex]
            {
                vertex.LocalPosition.xy += float2(extra.Offset) + float2(extra.Mask);
                return vertex;
            }
            float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }
            """;
        HlsxGraphicsPipeline pipeline = Compile(HostMatrices + "\n" + source, ShaderTarget.GlslEs, Transforms);
        Assert.Collection(pipeline.Mesh!.WebGlVertexBindings!,
            input => { Assert.Equal("LocalPosition", input.Binding.Input.Name); Assert.Equal(0u, input.Location); Assert.Equal("vec3", input.GlslType); },
            input => { Assert.Equal("UV0", input.Binding.Input.Name); Assert.Equal(1u, input.Location); Assert.Equal("vec2", input.GlslType); },
            input => { Assert.Equal("Offset", input.Binding.Input.Name); Assert.Equal("TEXCOORD3", input.Binding.Semantic); Assert.Equal(2u, input.Location); Assert.Equal("ivec2", input.GlslType); },
            input => { Assert.Equal("Mask", input.Binding.Input.Name); Assert.Equal("TEXCOORD4", input.Binding.Semantic); Assert.Equal(3u, input.Location); Assert.Equal("uvec2", input.GlslType); });
    }

    [Fact]
    public void WebGlMeshRejectsTexturesBeforeNativeCompilation()
    {
        const string shader = "Texture2D image; float4 main(MeshPixelData pixel) : SV_TARGET { return image.Load(int3(0, 0, 0)); }";
        HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileMeshPipeline(HostMatrices + "\n" + shader, ShaderTarget.GlslEs, Transforms);
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Pipeline);
        Assert.Null(result.NativeDiagnostics);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "UNSUPPORTED_WEBGL_BUNDLE");
    }

    [Fact]
    public void UnsupportedModesAndInvalidDeformationFailBeforeNativeCompilation()
    {
        HlsxGraphicsPipelineCompilationResult unsupported = HlsxCompiler.CompileMeshPipeline(HostMatrices + "\n" + UvSource, ShaderTarget.GlslEs, Transforms, new HlsxMeshInstanceBindings("instances", "world", "normal"));
        Assert.Equal(HlsxCompilationStatus.ShaderError, unsupported.Status);
        Assert.Null(unsupported.Pipeline);
        Assert.Null(unsupported.NativeDiagnostics);
        HlsxGraphicsPipelineCompilationResult ordinary = HlsxCompiler.CompileMeshPipeline("float4 main() : SV_TARGET { return 1.0; }", ShaderTarget.Spirv, Transforms);
        Assert.Equal(HlsxCompilationStatus.ShaderError, ordinary.Status);
        Assert.Null(ordinary.Pipeline);
        Assert.Null(ordinary.NativeDiagnostics);
        string invalid = HostMatrices + "\n" + CustomSource.Replace("extra.Second;", "extra.Second * AA.Fill(vertex.LocalPosition.x);", StringComparison.Ordinal);
        HlsxGraphicsPipelineCompilationResult invalidStage = HlsxCompiler.CompileMeshPipeline(invalid, ShaderTarget.Spirv, Transforms);
        Assert.Equal(HlsxCompilationStatus.ShaderError, invalidStage.Status);
        Assert.Contains(invalidStage.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
        Assert.Null(invalidStage.Pipeline);
        Assert.Null(invalidStage.NativeDiagnostics);
    }

    static HlsxGraphicsPipeline Compile(string source, ShaderTarget target, HlsxMeshTransformBindings transforms, HlsxMeshInstanceBindings? instances = null)
    {
        HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileMeshPipeline(source, target, transforms, instances);
        Assert.True(result.Succeeded, $"{target}: {string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}\n{result.NativeDiagnostics}");
        HlsxGraphicsPipeline pipeline = Assert.IsType<HlsxGraphicsPipeline>(result.Pipeline);
        Assert.Equal(HlsxHlslMeshSourceTransform.GeneratedVertexEntryPoint, pipeline.VertexEntryPoint);
        Assert.Equal("main", pipeline.FragmentEntryPoint);
        Assert.Null(pipeline.GeneratedVertex);
        if(target == ShaderTarget.GlslEs) Assert.NotNull(pipeline.WebGl);
        else Assert.Null(pipeline.WebGl);
        Assert.NotEmpty(pipeline.VertexCode);
        Assert.NotEmpty(pipeline.FragmentCode);
        return pipeline;
    }
}
