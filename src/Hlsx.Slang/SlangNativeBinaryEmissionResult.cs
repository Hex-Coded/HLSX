namespace ShaderUI.Core.Compilation.Slang;

public readonly record struct SlangNativeBinaryEmissionResult(bool Succeeded, byte[]? Code, string Diagnostics);
