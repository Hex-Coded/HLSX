using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;

using Hlsx.Slang;

namespace Hlsx.Compiler;

internal sealed class HlsxCompilationContext
{
    public ShaderStage Stage { get; init; }
    public bool CaptureReflection { get; init; }
    public HlsxProgramReflection? Reflection { get; set; }
    public HlsxShaderStageMask StageMask => Stage switch
    {
        ShaderStage.Pixel => HlsxShaderStageMask.Pixel,
        ShaderStage.Vertex => HlsxShaderStageMask.Vertex,
        ShaderStage.Compute => HlsxShaderStageMask.Compute,
        _ => throw new ArgumentOutOfRangeException(nameof(Stage))
    };
    public List<HlsxCompilerDiagnostic> Diagnostics { get; } = [];
    public string? NativeDiagnostics { get; set; }
    public HlsxWebGlFragment? WebGl { get; set; }
    public IReadOnlyList<SlangResourceBinding>? DeclaredResourceBindings { get; set; }

    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == HlsxDiagnosticSeverity.Error);

    public void AddLanguageDiagnostics(IEnumerable<HlsxDiagnostic> diagnostics)
    {
        foreach(HlsxDiagnostic diagnostic in diagnostics)
            Diagnostics.Add(HlsxCompilerDiagnostic.FromLanguage(diagnostic));
    }

    public void ToolError(Exception exception) => Error(HlsxCompilerDiagnosticOrigin.Compiler, "TOOL_ERROR", exception.Message);

    public void Error(HlsxCompilerDiagnosticOrigin origin, string code, string message) => Diagnostics.Add(new(origin, HlsxDiagnosticSeverity.Error, code, message));
}
