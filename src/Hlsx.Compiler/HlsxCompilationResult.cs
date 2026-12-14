using Hlsx.Slang;

namespace Hlsx.Compiler;

public sealed class HlsxCompilationResult
{
    public ShaderTarget Target { get; }
    public ShaderStage Stage { get; }
    public string EntryPoint { get; }
    public HlsxCompilationStatus Status { get; }
    /// <summary>Null when reflection was not requested or compilation failed.</summary>
    public HlsxProgramReflection? Reflection { get; }
    public bool Succeeded => Status == HlsxCompilationStatus.Success;
    // The caller owns this output array. Text targets are UTF-8; WebGL is a JSON bundle.
    public byte[]? Code { get; }
    public IReadOnlyList<HlsxCompilerDiagnostic> Diagnostics { get; }
    public string? NativeDiagnostics { get; }
    public HlsxWebGlFragment? WebGl { get; }
    /// <summary>Declared native target layout, when captured by the multipass compiler. Null means not captured.</summary>
    public IReadOnlyList<SlangResourceBinding>? DeclaredResourceBindings { get; }

    internal HlsxCompilationResult(ShaderTarget target, string entryPoint, HlsxCompilationStatus status, byte[]? code, HlsxCompilationContext context)
    {
        Target = target;
        Stage = context.Stage;
        EntryPoint = entryPoint;
        Status = status;
        Reflection = status == HlsxCompilationStatus.Success ? context.Reflection : null;
        Code = status == HlsxCompilationStatus.Success ? code : null;
        Diagnostics = Array.AsReadOnly(context.Diagnostics.ToArray());
        NativeDiagnostics = context.NativeDiagnostics;
        WebGl = status == HlsxCompilationStatus.Success ? context.WebGl : null;
        DeclaredResourceBindings = status == HlsxCompilationStatus.Success ? context.DeclaredResourceBindings : null;
    }
}
