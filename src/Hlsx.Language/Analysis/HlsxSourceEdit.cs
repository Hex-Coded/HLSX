namespace Hlsx.Language.Analysis;

public sealed record HlsxSourceEdit(HlsxSourceSpan Span, string ExpectedText, string ReplacementText)
{
    public bool CanApplyTo(string? source)
    {
        source ??= "";
        if(Span.Start < 0 || Span.Length < 0 || Span.End > source.Length)
            return false;
        return string.Equals(source.Substring(Span.Start, Span.Length), ExpectedText ?? "", StringComparison.Ordinal);
    }
}
