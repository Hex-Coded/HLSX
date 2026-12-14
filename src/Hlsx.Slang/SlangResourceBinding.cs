namespace Hlsx.Slang;

/// <summary>A declared target layout location. Count is measured in Category units, not bytes or array elements.
/// A declared resource may be unused by the emitted entry point.</summary>
public sealed record SlangResourceBinding(string Name, SlangResourceBindingKind Kind, SlangResourceBindingCategory Category, ulong Space, ulong Index, ulong? Count);
