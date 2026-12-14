namespace Hlsx.Language.Analysis;

public sealed class HlsxParameterUsage
{
    public HlsxSourceSpan ParameterSpan { get; }
    public HlsxSourceSpan ExpressionSpan { get; }
    public int LineNumber { get; }
    public IReadOnlyList<HlsxEngineValueReference> EngineValues { get; }

    internal HlsxParameterUsage(HlsxSourceSpan parameterSpan, HlsxSourceSpan expressionSpan, int lineNumber, IReadOnlyList<HlsxEngineValueReference> engineValues)
    {
        ParameterSpan = parameterSpan;
        ExpressionSpan = expressionSpan;
        LineNumber = lineNumber;
        EngineValues = engineValues ?? Array.Empty<HlsxEngineValueReference>();
    }
}
