using Hlsx.Language.Analysis;
using Hlsx.Language.Compilation;
using Hlsx.Language.Compilation.Spirv;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Multipass;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Slang;

namespace Hlsx.Compiler;

internal static class MultipassShaderCompilation
{
    public static HlsxMultipassCompilationResult Compile(string source, ShaderTarget target, HlsxCompilationContext context)
    {
        if(string.IsNullOrWhiteSpace(source))
            return Reject(target, context, "EMPTY_SOURCE", "The shader source is empty.");
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        context.AddLanguageDiagnostics(document.Diagnostics);
        if(context.HasErrors)
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        if(!document.PassGraph.HasPasses || document.VertexStage != null || document.MeshStage != null)
            return Reject(target, context, "UNSUPPORTED_SHADER", "Multipass compilation requires an existing pixel pass graph, without generated geometry or supplied meshes.");

        // Register insertion uses offsets into the original authored source. Do it before any lowering.
        HlsxPassGraph graph = document.PassGraph;
        // WebGL preparation inserts these registers itself from the original document.
        string registered = target == ShaderTarget.GlslEs ? source : HlsxMultipassSourceTransform.RewritePassTextureRegisters(source, graph);
        List<HlsxCompilationResult> passes = new(graph.Passes.Count);
        Dictionary<string, IReadOnlyList<HlsxSpirvResource>> spirvResources = new(StringComparer.Ordinal);
        foreach(HlsxPassDeclaration pass in graph.Passes)
        {
            HlsxCompilationResult result = CompilePass(registered, target, pass.EntryPoint, context, document);
            if(!result.Succeeded)
                return new(target, result.Status, null, context);
            if(target == ShaderTarget.Spirv && !TryRecordSpirvResources(result, graph, spirvResources, context))
                return new(target, HlsxCompilationStatus.ShaderError, null, context);
            passes.Add(result);
        }
        HlsxCompilationResult final = CompilePass(registered, target, HlsxConventions.Shader.EntryPoint, context, document);
        if(!final.Succeeded)
            return new(target, final.Status, null, context);
        if(target == ShaderTarget.Spirv && !TryRecordSpirvResources(final, graph, spirvResources, context))
            return new(target, HlsxCompilationStatus.ShaderError, null, context);
        return new(target, HlsxCompilationStatus.Success, new HlsxMultipassProgram(graph, passes, final, spirvResources), context);
    }

    static bool TryRecordSpirvResources(HlsxCompilationResult result, HlsxPassGraph graph, Dictionary<string, IReadOnlyList<HlsxSpirvResource>> resourcesByEntryPoint, HlsxCompilationContext context)
    {
        IReadOnlyList<HlsxSpirvResource> resources = HlsxSpirvReflection.ReadResources(result.Code!);
        HashSet<(uint Set, uint Binding)> locations = new();
        HashSet<string> passTextureNames = new(StringComparer.Ordinal);
        foreach(HlsxSpirvResource resource in resources)
        {
            if(resource.DescriptorSet is not uint descriptorSet || !locations.Add((descriptorSet, resource.Binding)))
            {
                context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "INVALID_PASS_RESOURCE_BINDING", $"Pass '{result.EntryPoint}' contains an absent descriptor set or duplicate descriptor location.");
                return false;
            }
            if(resource.Name is not string name || !graph.TryGetTexture(name, out var texture))
                continue;
            if(resource.Kind != HlsxSpirvResourceKind.SampledImage || resource.IsDescriptorArray || !passTextureNames.Add(texture.Name))
            {
                context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "INVALID_PASS_TEXTURE_BINDING", $"Pass '{result.EntryPoint}' has an ambiguous or unsupported descriptor for pass texture '{texture.Name}'.");
                return false;
            }
        }
        // An optimized-away read may have no descriptor. Preserve what was actually emitted;
        // do not manufacture descriptors from the conservative source-level dependency graph.
        resourcesByEntryPoint.Add(result.EntryPoint, resources);
        return true;
    }

    static HlsxCompilationResult CompilePass(string source, ShaderTarget target, string entryPoint, HlsxCompilationContext context, HlsxDocument document)
    {
        HlsxCompilationContext passContext = new() { Stage = ShaderStage.Pixel, CaptureReflection = context.CaptureReflection };
        byte[]? code;
        if(target == ShaderTarget.GlslEs)
            code = WebGlShaderCompilation.CompileMultipassPass(document, entryPoint, passContext);
        else
        {
            string prepared = HlsxSourcePreparation.PrepareForFlatStorageBackend(source, true, entryPoint, passContext.StageMask).Source;
            bool captureResourceLayout = target is ShaderTarget.Dxil or ShaderTarget.Glsl or ShaderTarget.Metal or ShaderTarget.Wgsl;
            code = ShaderCompilation.EmitPrepared(prepared, target, entryPoint, passContext, captureResourceLayout);
            if(code != null && captureResourceLayout && !ValidateDeclaredPassBindings(document.PassGraph, passContext))
            {
                // Retain the exact emitted source for diagnosis of target layout discrepancies.
                // Never publish a program when the binding contract fails.
                if(target is ShaderTarget.Glsl or ShaderTarget.Metal or ShaderTarget.Wgsl)
                    passContext.NativeDiagnostics = string.Concat(passContext.NativeDiagnostics, Environment.NewLine, "--- Emitted ", target, " source ---", Environment.NewLine, System.Text.Encoding.UTF8.GetString(code));
                code = null;
            }
        }
        if(!string.IsNullOrWhiteSpace(passContext.NativeDiagnostics))
            context.NativeDiagnostics = string.Concat(context.NativeDiagnostics, "[", entryPoint, "]", Environment.NewLine, passContext.NativeDiagnostics, Environment.NewLine);
        context.Diagnostics.AddRange(passContext.Diagnostics.Select(diagnostic => diagnostic with { Message = $"Pass '{entryPoint}': {diagnostic.Message}", TargetName = entryPoint }));
        return new(target, entryPoint, code != null ? HlsxCompilationStatus.Success : HlsxCompilationStatus.ShaderError, code, passContext);
    }

    static bool ValidateDeclaredPassBindings(HlsxPassGraph graph, HlsxCompilationContext context)
    {
        if(context.DeclaredResourceBindings == null)
        {
            context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "INVALID_PASS_TEXTURE_BINDING", "The compiled pass did not return its target resource layout.");
            return false;
        }
        // The native session preserves declared parameters. A pass may not use
        // every declaration; do not confuse this layout with optimized usage.
        foreach(var texture in graph.Textures)
        {
            var matches = context.DeclaredResourceBindings.Where(binding => binding.Name == texture.Name).ToArray();
            if(matches.Length != 1 || matches[0].Kind != SlangResourceBindingKind.Resource || matches[0].Count != 1 || matches[0].Category is not (SlangResourceBindingCategory.ShaderResource or SlangResourceBindingCategory.DescriptorTableSlot))
            {
                string reflected = string.Join(Environment.NewLine, context.DeclaredResourceBindings.Select(binding => $"Name='{binding.Name}', Kind={binding.Kind} ({(uint)binding.Kind}), Category={binding.Category} ({(uint)binding.Category}), Space={binding.Space}, Index={binding.Index}, Count={binding.Count?.ToString() ?? "unknown"}"));
                context.Error(HlsxCompilerDiagnosticOrigin.Compiler, "INVALID_PASS_TEXTURE_BINDING",
                    $"No unambiguous declared target binding was reflected for pass texture '{texture.Name}'. " +
                    $"Expected one Resource binding with Count=1 in ShaderResource or DescriptorTableSlot; found {matches.Length} record(s) with that name." +
                    Environment.NewLine + "--- All reflected target bindings ---" + Environment.NewLine +
                    (reflected.Length == 0 ? "(none)" : reflected));
                return false;
            }
        }
        return true;
    }

    static HlsxMultipassCompilationResult Reject(ShaderTarget target, HlsxCompilationContext context, string code, string message)
    {
        context.Error(HlsxCompilerDiagnosticOrigin.Compiler, code, message);
        return new(target, HlsxCompilationStatus.ShaderError, null, context);
    }
}
