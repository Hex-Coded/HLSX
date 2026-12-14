using System.Text.RegularExpressions;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryReferenceProcessor
{
    static readonly Regex StandardLibraryFunctionCallRegex = new(@"\b(?<ns>[A-Z][A-Za-z0-9_]*)\s*\.\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\(", RegexOptions.Compiled);
    static readonly Regex StandardLibraryConstantRegex = new(@"\b(?<ns>[A-Z][A-Za-z0-9_]*)\s*\.\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)\b(?!\s*\()", RegexOptions.Compiled);

    public static string Rewrite(string source, HashSet<string> requestedPaths, Dictionary<string, HashSet<int>> requestedOverloads)
    {
        string rewritten = RewriteFunctionCalls(source, requestedPaths, requestedOverloads);
        rewritten = RewriteConstants(rewritten, requestedPaths);
        AddTypeReferences(HlsxSourceScanner.CreateSnapshot(rewritten), requestedPaths);
        return rewritten;
    }

    public static bool TryFindUnrewrittenReference(HlsxSourceSnapshot snapshot, out string reference)
    {
        if(TryFindKnownNamespaceReference(snapshot, StandardLibraryFunctionCallRegex, out reference))
            return true;
        return TryFindKnownNamespaceReference(snapshot, StandardLibraryConstantRegex, out reference);
    }

    public static void Validate(HlsxSourceSnapshot snapshot, HashSet<string> requestedPaths, List<HlsxDiagnostic> diagnostics)
    {
        ValidateReferences(snapshot, StandardLibraryFunctionCallRegex, isFunctionCall: true, requestedPaths, diagnostics);
        ValidateReferences(snapshot, StandardLibraryConstantRegex, isFunctionCall: false, requestedPaths, diagnostics);
        AddTypeReferences(snapshot, requestedPaths);
    }

    public static int CountCallArguments(string codeMask, int openParen)
    {
        if(string.IsNullOrEmpty(codeMask) || openParen < 0 || openParen >= codeMask.Length || codeMask[openParen] != '(')
            return -1;
        int closeParen = HlsxTextStructure.FindMatchingForward(codeMask, openParen, '(', ')');
        if(closeParen < 0)
            return -1;
        string arguments = codeMask[(openParen + 1)..closeParen].Trim();
        if(arguments.Length == 0)
            return 0;
        return HlsxTextStructure.SplitTopLevel(arguments, ',').Count;
    }

    static void ValidateReferences(HlsxSourceSnapshot snapshot, Regex pattern, bool isFunctionCall, HashSet<string> requestedPaths, List<HlsxDiagnostic> diagnostics)
    {
        string codeMask = snapshot.CodeMask;
        MatchCollection matches = pattern.Matches(codeMask);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsExecutableRange(match.Index, match.Length) || !ShouldProcessMatch(codeMask, match))
                continue;

            string path = GetPath(match);
            int start = match.Groups["ns"].Index;
            int end = match.Groups["name"].Index + match.Groups["name"].Length;
            int length = System.Math.Max(1, end - start);

            if(!HlsxStandardLibraryRegistry.TryGetSymbol(path, out HlsxStandardLibrarySymbol? symbol) || symbol == null)
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.UnknownStandardLibrarySymbol, $"Unknown HLSX standard-library symbol '{path}'.", snapshot.Source, start, length, path));
                continue;
            }

            if(isFunctionCall && symbol.Kind != HlsxStandardLibrarySymbolKind.Function)
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidStandardLibrarySymbolUsage, $"HLSX standard-library symbol '{path}' is a constant and cannot be called like a function.", snapshot.Source, start, length, path));
                continue;
            }

            if(!isFunctionCall && symbol.Kind != HlsxStandardLibrarySymbolKind.Constant)
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidStandardLibrarySymbolUsage, $"HLSX standard-library symbol '{path}' is a function and must be called with parentheses.", snapshot.Source, start, length, path));
                continue;
            }

            _ = requestedPaths.Add(path);
        }
    }

    static bool TryFindKnownNamespaceReference(HlsxSourceSnapshot snapshot, Regex pattern, out string reference)
    {
        string codeMask = snapshot.CodeMask;
        MatchCollection matches = pattern.Matches(codeMask);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsExecutableRange(match.Index, match.Length))
                continue;
            if(!AutoParams.HlsxSourceIdentifierRewriter.IsValidReferenceStart(codeMask, match.Index))
                continue;

            string namespaceName = match.Groups["ns"].Value;
            string path = namespaceName + "." + match.Groups["name"].Value;
            if(!HlsxStandardLibraryRegistry.IsKnownNamespace(namespaceName) || AutoParams.HlsxEngineValuePaths.IsEngineValuePath(path))
                continue;

            reference = path;
            return true;
        }

        reference = "";
        return false;
    }

    static string RewriteFunctionCalls(string source, HashSet<string> requestedPaths, Dictionary<string, HashSet<int>> requestedOverloads)
    {
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        return HlsxSourceRewriter.ReplaceCodeMatches(snapshot, StandardLibraryFunctionCallRegex, match =>
        {
            string path = GetPath(match);
            if(!HlsxStandardLibraryRegistry.TryGetSymbol(path, out HlsxStandardLibrarySymbol? symbol) || symbol == null)
                throw new InvalidOperationException("Unknown HLSX standard library function `" + path + "`.");
            if(symbol.Kind != HlsxStandardLibrarySymbolKind.Function)
                throw new InvalidOperationException("HLSX standard library symbol `" + path + "` is not a callable function.");

            _ = requestedPaths.Add(path);
            RegisterRequestedOverload(requestedOverloads, path, CountCallArguments(codeMask, match.Index + match.Length - 1));
            return symbol.Symbol + "(";
        }, match => ShouldProcessMatch(codeMask, match));
    }

    static void RegisterRequestedOverload(Dictionary<string, HashSet<int>> requestedOverloads, string path, int parameterCount)
    {
        if(parameterCount < 0)
            return;
        if(!requestedOverloads.TryGetValue(path, out HashSet<int>? counts))
            requestedOverloads[path] = counts = [];
        _ = counts.Add(parameterCount);
    }

    static string RewriteConstants(string source, HashSet<string> requestedPaths)
    {
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        return HlsxSourceRewriter.ReplaceCodeMatches(snapshot, StandardLibraryConstantRegex, match =>
        {
            string path = GetPath(match);
            if(!HlsxStandardLibraryRegistry.TryGetSymbol(path, out HlsxStandardLibrarySymbol? symbol) || symbol == null)
                throw new InvalidOperationException("Unknown HLSX standard library constant `" + path + "`.");
            if(symbol.Kind != HlsxStandardLibrarySymbolKind.Constant)
                throw new InvalidOperationException("HLSX standard library symbol `" + path + "` is not a constant.");

            _ = requestedPaths.Add(path);
            return symbol.Symbol;
        }, match => ShouldProcessMatch(codeMask, match));
    }

    static void AddTypeReferences(HlsxSourceSnapshot snapshot, HashSet<string> requestedPaths)
    {
        foreach(KeyValuePair<string, HlsxStandardLibrarySymbol> entry in HlsxStandardLibraryRegistry.PublicTypes)
        {
            string name = entry.Key;
            string codeMask = snapshot.CodeMask;
            for(int index = codeMask.IndexOf(name, StringComparison.Ordinal); index >= 0; index = codeMask.IndexOf(name, index + name.Length, StringComparison.Ordinal))
            {
                int end = index + name.Length;
                if((index > 0 && IsIdentifierCharacter(codeMask[index - 1])) || (end < codeMask.Length && IsIdentifierCharacter(codeMask[end])))
                    continue;
                if(!snapshot.IsExecutableRange(index, name.Length))
                    continue;
                _ = requestedPaths.Add(entry.Value.Path);
                break;
            }
        }
    }

    static bool IsIdentifierCharacter(char value) => char.IsLetterOrDigit(value) || value == '_';

    static bool ShouldProcessMatch(string codeMask, Match match)
    {
        if(!AutoParams.HlsxSourceIdentifierRewriter.IsValidReferenceStart(codeMask, match.Index))
            return false;
        string namespaceName = match.Groups["ns"].Value;
        if(!HlsxStandardLibraryRegistry.IsKnownNamespace(namespaceName))
            return false;
        return !AutoParams.HlsxEngineValuePaths.IsEngineValuePath(GetPath(match));
    }

    static string GetPath(Match match) => match.Groups["ns"].Value + "." + match.Groups["name"].Value;
}
