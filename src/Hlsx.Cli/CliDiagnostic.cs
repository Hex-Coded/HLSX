using Hlsx.Compiler;
using Hlsx.Language.Diagnostics;

namespace Hlsx.Cli;

internal sealed record CliDiagnostic(string Origin, string Severity, string Code, string Message, int? Line = null, int? Column = null, int? StartIndex = null, int? Length = null, string? TargetName = null)
{
    public static CliDiagnostic FromLanguage(HlsxDiagnostic diagnostic) => new("HLSX", diagnostic.Severity.ToString(), diagnostic.Code, diagnostic.Message, diagnostic.Line > 0 ? diagnostic.Line : null, diagnostic.Column > 0 ? diagnostic.Column : null, diagnostic.StartIndex >= 0 ? diagnostic.StartIndex : null, diagnostic.StartIndex >= 0 ? diagnostic.Length : null, diagnostic.TargetName);

    public static CliDiagnostic FromCompiler(HlsxCompilerDiagnostic diagnostic)
    {
        string origin = diagnostic.Origin switch
        {
            HlsxCompilerDiagnosticOrigin.Language => "HLSX",
            HlsxCompilerDiagnosticOrigin.Compiler => "CLI",
            HlsxCompilerDiagnosticOrigin.Slang => "Slang",
            HlsxCompilerDiagnosticOrigin.SpirvCross => "SPIRV-Cross",
            _ => throw new ArgumentOutOfRangeException(nameof(diagnostic))
        };
        string code = diagnostic.Origin == HlsxCompilerDiagnosticOrigin.Language ? diagnostic.Code : "CLI_" + diagnostic.Code;
        return new(origin, diagnostic.Severity.ToString(), code, diagnostic.Message, diagnostic.Line, diagnostic.Column, diagnostic.StartIndex, diagnostic.Length, diagnostic.TargetName);
    }
}
