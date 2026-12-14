namespace Hlsx.Language.Analysis;

public sealed class HlsxExpressionGraph
{
    public HlsxSourceSpan ExpressionSpan { get; }
    public HlsxExpressionNode Root { get; }
    public bool IsComplete { get; }

    internal HlsxExpressionGraph(HlsxSourceSpan expressionSpan, HlsxExpressionNode root, bool isComplete)
    {
        ExpressionSpan = expressionSpan;
        Root = root;
        IsComplete = isComplete;
    }
}
