namespace Hlsx.Language.Materials;

public sealed class HideIfAnd : HideIfNode
{
    public HideIfNode Left { get; set; } = HideIfConstant.False;
    public HideIfNode Right { get; set; } = HideIfConstant.False;

    public override bool Evaluate(Func<string, float?> lookup) => Left.Evaluate(lookup) && Right.Evaluate(lookup);
}
