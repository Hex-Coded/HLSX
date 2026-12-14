namespace Hlsx.Language.Materials;

public sealed class HideIfNot : HideIfNode
{
    public HideIfNode Inner { get; set; } = HideIfConstant.False;

    public override bool Evaluate(Func<string, float?> lookup) => !Inner.Evaluate(lookup);
}
