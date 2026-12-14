namespace Hlsx.Language.Materials;

/// <summary>
/// Either a parameter-name reference or a float literal.
/// Comparing two parameters is allowed.
/// </summary>
public readonly struct HideIfOperand
{
    public string? ParamName { get; }
    public float LiteralValue { get; }

    HideIfOperand(string? paramName, float literalValue)
    {
        ParamName = paramName;
        LiteralValue = literalValue;
    }

    public static HideIfOperand Param(string name) => new(name?.Trim(), 0f);
    public static HideIfOperand Literal(float value) => new(null, value);

    public float? Resolve(Func<string, float?> lookup) => !string.IsNullOrWhiteSpace(ParamName) ? lookup(ParamName!) : LiteralValue;
}
