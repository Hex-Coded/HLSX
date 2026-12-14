namespace Hlsx.Language.Materials;

public sealed class HideIfCompare : HideIfNode
{
    public HideIfOperand Left { get; set; }
    public string Operator { get; set; } = "!=";
    public HideIfOperand Right { get; set; }

    public override bool Evaluate(Func<string, float?> lookup)
    {
        if(lookup == null)
            return false;

        float? left = Left.Resolve(lookup);
        float? right = Right.Resolve(lookup);

        if(left == null || right == null)
            return false;

        float l = left.Value;
        float r = right.Value;

        return Operator switch
        {
            "==" => Math.Abs(l - r) <= 0.0001f,
            "!=" => Math.Abs(l - r) > 0.0001f,
            ">" => l > r,
            "<" => l < r,
            ">=" => l >= r,
            "<=" => l <= r,
            _ => false
        };
    }
}
