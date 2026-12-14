namespace Hlsx.Language.Analysis;

public sealed class HlsxEngineValueUsage
{
    public HlsxEngineValueSource Source { get; }
    public HlsxSourceSpan Span { get; }
    public HlsxSourceSpan ExpressionSpan { get; }
    public int LineNumber { get; }

    internal HlsxEngineValueUsage(HlsxEngineValueSource source, HlsxSourceSpan span, HlsxSourceSpan expressionSpan, int lineNumber)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
        Span = span;
        ExpressionSpan = expressionSpan;
        LineNumber = lineNumber;
    }
}
