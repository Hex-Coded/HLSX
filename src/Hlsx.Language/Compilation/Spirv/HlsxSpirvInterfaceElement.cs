namespace Hlsx.Language.Compilation.Spirv;

/// <summary>One interface variable or structure member. Decorations are exactly those recorded on this element; null means absent, not zero. Array and matrix shapes are retained without expanding locations.</summary>
public sealed record HlsxSpirvInterfaceElement(string? Name, HlsxSpirvTypeLayout TypeLayout, uint? Location, uint? Component, uint? Index, uint? BuiltIn, IReadOnlyList<HlsxSpirvInterfaceElement> Members);
