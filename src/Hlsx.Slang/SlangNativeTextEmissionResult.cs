namespace ShaderUI.Core.Compilation.Slang;

public sealed record SlangNativeTextEmissionResult(bool Succeeded, string? GeneratedSource, string Diagnostics);
