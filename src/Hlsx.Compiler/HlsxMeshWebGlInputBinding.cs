using Hlsx.Language.Mesh;

namespace Hlsx.Compiler;

/// <summary>The verified final GLSL ES attribute location, identifier and shader-side type.</summary>
public sealed record HlsxMeshWebGlInputBinding(HlsxMeshInputBinding Binding, uint Location, string Name, string GlslType);
