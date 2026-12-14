using Hlsx.Language.Compilation.WebGl;
using Hlsx.SpirvCross;
using ShaderUI.Core.Compilation.Slang;

namespace Hlsx.Compiler;

/// <summary>Native WebGL emission for already prepared source. The caller owns source policy, process isolation,
/// cancellation, and runtime resource assembly. Native emission always uses Slang's restricted filesystem.</summary>
public static class HlsxPreparedWebGlCompiler
{
    public static SlangNativeWebGlEmissionResult CompileSpirv(string source, string fragmentEntryPoint, string? vertexEntryPoint = null, string? slangLibraryPath = null)
    {
        if(source is null)
            throw new ArgumentNullException(nameof(source));
        if(fragmentEntryPoint is null)
            throw new ArgumentNullException(nameof(fragmentEntryPoint));
        if(string.IsNullOrWhiteSpace(fragmentEntryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(fragmentEntryPoint));
        if(vertexEntryPoint != null && string.IsNullOrWhiteSpace(vertexEntryPoint))
            throw new ArgumentException("The value cannot be empty or whitespace.", nameof(vertexEntryPoint));
        SlangNativeRuntime runtime = slangLibraryPath == null ? SlangNativeRuntime.GetRequiredRuntime() : SlangNativeRuntime.GetOrCreate(slangLibraryPath);
        return runtime.EmitWebGlSpirv(source, fragmentEntryPoint, vertexEntryPoint, HlsxWebGlBindingLayout.TextureBindingShift, HlsxWebGlBindingLayout.SamplerBindingShift);
    }

    /// <summary>Translates the exact emitted program, retaining native uniform and sampled-image metadata.
    /// The optional translator is a host/test strategy, not a second production implementation.</summary>
    public static SpirvToWebGlTranslation TranslateSpirv(byte[] fragmentSpirv, byte[]? vertexSpirv = null, ISpirvToWebGlTranslator? translator = null)
    {
        if(fragmentSpirv is null)
            throw new ArgumentNullException(nameof(fragmentSpirv));
        translator ??= new SpirvCrossSampledImageTranslator();
        SpirvToWebGlTranslation result = vertexSpirv == null ? translator.TranslateFragment(fragmentSpirv) : translator.TranslateVertexFragment(vertexSpirv, fragmentSpirv);
        if(!result.FragmentSource.Contains("#version 300 es", StringComparison.Ordinal) || (vertexSpirv != null && (result.VertexSource == null || !result.VertexSource.Contains("#version 300 es", StringComparison.Ordinal))))
            throw new InvalidOperationException("The translator did not emit GLSL ES 3.00 for every requested stage.");
        return result;
    }
}
