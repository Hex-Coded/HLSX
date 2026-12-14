namespace Hlsx.Compiler;

public sealed record HlsxWebGlUniformBlock(string Name, string SourceName, int SourceRegister, int SpirvBinding, IReadOnlyList<string> Members);
