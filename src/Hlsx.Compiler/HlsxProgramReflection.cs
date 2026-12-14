using Hlsx.Language.Compilation.Spirv;
using Hlsx.Slang;

namespace Hlsx.Compiler;

public enum HlsxReflectionOrigin
{
    EmittedSpirv, LinkedSlangLayout, PreDxbcHlslLayout, WebGlIntermediateSpirv, EmittedDxbc, EmittedDxil
}

/// <summary>Module-local descriptor and interface metadata. Entry point names are read from the module.</summary>
public sealed record HlsxReflectedSpirvStage(ShaderStage Stage, IReadOnlyList<HlsxSpirvResource> Resources, IReadOnlyList<HlsxSpirvEntryPointInterface> EntryPoints)
{
    public IReadOnlyList<HlsxSpirvPushConstant> PushConstants { get; internal init; } = Array.Empty<HlsxSpirvPushConstant>();
}

/// <summary>Reflection obtained from an individual emitted DirectX shader, not a linked source declaration.</summary>
public sealed record HlsxReflectedDirectXStage(ShaderStage Stage, DirectXShaderReflection Artifact);

/// <summary>Opt-in reflection for a successful compiler artifact. Origin identifies which representation was inspected.
/// DeclaredLayout always describes the linked program; DirectXStages describes the emitted bytecode.
/// Intermediate SPIR-V is not final WebGL binding space.</summary>
public sealed class HlsxProgramReflection
{
    public ShaderTarget Target { get; }
    public HlsxReflectionOrigin Origin { get; }
    public SlangProgramLayout? DeclaredLayout { get; }
    public IReadOnlyList<HlsxReflectedSpirvStage> SpirvStages { get; }
    public IReadOnlyList<HlsxReflectedDirectXStage> DirectXStages { get; }
    public IReadOnlyList<HlsxWebGlUniformBlock>? WebGlUniformBlocks { get; }
    public IReadOnlyList<HlsxWebGlSampledImage>? WebGlSampledImages { get; }
    public string? WebGlViewportHeightUniform { get; }

    HlsxProgramReflection(ShaderTarget target, HlsxReflectionOrigin origin, SlangProgramLayout? layout, IReadOnlyList<HlsxReflectedSpirvStage> stages, HlsxWebGlFragment? webGl, IReadOnlyList<HlsxReflectedDirectXStage>? directXStages = null)
    {
        Target = target;
        Origin = origin;
        DeclaredLayout = layout;
        SpirvStages = Array.AsReadOnly(stages.ToArray());
        DirectXStages = directXStages == null ? Array.Empty<HlsxReflectedDirectXStage>() : Array.AsReadOnly(directXStages.ToArray());
        WebGlUniformBlocks = webGl?.UniformBlocks;
        WebGlSampledImages = webGl?.SampledImages;
        WebGlViewportHeightUniform = webGl?.ViewportHeightUniform;
    }

    internal static HlsxProgramReflection FromDeclared(ShaderTarget target, SlangProgramLayout layout)
    {
        if(target is not (ShaderTarget.Hlsl or ShaderTarget.Glsl or ShaderTarget.Metal or ShaderTarget.Wgsl))
            throw new ArgumentException("This target requires artifact reflection.", nameof(target));
        return new(target, HlsxReflectionOrigin.LinkedSlangLayout, layout, Array.Empty<HlsxReflectedSpirvStage>(), null);
    }

    internal static HlsxProgramReflection FromDirectX(ShaderTarget target, SlangProgramLayout layout, string slangLibraryPath, params (ShaderStage Stage, byte[] Code)[] stages)
    {
        HlsxReflectionOrigin origin = target switch
        {
            ShaderTarget.Dxbc => HlsxReflectionOrigin.EmittedDxbc,
            ShaderTarget.Dxil => HlsxReflectionOrigin.EmittedDxil,
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };
        var reflected = stages.Select(stage =>
        {
            var artifact = target == ShaderTarget.Dxbc ? DirectXReflectionReader.ReadDxbc(stage.Code) : DirectXReflectionReader.ReadDxil(stage.Code, slangLibraryPath);
            // Native DirectX shader-version encoding: the high word is the shader kind.
            uint expectedKind = stage.Stage switch
            {
                ShaderStage.Pixel => 0, ShaderStage.Vertex => 1, ShaderStage.Compute => 5,
                _ => throw new ArgumentOutOfRangeException(nameof(stages))
            };
            if(artifact.ShaderVersion >> 16 != expectedKind)
                throw new InvalidOperationException("The reflected DirectX artifact has an unexpected shader stage.");
            return new HlsxReflectedDirectXStage(stage.Stage, artifact);
        }).ToArray();
        return new(target, origin, layout, Array.Empty<HlsxReflectedSpirvStage>(), null, reflected);
    }

    internal static HlsxProgramReflection FromSpirv(ShaderStage stage, byte[] code) =>
        new(ShaderTarget.Spirv, HlsxReflectionOrigin.EmittedSpirv, null, new[] { ReadStage(stage, code) }, null);

    internal static HlsxProgramReflection FromGraphicsSpirv(byte[] vertex, byte[] fragment) => new(ShaderTarget.Spirv, HlsxReflectionOrigin.EmittedSpirv, null,
            new[] { ReadStage(ShaderStage.Vertex, vertex), ReadStage(ShaderStage.Pixel, fragment) }, null);

    internal static HlsxProgramReflection FromWebGl(byte[] fragment, byte[]? vertex, HlsxWebGlFragment webGl) => new(ShaderTarget.GlslEs, HlsxReflectionOrigin.WebGlIntermediateSpirv, null,
            vertex == null ? new[] { ReadStage(ShaderStage.Pixel, fragment) } :
                new[] { ReadStage(ShaderStage.Vertex, vertex), ReadStage(ShaderStage.Pixel, fragment) }, webGl);

    static HlsxReflectedSpirvStage ReadStage(ShaderStage stage, byte[] code)
    {
        HlsxSpirvModuleReflection reflected = HlsxSpirvReflection.ReadModule(code);
        return new(stage, reflected.Resources, reflected.EntryPoints) { PushConstants = reflected.PushConstants };
    }
}
