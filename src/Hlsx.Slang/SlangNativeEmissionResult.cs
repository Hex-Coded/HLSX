namespace ShaderUI.Core.Compilation.Slang;

public sealed record SlangNativeEmissionResult(
    bool Succeeded,
    string? GeneratedHlsl,
    string Diagnostics);
