using Hlsx.Language.Materials;

namespace Hlsx.Language.Analysis;

public sealed class HlsxParameterRestoreHints
{
    static readonly HashSet<string> EmptyNames = new(StringComparer.Ordinal);

    public static HlsxParameterRestoreHints Empty { get; } = new(EmptyNames, EmptyNames, EmptyNames, EmptyNames);

    readonly HashSet<string> rangeParams;
    readonly HashSet<string> colorParams;
    readonly HashSet<string> boolParams;
    readonly HashSet<string> enumParams;

    HlsxParameterRestoreHints(HashSet<string> rangeParams, HashSet<string> colorParams, HashSet<string> boolParams, HashSet<string> enumParams)
    {
        this.rangeParams = rangeParams ?? EmptyNames;
        this.colorParams = colorParams ?? EmptyNames;
        this.boolParams = boolParams ?? EmptyNames;
        this.enumParams = enumParams ?? EmptyNames;
    }

    public static HlsxParameterRestoreHints FromParsedCBuffer(ShaderDefaultsParser.ParsedCBufferB0? parsed)
    {
        if(parsed == null)
            return Empty;

        return new HlsxParameterRestoreHints(Freeze(parsed.RangeParams.Keys), Freeze(parsed.ColorParams), Freeze(parsed.BoolParams), Freeze(parsed.EnumParams.Keys));
    }

    public bool AllowsRangeRestore(string name) => !HasDeclaredRange(name);
    public bool HasDeclaredRange(string name) => !string.IsNullOrWhiteSpace(name) && rangeParams.Contains(name);
    public bool ShaderDeclaresColor(string name) => !string.IsNullOrWhiteSpace(name) && colorParams.Contains(name);
    public bool ShaderDeclaresBool(string name) => !string.IsNullOrWhiteSpace(name) && boolParams.Contains(name);
    public bool ShaderDeclaresEnum(string name) => !string.IsNullOrWhiteSpace(name) && enumParams.Contains(name);
    static HashSet<string> Freeze(IEnumerable<string>? source) => source == null ? EmptyNames : new HashSet<string>(source, StringComparer.Ordinal);
}