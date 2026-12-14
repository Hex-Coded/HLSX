namespace ShaderUI.Core.Compilation.Slang;

public readonly record struct SlangNativeWebGlEmissionResult(bool Succeeded, byte[]? FragmentSpirv, byte[]? VertexSpirv, string Diagnostics);
