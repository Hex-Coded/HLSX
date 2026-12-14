using System.Diagnostics;
using Hlsx.Compiler;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Slang;
using Xunit;
using Xunit.Abstractions;
using ShaderUI.Core.Compilation.Slang;

namespace Hlsx.Cli.Tests;

public sealed class ProgramReflectionTests
{
    readonly ITestOutputHelper output;
    public ProgramReflectionTests(ITestOutputHelper output) => this.output = output;

    const string Pixel = "cbuffer ShaderParams : register(b0) { float4 tint; }; float4 main(float4 pos : SV_POSITION) : SV_TARGET { return tint; }";
    const string Graphics = """
        cbuffer ShaderParams : register(b0) { float4 tint; };
        struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings vertexMain(float4 pos : POSITION) { Varyings result; result.position = pos; result.uv = pos.xy * tint.xy; return result; }
        float4 pixelMain(Varyings input) : SV_TARGET { return float4(input.uv, tint.zw); }
        """;

    [Fact]
    public void RequestedReflectionDoesNotPublishMetadataForFailedCompilation()
    {
        var result = HlsxCompiler.Compile(" ", ShaderTarget.Spirv, "main", ShaderStage.Pixel, true);
        Assert.False(result.Succeeded);
        Assert.Null(result.Reflection);
    }

    [NativeSlangFact]
    public void ReflectionIsOptInAndCapturesTheActualArtifactOrLinkedProgram()
    {
        foreach(var target in new[] { ShaderTarget.Hlsl, ShaderTarget.Spirv, ShaderTarget.Glsl, ShaderTarget.GlslEs, ShaderTarget.Metal, ShaderTarget.Wgsl })
        {
            var baseline = RequireSuccess(HlsxCompiler.Compile(Pixel, target));
            Assert.Null(baseline.Reflection);
            var reflected = RequireSuccess(HlsxCompiler.Compile(Pixel, target, "main", ShaderStage.Pixel, true));
            var metadata = Assert.IsType<HlsxProgramReflection>(reflected.Reflection);
            Assert.Equal(target, metadata.Target);
            if(target is ShaderTarget.Spirv or ShaderTarget.GlslEs)
            {
                var stage = Assert.Single(metadata.SpirvStages);
                Assert.Equal(ShaderStage.Pixel, stage.Stage);
                Assert.NotEmpty(stage.EntryPoints);
                Assert.Contains(stage.Resources, resource => resource.Kind == HlsxSpirvResourceKind.UniformBuffer && resource.BufferLayout != null);
                if(target == ShaderTarget.GlslEs)
                {
                    Assert.Equal(HlsxReflectionOrigin.WebGlIntermediateSpirv, metadata.Origin);
                    Assert.Equal(reflected.WebGl!.UniformBlocks, metadata.WebGlUniformBlocks);
                    Assert.Equal(reflected.WebGl.SampledImages, metadata.WebGlSampledImages);
                }
                else Assert.Equal(HlsxReflectionOrigin.EmittedSpirv, metadata.Origin);
            }
            else
            {
                Assert.Equal(HlsxReflectionOrigin.LinkedSlangLayout, metadata.Origin);
                Assert.Empty(metadata.SpirvStages);
                var layout = Assert.IsType<SlangProgramLayout>(metadata.DeclaredLayout);
                Assert.Single(layout.EntryPoints);
                Assert.Contains(layout.Globals, global => global.Name == "ShaderParams");
            }
        }
    }

    [NativeSlangFact]
    public void LinkedReflectionRetainsBothStagesAndTheirProgramScope()
    {
        foreach(var target in new[] { ShaderTarget.Hlsl, ShaderTarget.Spirv, ShaderTarget.Glsl, ShaderTarget.GlslEs, ShaderTarget.Metal, ShaderTarget.Wgsl })
        {
            var result = HlsxCompiler.CompileGraphicsPipeline(Graphics, target, "vertexMain", "pixelMain", true);
            Assert.True(result.Succeeded, $"{target}: {result.NativeDiagnostics}");
            var metadata = Assert.IsType<HlsxProgramReflection>(result.Reflection);
            if(target is ShaderTarget.Spirv or ShaderTarget.GlslEs)
                Assert.Equal(new[] { ShaderStage.Vertex, ShaderStage.Pixel }, metadata.SpirvStages.Select(stage => stage.Stage));
            else
                Assert.Equal(2, metadata.DeclaredLayout!.EntryPoints.Count);
        }
    }

    [NativeSlangFact]
    public void NestedDeclaredBufferLayoutRetainsArrayAndFieldCoordinates()
    {
        const string source = """
            struct Layer { float4 color; float4 weights; };
            cbuffer ShaderParams : register(b0) { Layer layers[2]; };
            float4 main(float4 pos : SV_POSITION) : SV_TARGET { return layers[1].color + layers[0].weights; }
            """;
        var result = RequireSuccess(HlsxCompiler.Compile(source, ShaderTarget.Hlsl, "main", ShaderStage.Pixel, true));
        var layout = result.Reflection!.DeclaredLayout!;
        var buffer = Assert.Single(layout.Globals.Where(global => global.Name == "ShaderParams"));
        var array = Assert.Single(buffer.Type.ElementType!.Fields).Type;
        Assert.Equal(SlangLayoutTypeKind.Array, array.Kind);
        Assert.Equal<ulong?>(2, array.ElementCount);
        Assert.Equal<ulong?>(32, array.ArrayElementStride);
        var fields = array.ElementType!.Fields;
        Assert.Equal(new[] { "color", "weights" }, fields.Select(field => field.Name));
        Assert.Equal<ulong?>(16, Assert.Single(fields[1].Coordinates.Where(coordinate => coordinate.Category == SlangLayoutCategory.Uniform)).Offset);
    }

    [NativeSlangFact]
    public void ComputeReflectionRetainsStorageResourceAccessAndStage()
    {
        const string source = "RWStructuredBuffer<uint> values : register(u0); [numthreads(1, 1, 1)] void computeMain(uint3 id : SV_DispatchThreadID) { values[id.x] = 42; }";
        var result = RequireSuccess(HlsxCompiler.Compile(source, ShaderTarget.Hlsl, "computeMain", ShaderStage.Compute, true));
        var layout = result.Reflection!.DeclaredLayout!;
        var resource = Assert.Single(layout.Globals.Where(global => global.Name == "values"));
        Assert.Equal(SlangLayoutTypeKind.Resource, resource.Type.Kind);
        Assert.Equal<uint?>(2, resource.Type.ResourceAccess); // native read/write enumerant
        Assert.Contains(resource.Coordinates, coordinate => coordinate.Category == SlangLayoutCategory.UnorderedAccess);
        Assert.Equal(6u, Assert.Single(layout.EntryPoints).Stage); // native compute stage enumerant
        var spirv = RequireSuccess(HlsxCompiler.Compile(source, ShaderTarget.Spirv, "computeMain", ShaderStage.Compute, true));
        var stage = Assert.Single(spirv.Reflection!.SpirvStages);
        Assert.Equal(ShaderStage.Compute, stage.Stage);
        Assert.Equal(5u, Assert.Single(stage.EntryPoints).ExecutionModel);
        Assert.Contains(stage.Resources, descriptor => descriptor.Kind == HlsxSpirvResourceKind.StorageBuffer);
    }

    [NativeSlangFact]
    public void NativeSpirvPushConstantBlockHasNoDescriptorBinding()
    {
        const string source = """
            struct PushValues { float4 tint; float4 weights; };
            [[vk::push_constant]] ConstantBuffer<PushValues> values;
            float4 main() : SV_TARGET { return values.tint + values.weights; }
            """;
        var emitted = SlangNativeRuntime.GetRequiredRuntime().EmitPixelSpirv(source, "main", SlangNativeSourceLanguage.Slang);
        Assert.True(emitted.Succeeded, emitted.Diagnostics);
        var module = HlsxSpirvReflection.ReadModule(emitted.Code!);
        var block = Assert.Single(module.PushConstants);
        Assert.DoesNotContain(module.Resources, resource => resource.Id == block.Id);
        Assert.Equal(new uint?[] { 0, 16 }, block.Layout.Members.Select(member => member.Offset));
        Assert.Equal<ulong?>(32, block.Layout.OccupiedByteCount);
    }

    // Shared logical resources across all eight targets; native register coordinates
    // are checked in their own binding spaces, never equated to SPIR-V descriptor indices.
    const string SharedResources = """
        cbuffer ShaderParams : register(b0) { float4 tint; float4 weights; };
        Texture2D<float4> photo : register(t2); // [Media("Photo")]
        SamplerState photoSampler : register(s4); // [Sampler(Filter=Linear, Address=Clamp)]
        float4 main(float4 pos : SV_POSITION) : SV_TARGET
        {
            return photo.Sample(photoSampler, pos.xy * 0.01) * tint + weights;
        }
        """;

    [NativeSlangFact]
    public void ResourceIdentityAndCoordinatesAcrossPortableTargets()
    {
        foreach(var target in new[] { ShaderTarget.Hlsl, ShaderTarget.Spirv, ShaderTarget.Glsl, ShaderTarget.GlslEs, ShaderTarget.Metal, ShaderTarget.Wgsl })
        {
            var result = RequireSuccess(HlsxCompiler.Compile(SharedResources, target, "main", ShaderStage.Pixel, true));
            var metadata = result.Reflection!;
            if(target is ShaderTarget.Spirv or ShaderTarget.GlslEs)
            {
                var resources = Assert.Single(metadata.SpirvStages).Resources;
                var buffer = Assert.Single(resources.Where(resource => resource.Name == "ShaderParams"));
                Assert.Equal(HlsxSpirvResourceKind.UniformBuffer, buffer.Kind);
                Assert.Equal<ulong?>(32, buffer.BufferLayout!.OccupiedByteCount);
                Assert.Equal(new uint?[] { 0, 16 }, buffer.Members.Select(member => member.Offset));
                Assert.NotNull(buffer.DescriptorSet);
                Assert.Contains(resources, resource => (resource.Kind is HlsxSpirvResourceKind.SampledImage or HlsxSpirvResourceKind.CombinedImageSampler) && resource.ImageLayout?.Dimension == 1);
                if(target == ShaderTarget.GlslEs)
                {
                    var sampled = Assert.Single(metadata.WebGlSampledImages!);
                    Assert.Equal("photo", sampled.TextureName);
                    Assert.Equal("photoSampler", sampled.SamplerName);
                    Assert.Equal(2, sampled.TextureRegister);
                    Assert.Equal<int?>(4, sampled.SamplerRegister);
                    Assert.Contains(sampled.Name, result.WebGl!.FragmentSource);
                }
            }
            else
            {
                var globals = metadata.DeclaredLayout!.Globals;
                var buffer = Assert.Single(globals.Where(global => global.Name == "ShaderParams"));
                var fields = buffer.Type.ElementType!.Fields;
                Assert.Equal(new[] { "tint", "weights" }, fields.Select(field => field.Name));
                Assert.Equal(new ulong?[] { 0, 16 }, fields.Select(field => Assert.Single(field.Coordinates.Where(c => c.Category == SlangLayoutCategory.Uniform)).Offset));
                Assert.Contains(globals, global => global.Name == "photo" && global.Coordinates.Count > 0);
                Assert.Contains(globals, global => global.Name == "photoSampler" && global.Coordinates.Count > 0);
            }
        }
    }

    [NativeDxbcFact]
    public void DxbcReflectsEmittedResourceRegistersAndStageSignatures() => VerifyDirectX(ShaderTarget.Dxbc, HlsxReflectionOrigin.EmittedDxbc);

    [NativeDxilFact]
    public void DxilReflectsEmittedResourceRegistersAndStageSignatures() => VerifyDirectX(ShaderTarget.Dxil, HlsxReflectionOrigin.EmittedDxil);

    static void VerifyDirectX(ShaderTarget target, HlsxReflectionOrigin expectedOrigin)
    {
        var result = RequireSuccess(HlsxCompiler.Compile(SharedResources, target, "main", ShaderStage.Pixel, true));
        var metadata = result.Reflection!;
        Assert.Equal(expectedOrigin, metadata.Origin);
        Assert.NotNull(metadata.DeclaredLayout);
        var stage = Assert.Single(metadata.DirectXStages);
        Assert.Equal(ShaderStage.Pixel, stage.Stage);
        var artifact = stage.Artifact;
        Assert.Contains(artifact.Resources, binding => binding.Kind == DirectXResourceKind.Texture && binding.Register == 2 && binding.Count == 1);
        Assert.Contains(artifact.Resources, binding => binding.Kind == DirectXResourceKind.Sampler && binding.Register == 4 && binding.Count == 1);
        var constant = Assert.Single(artifact.Resources.Where(binding => binding.Kind == DirectXResourceKind.ConstantBuffer && binding.Name == "ShaderParams"));
        Assert.Equal(0u, constant.Register);
        Assert.Equal<uint?>(target == ShaderTarget.Dxil ? 0u : null, constant.RegisterSpace);
        var buffer = Assert.Single(artifact.Buffers.Where(buffer => buffer.Name == constant.Name));
        Assert.Equal(32u, buffer.Size);
        // The emitted buffer may contain two variables or a single structure
        // containing both fields. Verify physical leaf coordinates, not the
        // compiler's choice of top-level variable representation.
        List<uint> offsets = [];
        foreach(var variable in buffer.Variables)
        {
            int start = offsets.Count;
            CollectFloat4Offsets(variable.Type, variable.Offset, offsets);
            Assert.Equal(checked((uint)(offsets.Count - start) * 16u), variable.Size);
        }
        Assert.Equal(new uint[] { 0, 16 }, offsets.OrderBy(offset => offset));
        Assert.Contains(artifact.Outputs, parameter => string.Equals(parameter.Semantic, "SV_Target", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(metadata.SpirvStages);
        Assert.Null(RequireSuccess(HlsxCompiler.Compile(SharedResources, target)).Reflection);

        var linked = HlsxCompiler.CompileGraphicsPipeline(Graphics, target, "vertexMain", "pixelMain", true);
        Assert.True(linked.Succeeded, $"{target}: {string.Join(Environment.NewLine, linked.Diagnostics.Select(d => d.Message))}\n{linked.NativeDiagnostics}");
        Assert.Equal(expectedOrigin, linked.Reflection!.Origin);
        Assert.Equal(new[] { ShaderStage.Vertex, ShaderStage.Pixel }, linked.Reflection.DirectXStages.Select(entry => entry.Stage));
        Assert.Contains(linked.Reflection.DirectXStages[0].Artifact.Inputs, parameter => string.Equals(parameter.Semantic, "POSITION", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(linked.Reflection.DirectXStages[1].Artifact.Outputs, parameter => string.Equals(parameter.Semantic, "SV_Target", StringComparison.OrdinalIgnoreCase));

        const string compute = "RWStructuredBuffer<uint> values : register(u0); [numthreads(1, 1, 1)] void computeMain(uint3 id : SV_DispatchThreadID) { values[id.x] = 42; }";
        var computeResult = RequireSuccess(HlsxCompiler.Compile(compute, target, "computeMain", ShaderStage.Compute, true));
        var computeStage = Assert.Single(computeResult.Reflection!.DirectXStages);
        Assert.Equal(ShaderStage.Compute, computeStage.Stage);
        Assert.Contains(computeStage.Artifact.Resources, binding => binding.Kind == DirectXResourceKind.RWStructuredBuffer && binding.Register == 0);
    }

    // This helper is intentionally specific to SharedResources, which contains
    // two non-array float4 fields. It is not a general layout/stride calculator.
    static void CollectFloat4Offsets(DirectXTypeLayout type, uint offset, List<uint> offsets)
    {
        Assert.Equal(0u, type.Elements);
        if(type.Class == DirectXVariableClass.Struct)
        {
            Assert.NotEmpty(type.Members);
            foreach(var member in type.Members)
                CollectFloat4Offsets(member.Type, checked(offset + member.Type.Offset), offsets);
            return;
        }

        Assert.Equal(DirectXVariableClass.Vector, type.Class);
        Assert.Equal(1u, type.Rows);
        Assert.Equal(4u, type.Columns);
        Assert.Equal(3u, type.ScalarType); // D3D_SVT_FLOAT
        Assert.Empty(type.Members);
        offsets.Add(offset);
    }

    [NativeDxbcFact]
    public void DxbcReflectsOptimizedArtifactInsteadOfSourceDeclarations()
    {
        const string source = """
            struct Layer { float4 color; float4 weights; };
            cbuffer Constants : register(b2) { Layer layers[2]; };
            Texture2D<float4> unusedTexture : register(t7);
            float4 main() : SV_TARGET { return layers[1].color + layers[0].weights; }
            """;
        byte[] code = SlangDxbcCompiler.CompileHlsl(source, "main", "ps_5_0", 0).ToArray();
        var artifact = DirectXReflectionReader.ReadDxbc(code);
        Assert.DoesNotContain(artifact.Resources, resource => resource.Name == "unusedTexture");
        Assert.Contains(artifact.Resources, resource => resource.Kind == DirectXResourceKind.ConstantBuffer && resource.Register == 2);
        var buffer = Assert.Single(artifact.Buffers);
        Assert.Equal(64u, buffer.Size);
        var array = Assert.Single(buffer.Variables).Type;
        Assert.Equal(2u, array.Elements);
        Assert.Equal(new[] { "color", "weights" }, array.Members.Select(member => member.Name));
        Assert.Equal(new uint[] { 0, 16 }, array.Members.Select(member => member.Type.Offset));
    }

    [NativeSlangFact]
    public void ReportsOptInReflectionCompilationCost()
    {
        foreach(var target in new[] { ShaderTarget.Hlsl, ShaderTarget.Spirv, ShaderTarget.Glsl, ShaderTarget.GlslEs, ShaderTarget.Metal, ShaderTarget.Wgsl })
            ReportCost(target);
    }

    [NativeDxbcFact]
    public void ReportsDxbcReflectionCompilationCost() => ReportCost(ShaderTarget.Dxbc);

    [NativeDxilFact]
    public void ReportsDxilReflectionCompilationCost() => ReportCost(ShaderTarget.Dxil);

    void ReportCost(ShaderTarget target)
    {
        const int samples = 5;
        _ = RequireSuccess(HlsxCompiler.Compile(Pixel, target));
        _ = RequireSuccess(HlsxCompiler.Compile(Pixel, target, "main", ShaderStage.Pixel, true));
        double[] ordinary = new double[samples], reflected = new double[samples];
        for(int i = 0; i < samples; i++)
        {
            if(i % 2 == 0)
            {
                ordinary[i] = Measure(target, false);
                reflected[i] = Measure(target, true);
            }
            else
            {
                reflected[i] = Measure(target, true);
                ordinary[i] = Measure(target, false);
            }
        }
        Array.Sort(ordinary);
        Array.Sort(reflected);
        output.WriteLine($"{target}: median ordinary={ordinary[samples / 2]:F3} ms, reflection={reflected[samples / 2]:F3} ms");
    }

    static double Measure(ShaderTarget target, bool capture)
    {
        var timer = Stopwatch.StartNew();
        _ = RequireSuccess(HlsxCompiler.Compile(Pixel, target, "main", ShaderStage.Pixel, capture));
        return timer.Elapsed.TotalMilliseconds;
    }

    static HlsxCompilationResult RequireSuccess(HlsxCompilationResult result)
    {
        Assert.True(result.Succeeded, $"{result.Target}: {string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}\n{result.NativeDiagnostics}");
        return result;
    }
}
