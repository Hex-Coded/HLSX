using System.Text.RegularExpressions;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryGeneratedNameValidator
{
    static readonly Regex GeneratedFunctionDefinitionRegex = new(@"(?m)^\s*[A-Za-z_][A-Za-z0-9_<>\[\]]*(?:\s+[A-Za-z_][A-Za-z0-9_<>\[\]]*)*\s+(?<name>_[A-Za-z_][A-Za-z0-9_]*)\s*\([^;{}]*\)\s*(?::[^{}]+)?\{", RegexOptions.Compiled);
    static readonly Regex GeneratedConstantDefinitionRegex = new(@"(?m)^\s*(?:static\s+)?const\s+[A-Za-z_][A-Za-z0-9_<>\[\]]*\s+(?<name>_[A-Za-z_][A-Za-z0-9_]*)\s*=", RegexOptions.Compiled);
    static readonly Regex GeneratedStructDefinitionRegex = new(@"(?m)^\s*(?:struct|enum)\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\{", RegexOptions.Compiled);
    static readonly Regex AuthoredTypeDeclarationRegex = new(@"\b(?:struct|class|interface|enum)\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\b|\btypealias\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*=|\btypedef\s+[^;{}\r\n]+\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*;", RegexOptions.Compiled);
    static readonly Regex PreprocessorDefineRegex = new(@"(?m)^\s*#\s*define\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\b", RegexOptions.Compiled);

    public static void Validate(HlsxSourceSnapshot snapshot, IReadOnlyList<HlsxStandardLibrarySymbol> emissionOrder, List<HlsxDiagnostic> diagnostics)
    {
        Dictionary<string, string> privateOwners = new(StringComparer.Ordinal);
        Dictionary<string, string> generatedTypeOwners = new(StringComparer.Ordinal);

        for(int i = 0; i < emissionOrder.Count; i++)
        {
            HlsxStandardLibrarySymbol symbol = emissionOrder[i];
            if(symbol.Kind != HlsxStandardLibrarySymbolKind.Type)
                privateOwners.TryAdd(symbol.Symbol, symbol.Path);
            CollectGeneratedNames(symbol.Hlsl, symbol.Path, privateOwners, generatedTypeOwners);
        }

        List<(int Index, int Length, string Name, string Owner, bool IsType)> conflicts = [];
        foreach(KeyValuePair<string, string> pair in privateOwners)
        {
            int index = FindExecutableIdentifier(snapshot, pair.Key);
            if(index >= 0)
                conflicts.Add((index, pair.Key.Length, pair.Key, pair.Value, false));
        }

        MatchCollection typeDeclarations = AuthoredTypeDeclarationRegex.Matches(snapshot.CodeMask);
        for(int i = 0; i < typeDeclarations.Count; i++)
        {
            Match match = typeDeclarations[i];
            Group nameGroup = match.Groups["name"];
            if(!nameGroup.Success || !generatedTypeOwners.TryGetValue(nameGroup.Value, out string? owner))
                continue;
            if(!snapshot.IsTopLevelPosition(match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length))
                continue;
            conflicts.Add((nameGroup.Index, nameGroup.Length, nameGroup.Value, owner, true));
        }

        MatchCollection preprocessorDefines = PreprocessorDefineRegex.Matches(snapshot.Source);
        for(int i = 0; i < preprocessorDefines.Count; i++)
        {
            Match match = preprocessorDefines[i];
            Group nameGroup = match.Groups["name"];
            if(!nameGroup.Success || !IsPreprocessorRange(snapshot, match.Index, match.Length))
                continue;
            if(privateOwners.TryGetValue(nameGroup.Value, out string? privateOwner))
                conflicts.Add((nameGroup.Index, nameGroup.Length, nameGroup.Value, privateOwner, false));
            else if(generatedTypeOwners.TryGetValue(nameGroup.Value, out string? typeOwner))
                conflicts.Add((nameGroup.Index, nameGroup.Length, nameGroup.Value, typeOwner, true));
        }

        conflicts.Sort(static (left, right) => left.Index.CompareTo(right.Index));
        HashSet<string> reported = new(StringComparer.Ordinal);
        for(int i = 0; i < conflicts.Count; i++)
        {
            (int index, int length, string name, string owner, bool isType) = conflicts[i];
            if(!reported.Add(name))
                continue;
            string message = isType ? $"Type name '{name}' conflicts with a generated HLSX standard-library type required by '{owner}'." : $"'{name}' is reserved by the HLSX standard-library generator when '{owner}' is used.";
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.ReservedStandardLibraryGeneratedName, message, snapshot.Source, index, length, name));
        }
    }

    static void CollectGeneratedNames(string hlsl, string ownerPath, Dictionary<string, string> privateOwners, Dictionary<string, string> generatedTypeOwners)
    {
        AddGeneratedMatches(GeneratedFunctionDefinitionRegex, hlsl, ownerPath, privateOwners);
        AddGeneratedMatches(GeneratedConstantDefinitionRegex, hlsl, ownerPath, privateOwners);
        AddGeneratedMatches(GeneratedStructDefinitionRegex, hlsl, ownerPath, generatedTypeOwners);
    }

    static void AddGeneratedMatches(Regex regex, string hlsl, string ownerPath, Dictionary<string, string> owners)
    {
        MatchCollection matches = regex.Matches(hlsl ?? "");
        for(int i = 0; i < matches.Count; i++)
        {
            string name = matches[i].Groups["name"].Value;
            if(!string.IsNullOrWhiteSpace(name))
                owners.TryAdd(name, ownerPath);
        }
    }

    static int FindExecutableIdentifier(HlsxSourceSnapshot snapshot, string identifier)
    {
        string codeMask = snapshot.CodeMask;
        int searchStart = 0;
        while(searchStart < codeMask.Length)
        {
            int index = codeMask.IndexOf(identifier, searchStart, StringComparison.Ordinal);
            if(index < 0)
                return -1;

            int end = index + identifier.Length;
            bool validStart = index == 0 || !HlsxIdentifierSyntax.IsPart(codeMask[index - 1]);
            bool validEnd = end >= codeMask.Length || !HlsxIdentifierSyntax.IsPart(codeMask[end]);
            if(validStart && validEnd && snapshot.IsExecutableRange(index, identifier.Length))
                return index;

            searchStart = index + System.Math.Max(1, identifier.Length);
        }
        return -1;
    }

    static bool IsPreprocessorRange(HlsxSourceSnapshot snapshot, int start, int length)
    {
        int end = start + length;
        for(int i = 0; i < snapshot.Segments.Count; i++)
        {
            HlsxSourceSegment segment = snapshot.Segments[i];
            if(segment.End <= start)
                continue;
            if(segment.Start >= end)
                break;
            return segment.Kind == HlsxSourceSegmentKind.Preprocessor;
        }
        return false;
    }
}
