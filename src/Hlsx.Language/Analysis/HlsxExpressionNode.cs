using System.Collections.ObjectModel;

namespace Hlsx.Language.Analysis;

public sealed class HlsxExpressionNode
{
    public HlsxExpressionNodeKind Kind { get; }
    public HlsxSourceSpan Span { get; }
    public string HlslType { get; }
    public string Text { get; }
    public string Operator { get; }
    public HlsxSourceSpan OperatorSpan { get; }
    public string SymbolName { get; }
    public HlsxExpressionReferenceKind ReferenceKind { get; }
    public IReadOnlyList<HlsxExpressionNode> Children { get; }

    internal HlsxExpressionNode(HlsxExpressionNodeKind kind, HlsxSourceSpan span, string hlslType, string text, string @operator, string symbolName, HlsxExpressionReferenceKind referenceKind, IReadOnlyList<HlsxExpressionNode>? children = null, HlsxSourceSpan operatorSpan = default)
    {
        Kind = kind;
        Span = span;
        HlslType = hlslType ?? "";
        Text = text ?? "";
        Operator = @operator ?? "";
        OperatorSpan = operatorSpan;
        SymbolName = symbolName ?? "";
        ReferenceKind = referenceKind;
        Children = children == null || children.Count == 0 ? Array.Empty<HlsxExpressionNode>() : new ReadOnlyCollection<HlsxExpressionNode>(children.ToArray());
    }

    public bool IsResolvedReference => Kind == HlsxExpressionNodeKind.Reference && ReferenceKind is HlsxExpressionReferenceKind.EngineValue or HlsxExpressionReferenceKind.MaterialParameter;
}
