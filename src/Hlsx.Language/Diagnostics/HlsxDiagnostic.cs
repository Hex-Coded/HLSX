namespace Hlsx.Language.Diagnostics;

public sealed class HlsxDiagnostic
{
    public HlsxDiagnosticSeverity Severity { get; }
    public string Code { get; }
    public string Message { get; }
    public int StartIndex { get; }
    public int Length { get; }
    public int Line { get; }
    public int Column { get; }
    public string? TargetName { get; }

    HlsxDiagnostic(HlsxDiagnosticSeverity severity, string code, string message, int startIndex, int length, int line, int column, string? targetName)
    {
        Severity = severity;
        Code = code ?? "";
        Message = message ?? "";
        StartIndex = startIndex;
        Length = Math.Max(0, length);
        Line = line;
        Column = column;
        TargetName = targetName;
    }

    public static HlsxDiagnostic Info(string code, string message, string source, int startIndex = -1, int length = 0, string? targetName = null) => Create(HlsxDiagnosticSeverity.Info, code, message, source, startIndex, length, targetName);

    public static HlsxDiagnostic Warning(string code, string message, string source, int startIndex = -1, int length = 0, string? targetName = null) => Create(HlsxDiagnosticSeverity.Warning, code, message, source, startIndex, length, targetName);

    public static HlsxDiagnostic Error(string code, string message, string source, int startIndex = -1, int length = 0, string? targetName = null) => Create(HlsxDiagnosticSeverity.Error, code, message, source, startIndex, length, targetName);

    static HlsxDiagnostic Create(HlsxDiagnosticSeverity severity, string code, string message, string source, int startIndex, int length, string? targetName)
    {
        int line = -1;
        int column = -1;

        if(startIndex >= 0)
            GetLineColumn(source ?? "", startIndex, out line, out column);

        return new HlsxDiagnostic(severity, code, message, startIndex, length, line, column, targetName);
    }

    static void GetLineColumn(string source, int index, out int line, out int column)
    {
        line = 1;
        column = 1;

        if(string.IsNullOrEmpty(source) || index < 0)
            return;

        int capped = Math.Min(index, source.Length);

        for(int i = 0; i < capped; i++)
        {
            if(source[i] == '\n')
            {
                line++;
                column = 1;
                continue;
            }

            column++;
        }
    }

    public HlsxDiagnostic DeepClone()
    {
        return this;
    }

    public override string ToString()
    {
        string location = Line > 0 && Column > 0 ? $"({Line},{Column}) " : "";
        return $"{location}{Severity} {Code}: {Message}";
    }
}
