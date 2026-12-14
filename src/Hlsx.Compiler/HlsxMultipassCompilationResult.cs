namespace Hlsx.Compiler;

public sealed class HlsxMultipassCompilationResult
{
    public ShaderTarget Target { get; }
    public HlsxCompilationStatus Status { get; }
    public bool Succeeded => Status == HlsxCompilationStatus.Success;
    public HlsxMultipassProgram? Program { get; }
    public IReadOnlyList<HlsxCompilerDiagnostic> Diagnostics { get; }
    public string? NativeDiagnostics { get; }

    internal HlsxMultipassCompilationResult(ShaderTarget target, HlsxCompilationStatus status, HlsxMultipassProgram? program, HlsxCompilationContext context)
    {
        Target = target;
        Status = status;
        Program = status == HlsxCompilationStatus.Success ? program : null;
        Diagnostics = Array.AsReadOnly(context.Diagnostics.ToArray());
        NativeDiagnostics = context.NativeDiagnostics;
    }
}
