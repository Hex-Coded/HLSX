namespace Hlsx.Compiler;

public sealed class HlsxGraphicsPipelineCompilationResult
{
    public ShaderTarget Target { get; }
    public HlsxCompilationStatus Status { get; }
    /// <summary>Null when reflection was not requested or compilation failed.</summary>
    public HlsxProgramReflection? Reflection { get; }
    public bool Succeeded => Status == HlsxCompilationStatus.Success;
    public HlsxGraphicsPipeline? Pipeline { get; }
    public IReadOnlyList<HlsxCompilerDiagnostic> Diagnostics { get; }
    public string? NativeDiagnostics { get; }

    internal HlsxGraphicsPipelineCompilationResult(ShaderTarget target, HlsxCompilationStatus status, HlsxGraphicsPipeline? pipeline, HlsxCompilationContext context)
    {
        Target = target;
        Status = status;
        Reflection = status == HlsxCompilationStatus.Success ? context.Reflection : null;
        Pipeline = status == HlsxCompilationStatus.Success ? pipeline : null;
        Diagnostics = Array.AsReadOnly(context.Diagnostics.ToArray());
        NativeDiagnostics = context.NativeDiagnostics;
    }
}
