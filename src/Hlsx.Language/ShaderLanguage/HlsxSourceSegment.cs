namespace Hlsx.Language.ShaderLanguage;

internal readonly record struct HlsxSourceSegment(HlsxSourceSegmentKind Kind, int Start, int Length)
{
    public int End => Start + Length;
}
