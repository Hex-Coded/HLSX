using Hlsx.Language.Analysis;

namespace Hlsx.Compiler;

/// <summary>Logical texture identities shared by WebGL admission and native resource mapping.</summary>
internal static class WebGlTextureInventory
{
    internal static IReadOnlyList<(string Name, int Slot, int SourceOrder)> Read(HlsxDocument document)
    {
        return document.Resources.Where(resource => resource.IsMediaFile).Select(resource => (resource.Name, resource.Slot, resource.SourceOrder)).Concat(document.PassGraph.Textures.Select(texture => (texture.Name, texture.Slot, texture.SourceOrder))).ToArray();
    }
}
