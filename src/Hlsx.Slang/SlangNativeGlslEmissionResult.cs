namespace ShaderUI.Core.Compilation.Slang;

public sealed record SlangNativeGlslEmissionResult(bool Succeeded, string? GeneratedGlsl, string Diagnostics);
