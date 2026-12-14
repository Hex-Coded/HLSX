using System.Text.RegularExpressions;
using Hlsx.Language.AutoParams;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal sealed class HlsxSourceDeclarationIndex
{
    const string IdentifierBoundaryAfter = @"(?![A-Za-z0-9_])";
    const string IdentifierPattern = @"[A-Za-z_][A-Za-z0-9_]*";
    const string ParameterTypePattern = @"(?:float(?:[1-4])?|int(?:[1-4])?|uint(?:[1-4])?|bool|half(?:[1-4])?|double(?:[1-4])?)";
    static readonly Regex ParameterDeclarationPattern = new(@"\b" + ParameterTypePattern + @"\s+(?<name>" + IdentifierPattern + @")" + IdentifierBoundaryAfter, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    static readonly Regex ResourceDeclarationPattern = new(@"\b" + HlsxSourcePatterns.AllTextureTypesPattern + HlsxSourcePatterns.TextureGenericArgsPattern + @"\s+(?<name>" + IdentifierPattern + @")" + IdentifierBoundaryAfter, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    static readonly Regex RegisterPattern = new(@"\bregister\s*\(\s*(?<reg>(?<type>[A-Za-z])\s*(?<slot>\d+))" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    readonly IReadOnlyDictionary<string, int> parameterDeclarations;
    readonly IReadOnlyDictionary<string, int> parameterNames;
    readonly IReadOnlyDictionary<string, int> resourceDeclarations;
    readonly IReadOnlyDictionary<(char RegisterType, int Slot), int> resourceRegisters;

    HlsxSourceDeclarationIndex(IReadOnlyDictionary<string, int> parameterDeclarations, IReadOnlyDictionary<string, int> parameterNames, IReadOnlyDictionary<string, int> resourceDeclarations, IReadOnlyDictionary<(char RegisterType, int Slot), int> resourceRegisters)
    {
        this.parameterDeclarations = parameterDeclarations;
        this.parameterNames = parameterNames;
        this.resourceDeclarations = resourceDeclarations;
        this.resourceRegisters = resourceRegisters;
    }

    internal static HlsxSourceDeclarationIndex Build(string? source)
    {
        source ??= "";
        Dictionary<string, int> parameters = new(StringComparer.Ordinal);
        Dictionary<string, int> parameterNames = new(StringComparer.Ordinal);
        Dictionary<string, int> resources = new(StringComparer.Ordinal);
        Dictionary<(char RegisterType, int Slot), int> registers = [];
        if(source.Length == 0)
            return new HlsxSourceDeclarationIndex(parameters, parameterNames, resources, registers);

        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        AddParameterDeclarations(snapshot, parameters, parameterNames);
        AddResourceDeclarations(snapshot, resources);
        AddRegisters(snapshot, registers);
        return new HlsxSourceDeclarationIndex(parameters, parameterNames, resources, registers);
    }

    internal int FindParameterDeclarationIndex(string? name) => TryFind(parameterDeclarations, name);
    internal int FindParameterNameIndex(string? name) => TryFind(parameterNames, name);
    internal int FindResourceDeclarationIndex(string? name) => TryFind(resourceDeclarations, name);
    internal int FindTextureRegisterIndex(int slot) => FindResourceRegisterIndex('t', slot);
    internal int FindSamplerRegisterIndex(int slot) => FindResourceRegisterIndex('s', slot);
    internal int FindCBufferRegisterIndex(int slot) => FindResourceRegisterIndex('b', slot);
    internal int FindResourceRegisterIndex(char registerType, int slot) => slot >= 0 && resourceRegisters.TryGetValue((char.ToLowerInvariant(registerType), slot), out int index) ? index : -1;

    static void AddParameterDeclarations(HlsxSourceSnapshot snapshot, Dictionary<string, int> declarations, Dictionary<string, int> names)
    {
        if(HlslCBufferReader.TryFindCBufferByRegister(snapshot, HlsxConventions.CBuffer.UserRegister, out HlslCBufferBody body))
        {
            List<HlslCBufferDeclaration> parsed = HlslCBufferReader.ReadDeclarations(body);
            for(int i = 0; i < parsed.Count; i++)
            {
                HlslCBufferDeclaration declaration = parsed[i];
                if(string.IsNullOrWhiteSpace(declaration.Name))
                    continue;
                declarations.TryAdd(declaration.Name, declaration.StatementStart);
                names.TryAdd(declaration.Name, declaration.NameStart);
            }
            return;
        }

        AddTopLevelMatches(snapshot, ParameterDeclarationPattern, declarations, names);
    }

    static void AddResourceDeclarations(HlsxSourceSnapshot snapshot, Dictionary<string, int> declarations)
    {
        AddTopLevelMatches(snapshot, ResourceDeclarationPattern, declarations, null);
    }

    static void AddTopLevelMatches(HlsxSourceSnapshot snapshot, Regex pattern, Dictionary<string, int> declarations, Dictionary<string, int>? names)
    {
        MatchCollection matches = pattern.Matches(snapshot.CodeMask);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsTopLevelPosition(match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length))
                continue;
            Group nameGroup = match.Groups["name"];
            string name = nameGroup.Value;
            if(name.Length == 0)
                continue;
            declarations.TryAdd(name, match.Index);
            names?.TryAdd(name, nameGroup.Index);
        }
    }

    static void AddRegisters(HlsxSourceSnapshot snapshot, Dictionary<(char RegisterType, int Slot), int> destination)
    {
        MatchCollection matches = RegisterPattern.Matches(snapshot.CodeMask);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsTopLevelPosition(match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length) || !HlsxRegisterSyntax.IsDefaultSpace(match))
                continue;
            string typeText = match.Groups["type"].Value;
            if(typeText.Length != 1 || !int.TryParse(match.Groups["slot"].Value, out int slot))
                continue;
            destination.TryAdd((char.ToLowerInvariant(typeText[0]), slot), match.Groups["reg"].Index);
        }
    }

    static int TryFind(IReadOnlyDictionary<string, int> declarations, string? name)
    {
        if(string.IsNullOrWhiteSpace(name))
            return -1;
        return declarations.TryGetValue(name, out int index) ? index : -1;
    }
}
