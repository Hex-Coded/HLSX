using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Hlsx.Compiler;
using Hlsx.Language.Analysis;
using Xunit;

namespace Hlsx.Cli.Tests;

public sealed class NativeShaderStageTests
{
    const string VertexSource = "float4 vertexMain(float4 position : POSITION) : SV_POSITION { return position; }";
    const string ComputeSource = "RWStructuredBuffer<uint> values : register(u0); [numthreads(1, 1, 1)] void computeMain(uint3 id : SV_DispatchThreadID) { values[id.x] = 42; }";

    [Fact]
    public void StageSelectionPreservesPixelDefaultAndRejectsInvalidArguments()
    {
        Assert.Equal(ShaderStage.Pixel, HlsxCompiler.Compile("", ShaderTarget.Spirv).Stage);
        Assert.Throws<ArgumentOutOfRangeException>(() => HlsxCompiler.Compile(VertexSource, ShaderTarget.Spirv, "vertexMain", (ShaderStage)int.MaxValue));
        Assert.Equal(ShaderStage.Compute, Hlsx.Cli.CliOptions.Parse(["validate", "shader.hlsx", "--stage", "compute"]).Stage);
        using JsonDocument unknown = CliTestWorkspace.RunJson(2, "validate", "shader.hlsx", "--stage", "mesh");
        using JsonDocument duplicate = CliTestWorkspace.RunJson(2, "validate", "shader.hlsx", "--stage", "pixel", "--stage", "vertex");
        using JsonDocument inspect = CliTestWorkspace.RunJson(2, "inspect", "shader.hlsx", "--stage", "vertex");
    }

    [Fact]
    public void WebGlRejectsNonFragmentStagesBeforeNativeCompilation()
    {
        foreach(ShaderStage stage in new[] { ShaderStage.Vertex, ShaderStage.Compute })
        {
            (string source, string entry) = Input(stage);
            HlsxCompilationResult result = HlsxCompiler.Compile(source, ShaderTarget.GlslEs, entry, stage);
            Assert.Equal(stage, result.Stage);
            Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
            Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "UNSUPPORTED_STAGE");
            Assert.Null(result.Code);
            Assert.Null(result.WebGl);
            Assert.Null(result.NativeDiagnostics);
        }
    }

    [NativeSlangFact]
    public void ExplicitStagesEmitSpirvWithCorrectExecutionModelsThroughApiAndCli()
    {
        foreach(ShaderStage stage in new[] { ShaderStage.Vertex, ShaderStage.Compute })
        {
            (string source, string entry) = Input(stage);
            HlsxCompilationResult result = RequireSuccess(HlsxCompiler.Compile(HlsxDocumentAnalyzer.Analyze(source), ShaderTarget.Spirv, entry, stage), stage, entry);
            uint model = stage == ShaderStage.Vertex ? 0u : 5u;
            AssertSpirvExecutionModel(result.Code!, model);
            using CliTestWorkspace workspace = new();
            string input = workspace.WriteShader(source);
            string stageName = stage.ToString().ToLowerInvariant();
            using JsonDocument validation = CliTestWorkspace.RunJson(0, "validate", input, "--stage", stageName, "--entry", entry);
            Assert.Equal(stageName, validation.RootElement.GetProperty("stage").GetString());
            Assert.Single(Directory.GetFiles(workspace.Root));
            using JsonDocument compilation = CliTestWorkspace.RunJson(0, "compile", input, "--target", "spirv", "--stage", stageName, "--entry", entry);
            Assert.Equal(entry, compilation.RootElement.GetProperty("entryPoint").GetString());
            AssertSpirvExecutionModel(File.ReadAllBytes(compilation.RootElement.GetProperty("output").GetString()!), model);
        }
    }

    [NativeSlangFact]
    public void ExplicitVertexAndComputeStagesEmitNativeTextForAllApplicableTargets()
    {
        foreach(ShaderStage stage in new[] { ShaderStage.Vertex, ShaderStage.Compute })
        {
            (string source, string entry) = Input(stage);
            bool vertex = stage == ShaderStage.Vertex;
            foreach((ShaderTarget target, string pattern) in new[]
            {
                (ShaderTarget.Hlsl, vertex ? @"\bSV_POSITION\b" : @"\bnumthreads\s*\("),
                (ShaderTarget.Glsl, vertex ? @"\bgl_Position\b" : @"\blocal_size_x\b"),
                (ShaderTarget.Metal, vertex ? @"\bvertex\b" : @"\bkernel\b"),
                (ShaderTarget.Wgsl, vertex ? @"@vertex\b" : @"@compute\b")
            })
            {
                HlsxCompilationResult result = RequireSuccess(HlsxCompiler.Compile(source, target, entry, stage), stage, entry);
                Assert.Matches(new System.Text.RegularExpressions.Regex(pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase), Encoding.UTF8.GetString(result.Code!));
            }
        }
    }

    [NativeDxbcFact]
    public void ExplicitStagesEmitDxbcWithCorrectProgramTypes()
    {
        foreach(ShaderStage stage in new[] { ShaderStage.Vertex, ShaderStage.Compute })
        {
            (string source, string entry) = Input(stage);
            HlsxCompilationResult result = RequireSuccess(HlsxCompiler.Compile(source, ShaderTarget.Dxbc, entry, stage), stage, entry);
            AssertDirectXProgramType(result.Code!, stage == ShaderStage.Vertex ? 1u : 5u, false);
        }
    }

    [NativeDxilFact]
    public void ExplicitStagesEmitDxilWithCorrectProgramTypes()
    {
        foreach(ShaderStage stage in new[] { ShaderStage.Vertex, ShaderStage.Compute })
        {
            (string source, string entry) = Input(stage);
            HlsxCompilationResult result = RequireSuccess(HlsxCompiler.Compile(source, ShaderTarget.Dxil, entry, stage), stage, entry);
            Hlsx.Slang.SlangDxilContainer.Validate(result.Code!);
            AssertDirectXProgramType(result.Code!, stage == ShaderStage.Vertex ? 1u : 5u, true);
        }
    }

    [NativeSlangFact]
    public void MissingComputeEntryRetainsNativeDiagnosticsAndWritesNoOutput()
    {
        HlsxCompilationResult result = HlsxCompiler.Compile(ComputeSource, ShaderTarget.Spirv, "missingEntry", ShaderStage.Compute);
        Assert.Equal(ShaderStage.Compute, result.Stage);
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.NativeDiagnostics));
        using CliTestWorkspace workspace = new();
        string input = workspace.WriteShader(ComputeSource);
        using JsonDocument report = CliTestWorkspace.RunJson(1, "compile", input, "--target", "spirv", "--stage", "compute", "--entry", "missingEntry");
        Assert.Single(Directory.GetFiles(workspace.Root));
    }

    static (string Source, string Entry) Input(ShaderStage stage) => stage == ShaderStage.Vertex ? (VertexSource, "vertexMain") : (ComputeSource, "computeMain");

    static HlsxCompilationResult RequireSuccess(HlsxCompilationResult result, ShaderStage stage, string entry)
    {
        Assert.True(result.Succeeded, $"{result.Target}/{stage}: {string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}\n{result.NativeDiagnostics}");
        Assert.Equal(stage, result.Stage);
        Assert.Equal(entry, result.EntryPoint);
        Assert.NotNull(result.Code);
        Assert.NotEmpty(result.Code!);
        Assert.Null(result.WebGl);
        return result;
    }

    static uint ReadWord(byte[] code, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(code.AsSpan(offset, sizeof(uint)));

    static void AssertSpirvExecutionModel(byte[] code, uint expected)
    {
        Assert.Equal(0x07230203u, ReadWord(code, 0));
        List<uint> models = [];
        for(int offset = 20; offset < code.Length;)
        {
            uint header = ReadWord(code, offset);
            int size = (int)(header >> 16) * sizeof(uint);
            Assert.InRange(size, sizeof(uint), code.Length - offset);
            if((header & 0xffff) == 15) // OpEntryPoint
            {
                Assert.True(size >= 16);
                models.Add(ReadWord(code, offset + sizeof(uint)));
            }
            offset += size;
        }
        Assert.Equal(expected, Assert.Single(models));
    }

    static void AssertDirectXProgramType(byte[] code, uint expected, bool dxil)
    {
        Assert.Equal("DXBC", Encoding.ASCII.GetString(code, 0, 4));
        uint count = ReadWord(code, 28);
        List<uint> programTypes = [];
        for(int i = 0; i < count; i++)
        {
            int offset = checked((int)ReadWord(code, 32 + i * sizeof(uint)));
            string tag = Encoding.ASCII.GetString(code, offset, 4);
            if(dxil ? tag == "DXIL" : tag is "SHDR" or "SHEX")
                programTypes.Add(ReadWord(code, offset + 8) >> 16);
        }
        Assert.Equal(expected, Assert.Single(programTypes));
    }
}
