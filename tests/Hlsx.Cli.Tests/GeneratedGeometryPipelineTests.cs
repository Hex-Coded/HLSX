using System.Text;
using Hlsx.Compiler;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Vertex;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class GeneratedGeometryPipelineTests
{
    const string GridSource = """
        VertexData Build(VertexData vertex, InstanceData instance) // [Vertex(Topology=Grid, Columns=3, Rows=2, Instances=4, BoundsScale=1.25)]
        {
            vertex.Color = float4(vertex.UV, instance.Index01, 1.0);
            return vertex;
        }
        float4 main(PixelData pixel) : SV_TARGET { return pixel.Color; }
        """;

    [NativeSlangFact]
    public void GeneratedGeometryParticipatesInProgramReflection()
    {
        var result = HlsxCompiler.CompileGraphicsPipeline(GridSource, ShaderTarget.Spirv, true);
        Assert.True(result.Succeeded, result.NativeDiagnostics);
        Assert.Equal(2, result.Reflection!.SpirvStages.Count);
        Assert.NotNull(result.Pipeline!.GeneratedVertex);
    }

    [NativeSlangFact]
    public void GeneratedGridEmitsLinkedHlslSpirvAndWebGlWithDrawMetadata()
    {
        foreach(ShaderTarget target in new[] { ShaderTarget.Hlsl, ShaderTarget.Spirv, ShaderTarget.GlslEs })
        {
            HlsxGraphicsPipeline pipeline = Compile(GridSource, target);
            HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(pipeline.GeneratedVertex);
            Assert.Equal(HlsxVertexTopology.Grid, declaration.Topology);
            Assert.Equal(36, declaration.VerticesPerInstance);
            Assert.Equal(4, declaration.InstanceCount);
            Assert.Equal(144L, declaration.TotalVertexInvocations);
            Assert.Equal(1.25f, declaration.BoundsScale);
            if(target == ShaderTarget.Hlsl)
            {
                Assert.Contains("SV_VertexID", Encoding.UTF8.GetString(pipeline.VertexCode), StringComparison.OrdinalIgnoreCase);
                Assert.Contains("SV_InstanceID", Encoding.UTF8.GetString(pipeline.VertexCode), StringComparison.OrdinalIgnoreCase);
            }
            else if(target == ShaderTarget.Spirv)
            {
                Assert.Equal(0x07230203u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pipeline.VertexCode));
                Assert.Equal(0x07230203u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pipeline.FragmentCode));
            }
            else
            {
                HlsxWebGlPipeline webGl = Assert.IsType<HlsxWebGlPipeline>(pipeline.WebGl);
                Assert.Contains("gl_VertexID", webGl.VertexSource);
                Assert.Contains("gl_InstanceID", webGl.VertexSource);
                Assert.Contains(webGl.UniformBlocks, block => block.SourceRegister == HlsxConventions.CBuffer.DrawRegister);
            }
        }
    }

    [NativeSlangFact]
    public void OtherGeneratedTopologiesPreserveTheirInvocationContracts()
    {
        foreach((string annotation, HlsxVertexTopology topology, int count) in new[]
        {
            ("Topology=Quad", HlsxVertexTopology.Quad, 6),
            ("Topology=Ribbon, Segments=5", HlsxVertexTopology.Ribbon, 30),
            ("Topology=Triangles, Triangles=7, Position=Clip", HlsxVertexTopology.Triangles, 21)
        })
        {
            string source = "VertexData Build(VertexData vertex) // [Vertex(" + annotation + ")]\n{ vertex.ClipPosition = float4(vertex.Local, 0.5, 1.0); return vertex; }\nfloat4 main(PixelData pixel) : SV_TARGET { return float4(pixel.UV, 0.0, 1.0); }";
            HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(Compile(source, ShaderTarget.Spirv).GeneratedVertex);
            Assert.Equal(topology, declaration.Topology);
            Assert.Equal(count, declaration.VerticesPerInstance);
            Assert.Equal(1, declaration.InstanceCount);
        }
    }

    [NativeSlangFact]
    public void GeneratedGridEmitsGlslMetalAndWgslWithInvocationBuiltins()
    {
        foreach((ShaderTarget target, string vertexIdPattern, string instanceIdPattern, string positionPattern, string fragmentPattern) in new[]
        {
            (ShaderTarget.Glsl, @"\bgl_Vertex(?:ID|Index)\b", @"\bgl_Instance(?:ID|Index)\b", @"\bgl_Position\b", @"\bout\s+\w+\s+\w+"),
            (ShaderTarget.Metal, @"\bvertex_id\b", @"\binstance_id\b", @"\[\[\s*position\s*\]\]", @"\bfragment\b"),
            (ShaderTarget.Wgsl, @"@builtin\s*\(\s*vertex_index\s*\)", @"@builtin\s*\(\s*instance_index\s*\)", @"@builtin\s*\(\s*position\s*\)", @"@fragment\b")
        })
        {
            HlsxGraphicsPipeline pipeline = Compile(GridSource, target);
            HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(pipeline.GeneratedVertex);
            Assert.Equal(HlsxVertexTopology.Grid, declaration.Topology);
            Assert.Equal(36, declaration.VerticesPerInstance);
            Assert.Equal(4, declaration.InstanceCount);
            Assert.Equal(144L, declaration.TotalVertexInvocations);
            Assert.Equal(1.25f, declaration.BoundsScale);
            string vertexSource = Encoding.UTF8.GetString(pipeline.VertexCode);
            string fragmentSource = Encoding.UTF8.GetString(pipeline.FragmentCode);
            Assert.Matches(vertexIdPattern, vertexSource);
            Assert.Matches(instanceIdPattern, vertexSource);
            Assert.Matches(positionPattern, vertexSource);
            Assert.Matches(fragmentPattern, fragmentSource);
            Assert.Null(pipeline.WebGl);
        }
    }

    [NativeSlangFact]
    public void GeneratedClipTrianglesEmitAllRemainingTextTargets()
    {
        const string source = "VertexData Build(VertexData vertex) // [Vertex(Topology=Triangles, Triangles=7, Position=Clip)]\n{ vertex.ClipPosition = float4(vertex.Local, 0.5, 1.0); return vertex; }\nfloat4 main(PixelData pixel) : SV_TARGET { return float4(pixel.UV, 0.0, 1.0); }";
        foreach(ShaderTarget target in new[] { ShaderTarget.Glsl, ShaderTarget.Metal, ShaderTarget.Wgsl })
        {
            HlsxVertexDeclaration declaration = Assert.IsType<HlsxVertexDeclaration>(Compile(source, target).GeneratedVertex);
            Assert.Equal(HlsxVertexTopology.Triangles, declaration.Topology);
            Assert.Equal(21, declaration.VerticesPerInstance);
            Assert.Equal(1, declaration.InstanceCount);
            Assert.True(declaration.UsesClipPosition);
        }
    }

    [NativeDxbcFact]
    public void GeneratedGridEmitsDxbcStages()
    {
        HlsxGraphicsPipeline pipeline = Compile(GridSource, ShaderTarget.Dxbc);
        Assert.True(pipeline.VertexCode.AsSpan(0, 4).SequenceEqual("DXBC"u8));
        Assert.True(pipeline.FragmentCode.AsSpan(0, 4).SequenceEqual("DXBC"u8));
    }

    [NativeDxilFact]
    public void GeneratedGridEmitsDxilStages()
    {
        HlsxGraphicsPipeline pipeline = Compile(GridSource, ShaderTarget.Dxil);
        Hlsx.Slang.SlangDxilContainer.Validate(pipeline.VertexCode);
        Hlsx.Slang.SlangDxilContainer.Validate(pipeline.FragmentCode);
    }

    [Fact]
    public void InvalidVertexStageAndMissingDeclarationFailBeforeNativeCompilation()
    {
        string invalid = GridSource.Replace("instance.Index01", "AA.Fill(vertex.UV.x)", StringComparison.Ordinal);
        foreach(ShaderTarget target in Enum.GetValues<ShaderTarget>())
        {
            HlsxGraphicsPipelineCompilationResult invalidResult = HlsxCompiler.CompileGraphicsPipeline(invalid, target);
            Assert.Equal(HlsxCompilationStatus.ShaderError, invalidResult.Status);
            Assert.Contains(invalidResult.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
            Assert.Null(invalidResult.Pipeline);
            Assert.Null(invalidResult.NativeDiagnostics);
        }
        HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileGraphicsPipeline("float4 main() : SV_TARGET { return 1.0; }", ShaderTarget.Spirv);
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Pipeline);
        Assert.Null(result.NativeDiagnostics);
    }

    static HlsxGraphicsPipeline Compile(string source, ShaderTarget target)
    {
        HlsxGraphicsPipelineCompilationResult result = HlsxCompiler.CompileGraphicsPipeline(source, target);
        Assert.True(result.Succeeded, $"{target}: {string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}\n{result.NativeDiagnostics}");
        HlsxGraphicsPipeline pipeline = Assert.IsType<HlsxGraphicsPipeline>(result.Pipeline);
        Assert.Equal(HlsxConventions.Vertex.GeneratedEntryPoint, pipeline.VertexEntryPoint);
        Assert.Equal(HlsxConventions.Shader.EntryPoint, pipeline.FragmentEntryPoint);
        Assert.NotEmpty(pipeline.VertexCode);
        Assert.NotEmpty(pipeline.FragmentCode);
        return pipeline;
    }
}
