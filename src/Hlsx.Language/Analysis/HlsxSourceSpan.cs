namespace Hlsx.Language.Analysis;

public readonly record struct HlsxSourceSpan(int Start, int Length)
{
    public int End => Start + Length;
    public bool IsEmpty => Length <= 0;
    public bool Contains(int offset) => offset >= Start && offset < End;
    public bool ContainsInclusiveEnd(int offset) => offset >= Start && offset <= End;
}
