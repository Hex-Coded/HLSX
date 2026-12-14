namespace Hlsx.Language.Text;

/// <summary>CPU preparation settings, independent of the GPU font size.</summary>
public sealed record HlsxTextLayoutOptions(float LetterSpacing = 0f, float LineHeight = 1f, HlsxTextAlignment Alignment = HlsxTextAlignment.Left, float WrapWidth = 0f, HlsxTextDirection Direction = HlsxTextDirection.Horizontal)
{
    public static HlsxTextLayoutOptions Default { get; } = new();
}
