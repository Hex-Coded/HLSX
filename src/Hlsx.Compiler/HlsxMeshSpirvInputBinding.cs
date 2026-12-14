using Hlsx.Language.Mesh;
using Hlsx.Language.Compilation.Spirv;

namespace Hlsx.Compiler;

/// <summary>A logical mesh attribute associated with its verified SPIR-V vertex input location and shader-side type, not a vertex-buffer format or offset.</summary>
public sealed record HlsxMeshSpirvInputBinding(HlsxMeshInputBinding Binding, uint Location, HlsxSpirvTypeLayout TypeLayout);
