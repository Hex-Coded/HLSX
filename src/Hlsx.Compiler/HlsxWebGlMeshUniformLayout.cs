using Hlsx.Language.Compilation.Spirv;

namespace Hlsx.Compiler;

/// <summary>A flat numeric std140 block whose final GLSL declaration agrees with its reflected SPIR-V layout.</summary>
public sealed record HlsxWebGlMeshUniformLayout(HlsxWebGlUniformBlock Block, HlsxSpirvTypeLayout Layout, ulong ByteCount);
