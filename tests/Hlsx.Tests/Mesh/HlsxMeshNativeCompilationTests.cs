using System.Diagnostics;
using System.Globalization;
using Hlsx.Language.Mesh;
using Hlsx.Language.Mesh.Backends.Hlsl;
using Xunit;
using Xunit.Abstractions;

namespace Hlsx.Tests.Mesh;

/// <summary>
/// Compiles the actual mesh-lowering output with DXC, independently of ShaderUI and Dyna.
/// Set HLSX_DXC_PATH to the DXC executable to enable these native checks.
/// Set HLSX_REQUIRE_NATIVE_SHADER_TESTS=1 to fail instead of opting out when DXC is missing.
/// </summary>
public sealed class HlsxMeshNativeCompilationTests
{
    const string DxcPathVariable = "HLSX_DXC_PATH";
    const string RequireNativeVariable = "HLSX_REQUIRE_NATIVE_SHADER_TESTS";
    const string NativeBenchmarkVariable = "HLSX_RUN_MESH_SHADER_BENCHMARKS";
    const int CompilerTimeoutSeconds = 30;

    static readonly HlsxMeshTransformBindings Transforms = new("HostObjectToWorld", "HostWorldToClip", "HostNormalMatrix");

    const string HostMatrices = """
cbuffer HostMatrices : register(b12)
{
    float4x4 HostObjectToWorld;
    float4x4 HostWorldToClip;
    float3x3 HostNormalMatrix;
};
""";

    readonly ITestOutputHelper output;

    public HlsxMeshNativeCompilationTests(ITestOutputHelper output)
    {
        this.output = output;
    }

    [Theory]
    [InlineData("UV only", false)]
    [InlineData("UV only", true)]
    [InlineData("World normal", false)]
    [InlineData("World normal", true)]
    [InlineData("Grass attributes", false)]
    [InlineData("Grass attributes", true)]
    [InlineData("World tangent", false)]
    [InlineData("World tangent", true)]
    [InlineData("Sparse custom attributes", false)]
    [InlineData("Sparse custom attributes", true)]
    public async Task PreparedMeshVertexAndPixelStagesCompileNatively(string scenario, bool spirv)
    {
        string? dxcPath = Environment.GetEnvironmentVariable(DxcPathVariable);
        if(string.IsNullOrWhiteSpace(dxcPath))
        {
            string message = $"Native mesh shader compilation not executed: set {DxcPathVariable} to the DXC executable.";
            if(Environment.GetEnvironmentVariable(RequireNativeVariable) == "1")
                throw new Xunit.Sdk.XunitException(message);
            output.WriteLine(message);
            return;
        }

        Assert.True(File.Exists(dxcPath), $"DXC not found at configured path '{dxcPath}'.");
        string authorSource = ScenarioSource(scenario);
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(authorSource));
        HlsxMeshPreparedHlsl prepared = HlsxHlslMeshSourceTransform.Prepare(authorSource, declaration, Transforms);
        if(scenario == "Sparse custom attributes")
        {
            Assert.Contains(prepared.VertexBindings, binding => binding.Input.IsCustom && binding.Input.Name == "Second" && binding.Semantic == "TEXCOORD3");
            Assert.DoesNotContain(prepared.VertexBindings, binding => binding.Input.Name == "First");
        }
        string nativeSource = HostMatrices + Environment.NewLine + prepared.Source;

        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "HlsxMeshNative-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            string sourcePath = Path.Combine(temporaryDirectory, "mesh.hlsl");
            await File.WriteAllTextAsync(sourcePath, nativeSource);
            await Compile(dxcPath, sourcePath, prepared.VertexEntryPoint, "vs_6_0", spirv, temporaryDirectory);
            await Compile(dxcPath, sourcePath, prepared.PixelEntryPoint, "ps_6_0", spirv, temporaryDirectory);
        }
        finally
        {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InstancedMeshVertexVariantCompilesForDxilAndSpirv(bool spirv)
    {
        string? dxcPath = Environment.GetEnvironmentVariable(DxcPathVariable);
        if(string.IsNullOrWhiteSpace(dxcPath))
        {
            if(Environment.GetEnvironmentVariable(RequireNativeVariable) == "1")
                throw new Xunit.Sdk.XunitException($"Set {DxcPathVariable} to enable required native compilation.");
            output.WriteLine("Native instanced mesh compilation skipped: DXC not configured.");
            return;
        }
        Assert.True(File.Exists(dxcPath), $"DXC not found: {dxcPath}");
        const string source = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.WorldNormal * 0.5 + 0.5, 1); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(source));
        HlsxMeshPreparedHlsl prepared = HlsxHlslMeshSourceTransform.PrepareInstanced(source, declaration,
            new HlsxMeshTransformBindings("Hlsx_MeshInstanceObjectToWorld", "HostWorldToClip", "Hlsx_MeshInstanceNormalToWorld"),
            new HlsxMeshInstanceBindings("sceneInstances", "world", "normalToWorld"));
        const string host = """
cbuffer ObjectConstants : register(b0)
{
    row_major float4x4 HostObjectToWorld;
    row_major float4x4 HostWorldToClip;
    row_major float4x4 HostNormalMatrix;
};
struct SceneInstance { row_major float4x4 world; row_major float4x4 normalToWorld; };
cbuffer SceneInstanceConstants : register(b3) { SceneInstance sceneInstances[64]; };
""";
        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "HlsxInstancedMesh-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            string path = Path.Combine(temporaryDirectory, "instanced.hlsl");
            await File.WriteAllTextAsync(path, host + Environment.NewLine + prepared.Source);
            await Compile(dxcPath, path, prepared.VertexEntryPoint, "vs_6_0", spirv, temporaryDirectory);
            await Compile(dxcPath, path, prepared.PixelEntryPoint, "ps_6_0", spirv, temporaryDirectory);
        }
        finally { Directory.Delete(temporaryDirectory, recursive: true); }
    }

    async Task<(int ByteLength, double Milliseconds)> Compile(string compilerPath, string sourcePath, string entryPoint, string profile, bool spirv, string temporaryDirectory)
    {
        string target = spirv ? "SPIR-V" : "DXIL";
        string outputPath = Path.Combine(temporaryDirectory, profile + (spirv ? ".spv" : ".dxil"));
        ProcessStartInfo info = new(compilerPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        info.ArgumentList.Add("-nologo");
        if(spirv) info.ArgumentList.Add("-spirv");
        info.ArgumentList.Add("-T");
        info.ArgumentList.Add(profile);
        info.ArgumentList.Add("-E");
        info.ArgumentList.Add(entryPoint);
        info.ArgumentList.Add("-Fo");
        info.ArgumentList.Add(outputPath);
        info.ArgumentList.Add(sourcePath);

        using Process compiler = new() { StartInfo = info };
        long started = Stopwatch.GetTimestamp();
        Assert.True(compiler.Start(), $"Unable to start configured DXC executable '{compilerPath}'.");
        Task<string> standardOutput = compiler.StandardOutput.ReadToEndAsync();
        Task<string> standardError = compiler.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(CompilerTimeoutSeconds));
        try
        {
            await compiler.WaitForExitAsync(timeout.Token);
        }
        catch(OperationCanceledException)
        {
            if(!compiler.HasExited)
            {
                compiler.Kill(entireProcessTree: true);
                await compiler.WaitForExitAsync();
            }
            throw new Xunit.Sdk.XunitException($"DXC {target} compilation timed out for {profile}/{entryPoint}.");
        }

        string diagnostics = (await standardOutput) + Environment.NewLine + (await standardError);
        Assert.True(compiler.ExitCode == 0,
            $"DXC {target} failed for {profile}/{entryPoint} (exit {compiler.ExitCode.ToString(CultureInfo.InvariantCulture)}):{Environment.NewLine}{diagnostics}{Environment.NewLine}Source: {sourcePath}");
        Assert.True(File.Exists(outputPath), $"DXC returned success but produced no {target} output for {profile}/{entryPoint}.");
        byte[] bytes = await File.ReadAllBytesAsync(outputPath);
        Assert.True(bytes.Length >= 4, $"DXC produced an empty {target} module for {profile}/{entryPoint}.");
        if(spirv)
            Assert.Equal(0x07230203u, BitConverter.ToUInt32(bytes, 0));
        else
            Assert.Equal("DXBC", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        double milliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        output.WriteLine($"DXC {target} compiled {profile}/{entryPoint}: {bytes.Length} bytes in {milliseconds:F2} ms.");
        return (bytes.Length, milliseconds);
    }

    // This is a compiler-output and wall-clock baseline, NOT a claim that CPU compile
    // time or DXIL container size predicts GPU execution time. Five samples are
    // enough for routine comparative regression work; GPU timing is a separate test.
    [Fact]
    public async Task UvVertexShader_ReportsFiveSampleGeneratedVersusHandWrittenDxilBaseline()
    {
        if(Environment.GetEnvironmentVariable(NativeBenchmarkVariable) != "1")
        {
            output.WriteLine($"Set {NativeBenchmarkVariable}=1 to run five-sample native shader comparison.");
            return;
        }
        string? dxcPath = Environment.GetEnvironmentVariable(DxcPathVariable);
        Assert.True(!string.IsNullOrWhiteSpace(dxcPath) && File.Exists(dxcPath),
            $"The native benchmark requires {DxcPathVariable} to name a real DXC executable.");

        const string authorSource = "float4 main(MeshPixelData pixel) : SV_TARGET { return float4(pixel.UV0, 0.0, 1.0); }";
        HlsxMeshDeclaration declaration = Assert.IsType<HlsxMeshDeclaration>(HlsxMeshDeclarationParser.Parse(authorSource));
        HlsxMeshPreparedHlsl prepared = HlsxHlslMeshSourceTransform.Prepare(authorSource, declaration, Transforms);
        Assert.Equal(new[] { "LocalPosition", "UV0" }, prepared.VertexBindings.Select(binding => binding.Input.Name));

        const string manualSource = """
struct HandVertexInput
{
    float3 LocalPosition : POSITION0;
    float2 UV0 : TEXCOORD0;
};
struct HandPixelInput
{
    float4 Position : SV_POSITION;
    float2 UV0 : TEXCOORD4;
};
HandPixelInput HandWrittenVertexMain(HandVertexInput input)
{
    HandPixelInput output;
    float4 meshWorld = mul(float4(input.LocalPosition, 1.0), HostObjectToWorld);
    output.Position = mul(meshWorld, HostWorldToClip);
    output.UV0 = input.UV0;
    return output;
}
float4 main(HandPixelInput pixel) : SV_TARGET
{
    return float4(pixel.UV0, 0.0, 1.0);
}
""";

        string temp = Path.Combine(Path.GetTempPath(), "HlsxMeshBenchmark-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string generatedPath = Path.Combine(temp, "generated.hlsl");
            string manualPath = Path.Combine(temp, "handwritten.hlsl");
            await File.WriteAllTextAsync(generatedPath, HostMatrices + Environment.NewLine + prepared.Source);
            await File.WriteAllTextAsync(manualPath, HostMatrices + Environment.NewLine + manualSource);
            double[] generatedMs = new double[5];
            double[] manualMs = new double[5];
            int generatedBytes = 0;
            int manualBytes = 0;
            // Warm the first-load costs of DXC before taking process-level samples.
            await Compile(dxcPath!, generatedPath, prepared.VertexEntryPoint, "vs_6_0", false, temp);
            await Compile(dxcPath!, manualPath, "HandWrittenVertexMain", "vs_6_0", false, temp);
            for(int i = 0; i < 5; i++)
            {
                // Alternate the order to reduce systematic bias from cache/warmup.
                if((i & 1) == 0)
                {
                    (generatedBytes, generatedMs[i]) = await Compile(dxcPath!, generatedPath, prepared.VertexEntryPoint, "vs_6_0", false, temp);
                    (manualBytes, manualMs[i]) = await Compile(dxcPath!, manualPath, "HandWrittenVertexMain", "vs_6_0", false, temp);
                }
                else
                {
                    (manualBytes, manualMs[i]) = await Compile(dxcPath!, manualPath, "HandWrittenVertexMain", "vs_6_0", false, temp);
                    (generatedBytes, generatedMs[i]) = await Compile(dxcPath!, generatedPath, prepared.VertexEntryPoint, "vs_6_0", false, temp);
                }
            }
            Array.Sort(generatedMs);
            Array.Sort(manualMs);
            output.WriteLine($"Five-sample end-to-end DXC invocation medians, generated: {generatedMs[2]:F2} ms / {generatedBytes} byte DXIL; handwritten: {manualMs[2]:F2} ms / {manualBytes} byte DXIL. GPU throughput NOT measured.");
            Assert.True(generatedBytes > 0);
            Assert.True(manualBytes > 0);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    static string ScenarioSource(string scenario) => scenario switch
    {
        "UV only" => """
float4 main(MeshPixelData pixel) : SV_TARGET
{
    return float4(pixel.UV0, 0.0, 1.0);
}
""",
        "World normal" => """
float4 main(MeshPixelData pixel) : SV_TARGET
{
    float3 normal = normalize(pixel.WorldNormal);
    return float4(normal * 0.5 + 0.5, 1.0);
}
""",
        "Grass attributes" => """
struct GrassAttributes
{
    float WindStrength;
    float PhaseOffset;
};

MeshVertexData BendGrass(MeshVertexData vertex, GrassAttributes grass) // [Vertex]
{
    vertex.LocalPosition.y += sin(vertex.LocalPosition.x + grass.PhaseOffset) * grass.WindStrength;
    return vertex;
}

float4 main(MeshPixelData pixel) : SV_TARGET
{
    return float4(pixel.UV0, 0.0, 1.0);
}
""",
        "World tangent" => """
float4 main(MeshPixelData pixel) : SV_TARGET
{
    return float4(normalize(pixel.WorldTangent.xyz) * 0.5 + 0.5, 1.0);
}
""",
        "Sparse custom attributes" => """
struct Extra
{
    float2 First;
    float2 Second;
};
MeshVertexData Shift(MeshVertexData vertex, Extra extra) // [Vertex]
{
    vertex.LocalPosition.xy += extra.Second;
    return vertex;
}
float4 main(MeshPixelData pixel) : SV_TARGET
{
    return float4(pixel.UV0, 0.0, 1.0);
}
""",
        _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown native compilation scenario.")
    };
}
