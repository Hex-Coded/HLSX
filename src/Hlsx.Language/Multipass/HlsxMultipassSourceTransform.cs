using System.Text;

namespace Hlsx.Language.Multipass;

public static class HlsxMultipassSourceTransform
{
    public static string RewritePassTextureRegisters(string? source, HlsxPassGraph? graph)
    {
        string hlsl = source ?? "";
        if(graph == null || graph.Textures.Count == 0)
            return hlsl;

        HlsxPassTextureDeclaration[] ordered = graph.Textures.OrderByDescending(texture => texture.SemicolonIndex).ToArray();
        StringBuilder result = new(hlsl);
        for(int i = 0; i < ordered.Length; i++)
        {
            HlsxPassTextureDeclaration texture = ordered[i];
            if(texture.SemicolonIndex < 0 || texture.SemicolonIndex > result.Length)
                throw new InvalidOperationException($"Pass texture '{texture.Name}' has an invalid declaration location.");
            result.Insert(texture.SemicolonIndex, $" : register(t{texture.Slot})");
        }
        return result.ToString();
    }
}
