namespace Hlsx.Language.Mesh;

/// <summary>One required logical input. Custom fields are distinct from standard mesh fields of the same name.</summary>
public sealed record HlsxMeshRequiredInput(string Name, string Type, bool IsCustom);
