using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hlsx.Compiler;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Language.Diagnostics;
using Xunit;
using Hlsx.Slang;

namespace Hlsx.Cli.Tests;

public sealed class MultipassCompilerTests
{
    const string Source = """
        Texture2D history; // [PassTexture(Persistent, Scale=0.5, Format=RGBA16Float)]
        Texture2D intermediate; // [PassTexture]
        float4 UpdateHistory(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=history)]
        {
            return history.Load(int3(0, 0, 0)) * 0.5 + 0.25;
        }
        float4 BuildIntermediate(float4 position : SV_POSITION) : SV_TARGET // [Pass(Output=intermediate)]
        {
            return history.Load(int3(0, 0, 0));
        }
        float4 main(float4 position : SV_POSITION) : SV_TARGET
        {
            return intermediate.Load(int3(0, 0, 0));
        }
        """;

    [NativeSlangFact]
    public void RequestedReflectionIsRetainedIndependentlyForEveryPass()
    {
        foreach(var target in new[] { ShaderTarget.Hlsl, ShaderTarget.Spirv, ShaderTarget.GlslEs, ShaderTarget.Glsl, ShaderTarget.Metal, ShaderTarget.Wgsl })
        {
            var result = HlsxCompiler.CompileMultipass(Source, target, true);
            Assert.True(result.Succeeded, $"{target}: {result.NativeDiagnostics}");
            foreach(var pass in result.Program!.Passes.Append(result.Program.FinalPass))
                Assert.Equal(target, Assert.IsType<HlsxProgramReflection>(pass.Reflection).Target);
        }
    }

    [NativeDxbcFact]
    public void DxbcReflectsEveryEmittedPass() => VerifyDirectXReflection(ShaderTarget.Dxbc, HlsxReflectionOrigin.EmittedDxbc);

    [NativeDxilFact]
    public void DxilReflectsEveryEmittedPass() => VerifyDirectXReflection(ShaderTarget.Dxil, HlsxReflectionOrigin.EmittedDxil);

    static void VerifyDirectXReflection(ShaderTarget target, HlsxReflectionOrigin origin)
    {
        var result = HlsxCompiler.CompileMultipass(Source, target, true);
        Assert.True(result.Succeeded, $"{target}: {string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.Message))}\n{result.NativeDiagnostics}");
        var program = result.Program!;
        foreach(var pass in program.Passes.Append(program.FinalPass))
        {
            Assert.Equal(origin, pass.Reflection!.Origin);
            var artifact = Assert.Single(pass.Reflection.DirectXStages).Artifact;
            string expected = pass == program.FinalPass ? "intermediate" : "history";
            Assert.True(program.Graph.TryGetTexture(expected, out var texture));
            Assert.Contains(artifact.Resources, binding => binding.Kind == DirectXResourceKind.Texture && binding.Register == (uint)texture.Slot);
        }
    }

    [NativeSlangFact]
    public void HlslRetainsPassOrderAndTextureRegisters()
    {
        HlsxMultipassProgram program = Compile(ShaderTarget.Hlsl);
        Assert.Empty(program.SpirvResourcesByEntryPoint);
        Assert.True(program.Graph.TryGetTexture("history", out var history));
        Assert.True(program.Graph.TryGetTexture("intermediate", out var intermediate));
        Assert.True(history.Persistent);
        Assert.Equal(320, history.ResolveWidth(640));
        Assert.NotEqual(history.Slot, intermediate.Slot);
        Assert.Matches(RegisterPattern(history.Slot), Encoding.UTF8.GetString(program.Passes[0].Code!));
        Assert.Matches(RegisterPattern(history.Slot), Encoding.UTF8.GetString(program.Passes[1].Code!));
        Assert.Matches(RegisterPattern(intermediate.Slot), Encoding.UTF8.GetString(program.FinalPass.Code!));
    }

    [NativeDxbcFact]
    public void DxbcEmitsEveryPixelStage()
    {
        HlsxMultipassProgram program = Compile(ShaderTarget.Dxbc);
        foreach(HlsxCompilationResult pass in program.Passes.Append(program.FinalPass))
            Assert.True(pass.Code!.Length > 4 && pass.Code.AsSpan(0, 4).SequenceEqual("DXBC"u8));
    }

    [NativeSlangFact]
    public void SpirvPreservesPhysicalDescriptorsForEveryPass()
    {
        HlsxMultipassProgram program = Compile(ShaderTarget.Spirv);
        Assert.Equal(3, program.SpirvResourcesByEntryPoint.Count);
        Assert.True(program.Graph.TryGetTexture("history", out var history));
        Assert.True(history.Persistent);
        Assert.Equal("history", program.Graph.Passes[0].OutputTextureName);
        Assert.Contains("history", program.Graph.Passes[0].ReadTextureNames);
        foreach(HlsxCompilationResult pass in program.Passes.Append(program.FinalPass))
        {
            IReadOnlyList<HlsxSpirvResource> reflected = program.SpirvResourcesByEntryPoint[pass.EntryPoint];
            IReadOnlyList<HlsxSpirvResource> binaryResources = HlsxSpirvReflection.ReadResources(pass.Code!);
            Assert.Equal(binaryResources.Select(resource => (resource.Id, resource.Name, resource.DescriptorSet, resource.Binding, resource.Kind)), reflected.Select(resource => (resource.Id, resource.Name, resource.DescriptorSet, resource.Binding, resource.Kind)));
            Assert.All(reflected, resource => Assert.NotNull(resource.DescriptorSet));
            Assert.Equal(reflected.Count, reflected.Select(resource => (resource.DescriptorSet, resource.Binding)).Distinct().Count());
            string expectedTexture = pass == program.FinalPass ? "intermediate" : "history";
            HlsxSpirvResource texture = Assert.Single(reflected.Where(resource => resource.Name == expectedTexture));
            Assert.Equal(HlsxSpirvResourceKind.SampledImage, texture.Kind);
            Assert.False(texture.IsDescriptorArray);
        }
    }

    [NativeSlangFact]
    public void SpirvPassReflectionRetainsExternalResourcesAlongsidePassTextures()
    {
        string source = "cbuffer ShaderParams : register(b0) { float4 tint; };\n" + Source.Replace("return intermediate.Load(int3(0, 0, 0));", "return intermediate.Load(int3(0, 0, 0)) * tint;", StringComparison.Ordinal);
        HlsxMultipassCompilationResult result = HlsxCompiler.CompileMultipass(source, ShaderTarget.Spirv);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxMultipassProgram program = Assert.IsType<HlsxMultipassProgram>(result.Program);
        IReadOnlyList<HlsxSpirvResource> resources = program.SpirvResourcesByEntryPoint[program.FinalPass.EntryPoint];
        Assert.Contains(resources, resource => resource.Name == "ShaderParams" && resource.Kind == HlsxSpirvResourceKind.UniformBuffer);
        Assert.Contains(resources, resource => resource.Name == "intermediate" && resource.Kind == HlsxSpirvResourceKind.SampledImage);
    }

    [NativeSlangFact]
    public void WebGlPreservesPassTexturesAndIndependentFragmentBundles()
    {
        HlsxMultipassProgram program = Compile(ShaderTarget.GlslEs);
        Assert.Empty(program.SpirvResourcesByEntryPoint);
        Assert.True(program.Graph.TryGetTexture("history", out var history));
        Assert.True(history.Persistent);
        Assert.Equal(320, history.ResolveWidth(640));
        foreach(var pass in program.Passes.Append(program.FinalPass))
        {
            HlsxWebGlFragment fragment = Assert.IsType<HlsxWebGlFragment>(pass.WebGl);
            Assert.Equal(pass.EntryPoint, fragment.SourceEntryPoint);
            Assert.Equal("main", fragment.EntryPoint);
            Assert.Contains("#version 300 es", fragment.FragmentSource);
            string expectedTexture = pass == program.FinalPass ? "intermediate" : "history";
            Assert.True(program.Graph.TryGetTexture(expectedTexture, out var texture));
            HlsxWebGlSampledImage image = Assert.Single(fragment.SampledImages);
            Assert.Equal(texture.Name, image.TextureName);
            Assert.Equal(texture.Slot, image.TextureRegister);
            Assert.Null(image.SamplerName);
            Assert.Null(image.SamplerRegister);
            Assert.Null(Assert.Single(image.StageBindings).SamplerBinding);
            Assert.Contains(image.Name, fragment.FragmentSource);
            using JsonDocument bundle = JsonDocument.Parse(pass.Code!);
            Assert.Equal(pass.EntryPoint, bundle.RootElement.GetProperty("sourceEntryPoint").GetString());
            Assert.Equal(image.Name, bundle.RootElement.GetProperty("sampledImages")[0].GetProperty("name").GetString());
        }
    }

    [NativeSlangFact]
    public void WebGlFinalPassDistinguishesMediaAndPassTexturesWithSharedSampler()
    {
        const string resources = """
            Texture2D<float4> photo : register(t2); // [Media("Photo")]
            SamplerState smooth : register(s4); // [Sampler(Filter=Linear, Address=Clamp)]
            cbuffer ShaderParams : register(b0) { float4 tint; };
            """;
        string source = resources + "\n" + Source.Replace("return intermediate.Load(int3(0, 0, 0));", "return (intermediate.Sample(smooth, position.xy * 0.01) + photo.Sample(smooth, position.xy * 0.02)) * tint;", StringComparison.Ordinal);
        HlsxMultipassCompilationResult result = HlsxCompiler.CompileMultipass(source, ShaderTarget.GlslEs);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxMultipassProgram program = Assert.IsType<HlsxMultipassProgram>(result.Program);
        Assert.True(program.Graph.TryGetTexture("intermediate", out var intermediate));
        HlsxWebGlFragment fragment = Assert.IsType<HlsxWebGlFragment>(program.FinalPass.WebGl);
        Assert.Equal(2, fragment.SampledImages.Count);
        var passTexture = Assert.Single(fragment.SampledImages.Where(image => image.TextureName == intermediate.Name));
        var media = Assert.Single(fragment.SampledImages.Where(image => image.TextureName == "photo"));
        Assert.Equal(intermediate.Slot, passTexture.TextureRegister);
        Assert.Equal(2, media.TextureRegister);
        Assert.NotEqual(passTexture.Name, media.Name);
        Assert.All(fragment.SampledImages, image =>
        {
            Assert.Equal("smooth", image.SamplerName);
            Assert.Equal<int?>(4, image.SamplerRegister);
            Assert.NotNull(image.SamplerSettings);
            Assert.Contains(image.Name, fragment.FragmentSource);
        });
        Assert.Equal(passTexture.StageBindings[0].SamplerBinding, media.StageBindings[0].SamplerBinding);
        Assert.NotEqual(passTexture.StageBindings[0].TextureBinding, media.StageBindings[0].TextureBinding);
        Assert.Contains(fragment.UniformBlocks, block => block.SourceName == "ShaderParams");
    }

    [Fact]
    public void WebGlRejectsUndeclaredTexturesAndOrdinaryEntryExportOfPassGraphs()
    {
        HlsxMultipassCompilationResult unsupported = HlsxCompiler.CompileMultipass("Texture2D other;\n" + Source, ShaderTarget.GlslEs);
        Assert.False(unsupported.Succeeded);
        Assert.Null(unsupported.Program);
        Assert.Null(unsupported.NativeDiagnostics);
        Assert.Contains(unsupported.Diagnostics, diagnostic => diagnostic.Code == "UNSUPPORTED_WEBGL_BUNDLE");
        HlsxCompilationResult single = HlsxCompiler.Compile(Source, ShaderTarget.GlslEs);
        Assert.False(single.Succeeded);
        Assert.Null(single.Code);
        Assert.Null(single.NativeDiagnostics);
    }

    [Fact]
    public void InvalidGraphAndInvalidTargetFailBeforeNativeCompilation()
    {
        HlsxMultipassCompilationResult invalid = HlsxCompiler.CompileMultipass(Source.Replace("Persistent, ", "", StringComparison.Ordinal), ShaderTarget.Hlsl);
        Assert.Equal(HlsxCompilationStatus.ShaderError, invalid.Status);
        Assert.Contains(invalid.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassDependency);
        Assert.Null(invalid.Program);
        Assert.Null(invalid.NativeDiagnostics);
        Assert.Throws<ArgumentOutOfRangeException>(() => HlsxCompiler.CompileMultipass(Source, (ShaderTarget)int.MaxValue));
    }

    [NativeSlangFact]
    public void RemainingTextTargetsEmitEveryPassWithDeclaredTargetResourceCoordinates()
    {
        List<string> results = new();
        bool allSucceeded = true;
        foreach(ShaderTarget target in new[] { ShaderTarget.Glsl, ShaderTarget.Metal, ShaderTarget.Wgsl })
        {
            Exception? failure = Record.Exception(() => VerifyTextTarget(target));
            allSucceeded &= failure == null;
            results.Add(failure == null ? $"{target}: passed" : $"{target}: failed{Environment.NewLine}{failure}");
        }
        Assert.True(allSucceeded, string.Join(Environment.NewLine + Environment.NewLine, results));
    }

    static void VerifyTextTarget(ShaderTarget target)
    {
        HlsxMultipassProgram program = Compile(target);
        VerifyDeclaredPassBindings(program, target);
        foreach(var pass in program.Passes.Append(program.FinalPass))
        {
            string name = pass == program.FinalPass ? "intermediate" : "history";
            SlangResourceBinding binding = Assert.Single(pass.DeclaredResourceBindings!.Where(resource => resource.Name == name));
            string emitted = Encoding.UTF8.GetString(pass.Code!);
            // Check the coordinate appears in the emitted target's resource syntax,
            // not just in the returned layout records. Names may be mangled.
            string coordinatePattern = target switch
            {
                ShaderTarget.Glsl => $@"\bbinding\s*=\s*{binding.Index}\b",
                ShaderTarget.Metal => $@"\b{Regex.Escape(name)}\s*\[\[\s*texture\s*\(\s*{binding.Index}\s*\)\s*\]\]",
                ShaderTarget.Wgsl => $@"@binding\s*\(\s*{binding.Index}\s*\)",
                _ => throw new ArgumentOutOfRangeException(nameof(target))
            };
            Assert.True(Regex.IsMatch(emitted, coordinatePattern), $"{target}, {pass.EntryPoint}, {name}: {coordinatePattern}\n{emitted}");
            if(target == ShaderTarget.Wgsl) Assert.Matches($@"@group\s*\(\s*{binding.Space}\s*\)", emitted);
        }
    }

    [NativeDxilFact]
    public void DxilMultipassEmitsDxilAndReflectsDirectXRegisterClasses()
    {
        HlsxMultipassProgram program = Compile(ShaderTarget.Dxil);
        VerifyDeclaredPassBindings(program, ShaderTarget.Dxil);
        foreach(var pass in program.Passes.Append(program.FinalPass))
        {
            SlangDxilContainer.Validate(pass.Code!);
            foreach(var texture in program.Graph.Textures)
            {
                SlangResourceBinding binding = Assert.Single(pass.DeclaredResourceBindings!.Where(resource => resource.Name == texture.Name));
                Assert.Equal(SlangResourceBindingCategory.ShaderResource, binding.Category);
                Assert.Equal((ulong)texture.Slot, binding.Index);
                Assert.Equal(0ul, binding.Space);
            }
        }
    }

    [NativeSlangFact]
    public void DeclaredResourceCapturePreservesExternalSamplerAndBufferClasses()
    {
        const string resources = "cbuffer ShaderParams : register(b0) { float4 tint; };\nSamplerState smooth : register(s4);\n";
        string source = resources + Source.Replace("return intermediate.Load(int3(0, 0, 0));", "return intermediate.Sample(smooth, position.xy * 0.01) * tint;", StringComparison.Ordinal);
        HlsxMultipassCompilationResult result = HlsxCompiler.CompileMultipass(source, ShaderTarget.Wgsl);
        Assert.True(result.Succeeded, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)) + Environment.NewLine + result.NativeDiagnostics);
        HlsxMultipassProgram program = Assert.IsType<HlsxMultipassProgram>(result.Program);
        var bindings = program.FinalPass.DeclaredResourceBindings!;
        Assert.Contains(bindings, binding => binding.Name == "ShaderParams" && binding.Kind == SlangResourceBindingKind.ConstantBuffer);
        Assert.Contains(bindings, binding => binding.Name == "smooth" && binding.Kind == SlangResourceBindingKind.Sampler);
        Assert.Contains(bindings, binding => binding.Name == "intermediate" && binding.Kind == SlangResourceBindingKind.Resource);
        Assert.All(bindings, binding => Assert.Equal(SlangResourceBindingCategory.DescriptorTableSlot, binding.Category));
        Assert.Equal(bindings.Count, bindings.Select(binding => (binding.Space, binding.Index)).Distinct().Count());
    }

    static void VerifyDeclaredPassBindings(HlsxMultipassProgram program, ShaderTarget target)
    {
        Assert.Empty(program.SpirvResourcesByEntryPoint);
        Assert.True(program.Graph.TryGetTexture("history", out var history));
        Assert.True(history.Persistent);
        foreach(var pass in program.Passes.Append(program.FinalPass))
        {
            var bindings = Assert.IsAssignableFrom<IReadOnlyList<SlangResourceBinding>>(pass.DeclaredResourceBindings);
            Assert.Equal(bindings.Count, bindings.Select(binding => (binding.Category, binding.Space, binding.Index)).Distinct().Count());
            foreach(var texture in program.Graph.Textures)
            {
                var binding = Assert.Single(bindings.Where(resource => resource.Name == texture.Name));
                Assert.Equal(SlangResourceBindingKind.Resource, binding.Kind);
                Assert.Equal<ulong?>(1ul, binding.Count);
                Assert.Equal(target is ShaderTarget.Glsl or ShaderTarget.Wgsl ? SlangResourceBindingCategory.DescriptorTableSlot : SlangResourceBindingCategory.ShaderResource, binding.Category);
                if(target == ShaderTarget.Metal)
                {
                    Assert.Equal((ulong)texture.Slot, binding.Index);
                    Assert.Equal(0ul, binding.Space);
                }
            }
        }
    }

    [NativeSlangFact]
    public void NativeFailureNeverPublishesPartialProgram()
    {
        VerifyNativeFailure(ShaderTarget.Hlsl);
        VerifyNativeFailure(ShaderTarget.Spirv);
        VerifyNativeFailure(ShaderTarget.GlslEs);
        VerifyNativeFailure(ShaderTarget.Wgsl);
    }

    static void VerifyNativeFailure(ShaderTarget target)
    {
        HlsxMultipassCompilationResult result = HlsxCompiler.CompileMultipass(Source.Replace("return intermediate.Load(int3(0, 0, 0));", "return missingVariable;", StringComparison.Ordinal), target);
        Assert.False(result.Succeeded, $"{target}: invalid multipass source unexpectedly compiled successfully.");
        Assert.Null(result.Program);
        Assert.False(string.IsNullOrWhiteSpace(result.NativeDiagnostics), $"{target}: {result.Status}: {string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}");
    }

    [Fact]
    public void IndirectTransientSelfReadFailsBeforeNativeCompilation()
    {
        string source = Source.Replace("Persistent, ", "", StringComparison.Ordinal).Replace("return history.Load(int3(0, 0, 0)) * 0.5 + 0.25;", "return ReadHistory() * 0.5 + 0.25;", StringComparison.Ordinal);
        source += "\nfloat4 ReadHistory() { return history.Load(int3(0, 0, 0)); }\n";
        HlsxMultipassCompilationResult result = HlsxCompiler.CompileMultipass(source, ShaderTarget.Hlsl);
        Assert.Equal(HlsxCompilationStatus.ShaderError, result.Status);
        Assert.Null(result.Program);
        Assert.Null(result.NativeDiagnostics);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidPassDependency);
    }

    static HlsxMultipassProgram Compile(ShaderTarget target)
    {
        HlsxMultipassCompilationResult result = HlsxCompiler.CompileMultipass(Source, target);
        Assert.True(result.Succeeded, $"{target}: {string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}\n{result.NativeDiagnostics}");
        HlsxMultipassProgram program = Assert.IsType<HlsxMultipassProgram>(result.Program);
        Assert.Equal(new[] { "UpdateHistory", "BuildIntermediate" }, program.Passes.Select(pass => pass.EntryPoint));
        Assert.Equal(program.Graph.Passes.Select(pass => pass.EntryPoint), program.Passes.Select(pass => pass.EntryPoint));
        Assert.Equal("main", program.FinalPass.EntryPoint);
        Assert.All(program.Passes.Append(program.FinalPass), pass => { Assert.Equal(target, pass.Target); Assert.Equal(ShaderStage.Pixel, pass.Stage); Assert.NotEmpty(pass.Code!); });
        return program;
    }

    static string RegisterPattern(int slot) => $@"\bregister\s*\(\s*t{slot}\b";
}
