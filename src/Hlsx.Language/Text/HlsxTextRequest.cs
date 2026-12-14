namespace Hlsx.Language.Text;

/// <summary>One text-run request, identified by its stable row in the generated resource.</summary>
public sealed record HlsxTextRequest(HlsxTextValue Content, HlsxTextValue FontFamily, bool IsNumber)
{
    public HlsxTextLayoutOptions Layout { get; init; } = HlsxTextLayoutOptions.Default;
}
