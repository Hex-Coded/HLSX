namespace Hlsx.SpirvCross;

public sealed record TranslatedUniformBlock(string Name, int BindingPoint, IReadOnlyList<string> Members)
{
    // Name is the emitted GLSL block identifier; SourceName is the original
    // SPIR-V variable identifier when it can be resolved without guessing.
    public string? SourceName { get; init; }
}
