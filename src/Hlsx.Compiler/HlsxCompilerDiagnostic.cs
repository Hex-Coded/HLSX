using Hlsx.Language.Diagnostics;

namespace Hlsx.Compiler;

public sealed record HlsxCompilerDiagnostic(HlsxCompilerDiagnosticOrigin Origin, HlsxDiagnosticSeverity Severity, string Code, string Message, int? Line = null, int? Column = null, int? StartIndex = null, int? Length = null, string? TargetName = null)
{
    internal static HlsxCompilerDiagnostic FromLanguage(HlsxDiagnostic diagnostic) => new(HlsxCompilerDiagnosticOrigin.Language, diagnostic.Severity, diagnostic.Code, diagnostic.Message, diagnostic.Line > 0 ? diagnostic.Line : null, diagnostic.Column > 0 ? diagnostic.Column : null, diagnostic.StartIndex >= 0 ? diagnostic.StartIndex : null, diagnostic.StartIndex >= 0 ? diagnostic.Length : null, diagnostic.TargetName);
}
