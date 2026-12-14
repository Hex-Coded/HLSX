namespace Hlsx.Language.Materials;

public sealed class HlsxHideIfExpression
{
    readonly HideIfNode root;

    HlsxHideIfExpression(HideIfNode root)
    {
        this.root = root ?? throw new ArgumentNullException(nameof(root));
    }

    internal static HlsxHideIfExpression? Create(HideIfNode? source)
    {
        return source == null ? null : new HlsxHideIfExpression(source.DeepClone());
    }

    public bool Evaluate(Func<string, float?> lookup)
    {
        return lookup != null && root.Evaluate(lookup);
    }

    public HideIfNode CreateMutableCopy()
    {
        return root.DeepClone();
    }
}
