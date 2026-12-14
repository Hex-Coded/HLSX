namespace Hlsx.Language.Materials;

/// <summary>
/// Base node for [HideIf(...)] visibility expressions.
/// </summary>
public abstract class HideIfNode
{
    public abstract bool Evaluate(Func<string, float?> lookup);

    public HideIfNode DeepClone()
    {
        return this switch
        {
            HideIfConstant constant => constant,
            HideIfAnd and => new HideIfAnd
            {
                Left = and.Left.DeepClone(),
                Right = and.Right.DeepClone()
            },
            HideIfOr or => new HideIfOr
            {
                Left = or.Left.DeepClone(),
                Right = or.Right.DeepClone()
            },
            HideIfNot not => new HideIfNot
            {
                Inner = not.Inner.DeepClone()
            },
            HideIfCompare compare => new HideIfCompare
            {
                Left = compare.Left,
                Operator = compare.Operator,
                Right = compare.Right
            },
            _ => throw new NotSupportedException($"Unsupported HideIf node type '{GetType().FullName}'.")
        };
    }
}
