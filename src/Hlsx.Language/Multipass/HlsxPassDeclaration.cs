namespace Hlsx.Language.Multipass;

public sealed class HlsxPassDeclaration
{
    public string EntryPoint { get; }
    public string OutputTextureName { get; }
    public IReadOnlyList<string> ReadTextureNames { get; }
    public int SourceOrder { get; }

    internal HlsxPassDeclaration(string entryPoint, string outputTextureName, IReadOnlyList<string> readTextureNames, int sourceOrder)
    {
        EntryPoint = entryPoint ?? "";
        OutputTextureName = outputTextureName ?? "";
        if(readTextureNames == null || readTextureNames.Count == 0)
            ReadTextureNames = Array.Empty<string>();
        else
        {
            string[] copy = new string[readTextureNames.Count];
            for(int i = 0; i < readTextureNames.Count; i++)
                copy[i] = readTextureNames[i] ?? "";
            ReadTextureNames = Array.AsReadOnly(copy);
        }
        SourceOrder = sourceOrder;
    }

    public override string ToString() => $"{EntryPoint} -> {OutputTextureName}";
}
