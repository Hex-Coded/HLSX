namespace Hlsx.Language.Materials;

public sealed class HideIfConstant : HideIfNode
{
    public static readonly HideIfConstant True = new(true);
    public static readonly HideIfConstant False = new(false);

    readonly bool value;

    HideIfConstant(bool value) => this.value = value;

    public override bool Evaluate(Func<string, float?> lookup) => value;
}
