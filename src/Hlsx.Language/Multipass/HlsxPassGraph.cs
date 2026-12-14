namespace Hlsx.Language.Multipass;

public sealed class HlsxPassGraph
{
    public static HlsxPassGraph Empty { get; } = new(Array.Empty<HlsxPassTextureDeclaration>(), Array.Empty<HlsxPassDeclaration>());
    readonly IReadOnlyDictionary<string, HlsxPassTextureDeclaration> texturesByName;
    public IReadOnlyList<HlsxPassTextureDeclaration> Textures { get; }
    public IReadOnlyList<HlsxPassDeclaration> Passes { get; }
    public bool HasPasses => Passes.Count > 0;
    public bool HasPersistentTextures => Textures.Any(texture => texture.Persistent);

    internal HlsxPassGraph(IReadOnlyList<HlsxPassTextureDeclaration> textures, IReadOnlyList<HlsxPassDeclaration> passes)
    {
        Textures = Hlsx.Language.Collections.HlsxCollectionSnapshot.Freeze(textures);
        Passes = Hlsx.Language.Collections.HlsxCollectionSnapshot.Freeze(passes);
        Dictionary<string, HlsxPassTextureDeclaration> lookup = new(StringComparer.Ordinal);
        for(int i = 0; i < Textures.Count; i++)
            lookup[Textures[i].Name] = Textures[i];
        texturesByName = new System.Collections.ObjectModel.ReadOnlyDictionary<string, HlsxPassTextureDeclaration>(lookup);
    }

    public bool TryGetTexture(string name, out HlsxPassTextureDeclaration texture)
    {
        if(string.IsNullOrWhiteSpace(name))
        {
            texture = null!;
            return false;
        }
        return texturesByName.TryGetValue(name, out texture!);
    }

}
