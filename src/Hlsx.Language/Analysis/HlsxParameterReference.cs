namespace Hlsx.Language.Analysis;

public sealed class HlsxParameterReference
{
    public string Name { get; }
    public string HlslType { get; }
    public HlsxSourceSpan DeclarationSpan { get; }
    public IReadOnlyList<HlsxParameterUsage> Usages { get; }

    internal HlsxParameterReference(string name, string hlslType, HlsxSourceSpan declarationSpan, IReadOnlyList<HlsxParameterUsage> usages)
    {
        Name = name ?? "";
        HlslType = hlslType ?? "";
        DeclarationSpan = declarationSpan;
        Usages = usages ?? Array.Empty<HlsxParameterUsage>();
    }
}
