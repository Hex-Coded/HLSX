namespace ShaderUI.Core.Compilation.Slang;

public sealed record SlangNativeResourceEmissionResult(bool Succeeded, byte[]? Code, string Diagnostics, IReadOnlyList<Hlsx.Slang.SlangResourceBinding> ResourceBindings)
{
    public Hlsx.Slang.SlangProgramLayout? ProgramLayout { get; init; }
}
