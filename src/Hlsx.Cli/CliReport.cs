namespace Hlsx.Cli;

internal sealed class CliReport
{
    public string Command { get; init; } = "";
    public int ExitCode { get; set; }
    public bool Succeeded => ExitCode == 0;
    public string? Input { get; set; }
    public string? Target { get; init; }
    public string? EntryPoint { get; init; }
    public string? Stage { get; init; }
    public string? Output { get; set; }
    public string? Version { get; init; }
    public string? PinnedSlangVersion { get; init; }
    public object? Inspection { get; set; }
    public List<CliDiagnostic> Diagnostics { get; } = [];
    public string? NativeDiagnostics { get; set; }
}
