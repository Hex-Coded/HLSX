namespace Hlsx.Compiler;

public sealed class HlsxWebGlPipelineCompilationResult
{
    public HlsxCompilationStatus Status { get; }
    /// <summary>Null when reflection was not requested or compilation failed.</summary>
    public HlsxProgramReflection? Reflection { get; }
    public bool Succeeded => Status == HlsxCompilationStatus.Success;
    public HlsxWebGlPipeline? Pipeline { get; }
    public IReadOnlyList<HlsxCompilerDiagnostic> Diagnostics { get; }
    public string? NativeDiagnostics { get; }

    internal HlsxWebGlPipelineCompilationResult(HlsxCompilationStatus status, HlsxWebGlPipeline? pipeline, HlsxCompilationContext context)
    {
        Status = status;
        Reflection = status == HlsxCompilationStatus.Success ? context.Reflection : null;
        Pipeline = status == HlsxCompilationStatus.Success ? pipeline : null;
        Diagnostics = Array.AsReadOnly(context.Diagnostics.ToArray());
        NativeDiagnostics = context.NativeDiagnostics;
    }
}
