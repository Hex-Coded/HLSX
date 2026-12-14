namespace ShaderUI.Core.Compilation.Slang;

public readonly record struct SlangNativeGraphicsEmissionResult(bool Succeeded, byte[]? VertexCode, byte[]? FragmentCode, string Diagnostics)
{
    public Hlsx.Slang.SlangProgramLayout? ProgramLayout { get; init; }
}
