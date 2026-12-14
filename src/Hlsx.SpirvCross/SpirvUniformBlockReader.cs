using System.Buffers.Binary;
using System.Text;
using Hlsx.Language.Compilation.Spirv;

namespace Hlsx.SpirvCross;

// ESSL 300 cannot express binding qualifiers. Use the shared SPIR-V reader
// rather than infer the native binding from translated GLSL declarations.
internal static class SpirvUniformBlockReader
{
    internal static IReadOnlyList<(string? VariableName, string? TypeName, int Binding)> Read(byte[] binary)
    {
        List<(string? VariableName, string? TypeName, int Binding)> result = [];
        foreach(HlsxSpirvResource resource in HlsxSpirvReflection.ReadResources(binary))
        {
            if(resource.Kind != HlsxSpirvResourceKind.UniformBuffer || resource.IsDescriptorArray)
                continue;
            if(resource.Binding > int.MaxValue)
                throw new InvalidOperationException("SPIR-V uniform binding exceeds the supported range.");
            result.Add((resource.Name, resource.TypeName, (int)resource.Binding));
        }
        return result;
    }
}
