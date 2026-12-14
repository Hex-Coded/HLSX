using System.Buffers.Binary;
using Hlsx.Compiler;
using Hlsx.Language.Diagnostics;
using Xunit;
using Hlsx.Language.Compilation.Spirv;

namespace Hlsx.Cli.Tests;

public sealed class SpirvPipelineTests
{
    const uint OpEntryPoint = 15;
    const uint OpDecorate = 71;
    const uint Binding = 33;
    const uint DescriptorSet = 34;
    const uint VertexExecutionModel = 0;
    const uint FragmentExecutionModel = 4;
    const string Source = """
        cbuffer ShaderParams : register(b0) { float4 tint; };
        struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings vertexMain(float4 pos : POSITION) { Varyings result; result.position = pos; result.uv = pos.xy * tint.xy; return result; }
        float4 pixelMain(Varyings input) : SV_TARGET { return float4(input.uv, tint.zw); }
        """;

    [NativeSlangFact]
    public void LinkedProgramEmitsBothExecutionModelsAndSharedDescriptor()
    {
        HlsxSpirvPipelineCompilationResult result = HlsxCompiler.CompileSpirvPipeline(Source, "vertexMain", "pixelMain");
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxSpirvPipeline pipeline = Assert.IsType<HlsxSpirvPipeline>(result.Pipeline);
        Assert.Equal("vertexMain", pipeline.VertexEntryPoint);
        Assert.Equal("pixelMain", pipeline.FragmentEntryPoint);
        Assert.Equal(VertexExecutionModel, Assert.Single(Instructions(pipeline.VertexSpirv, OpEntryPoint))[1]);
        Assert.Equal(FragmentExecutionModel, Assert.Single(Instructions(pipeline.FragmentSpirv, OpEntryPoint))[1]);
        Assert.Equal(Assert.Single(Descriptors(pipeline.VertexSpirv)), Assert.Single(Descriptors(pipeline.FragmentSpirv)));
        HlsxSpirvResource vertexBlock = Assert.Single(HlsxSpirvReflection.ReadResources(pipeline.VertexSpirv));
        HlsxSpirvResource fragmentBlock = Assert.Single(HlsxSpirvReflection.ReadResources(pipeline.FragmentSpirv));
        Assert.Equal(HlsxSpirvResourceKind.UniformBuffer, vertexBlock.Kind);
        Assert.Equal(vertexBlock.Kind, fragmentBlock.Kind);
        Assert.Equal(vertexBlock.DescriptorSet, fragmentBlock.DescriptorSet);
        Assert.Equal(vertexBlock.Binding, fragmentBlock.Binding);
        Assert.Equal(vertexBlock.Name, fragmentBlock.Name);
        Assert.Equal(Assert.Single(vertexBlock.Members).Offset, Assert.Single(fragmentBlock.Members).Offset);
    }

    [Fact]
    public void InvalidVertexStageDoesNotInvokeNativeCompiler()
    {
        string source = Source.Replace("pos.xy * tint.xy", "pos.xy * AA.Fill(pos.x)", StringComparison.Ordinal);
        HlsxSpirvPipelineCompilationResult result = HlsxCompiler.CompileSpirvPipeline(source, "vertexMain", "pixelMain");
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Pipeline);
        Assert.Null(result.NativeDiagnostics);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.StandardLibraryStageUnavailable);
    }

    [NativeSlangFact]
    public void ExplicitRootsDoNotInheritUnselectedMainStage()
    {
        string source = Source.Replace("vertexMain", "main", StringComparison.Ordinal).Replace("pos.xy * tint.xy", "pos.xy * AA.Fill(pos.x, 0.1)", StringComparison.Ordinal);
        HlsxSpirvPipelineCompilationResult result = HlsxCompiler.CompileSpirvPipeline(source, "main", "pixelMain");
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
    }

    [NativeSlangFact]
    public void MissingFragmentReturnsNoPartialPipeline()
    {
        HlsxSpirvPipelineCompilationResult result = HlsxCompiler.CompileSpirvPipeline(Source, "vertexMain", "missingFragment");
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Pipeline);
        Assert.False(string.IsNullOrWhiteSpace(result.NativeDiagnostics));
    }

    [Fact]
    public void EmptySourceAndDuplicateRootsFailBeforeNativeCompilation()
    {
        Assert.Throws<ArgumentException>(() => HlsxCompiler.CompileSpirvPipeline(Source, "vertexMain", "vertexMain"));
        HlsxSpirvPipelineCompilationResult result = HlsxCompiler.CompileSpirvPipeline("", "vertexMain", "pixelMain");
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Pipeline);
        Assert.Null(result.NativeDiagnostics);
    }

    static IEnumerable<(uint Set, uint Slot)> Descriptors(byte[] code)
    {
        uint[][] decorations = Instructions(code, OpDecorate).Where(instruction => instruction.Length == 4).ToArray();
        Dictionary<uint, uint> sets = decorations.Where(instruction => instruction[2] == DescriptorSet).ToDictionary(instruction => instruction[1], instruction => instruction[3]);
        return decorations.Where(instruction => instruction[2] == Binding).Select(instruction => (sets[instruction[1]], instruction[3]));
    }

    static List<uint[]> Instructions(byte[] code, uint opcode)
    {
        Assert.True(code.Length >= 20 && code.Length % sizeof(uint) == 0);
        Assert.Equal(0x07230203u, BinaryPrimitives.ReadUInt32LittleEndian(code));
        List<uint[]> result = [];
        for(int offset = 20; offset < code.Length;)
        {
            uint first = BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan(offset));
            int words = (int)(first >> 16);
            Assert.InRange(words, 1, (code.Length - offset) / sizeof(uint));
            if((first & 0xffff) == opcode)
            {
                uint[] instruction = new uint[words];
                for(int index = 0; index < words; index++) instruction[index] = BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan(offset + index * sizeof(uint)));
                result.Add(instruction);
            }
            offset += words * sizeof(uint);
        }
        return result;
    }
}
