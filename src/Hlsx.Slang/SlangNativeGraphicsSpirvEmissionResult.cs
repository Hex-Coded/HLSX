namespace ShaderUI.Core.Compilation.Slang;

public readonly record struct SlangNativeGraphicsSpirvEmissionResult(bool Succeeded, byte[]? VertexSpirv, byte[]? FragmentSpirv, string Diagnostics);
