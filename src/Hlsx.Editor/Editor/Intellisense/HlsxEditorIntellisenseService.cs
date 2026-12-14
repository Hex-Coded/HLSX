using Hlsx.Language.AutoParams;
using Hlsx.Language.Text;
using Hlsx.Language.Documentation;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;

namespace Hlsx.Language.Editor.Intellisense;

public sealed class HlsxEditorIntellisenseService
{
    public HlsxCompletionResult GetCompletions(string? source, int caretOffset)
    {
        source ??= "";
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        int caret = Math.Clamp(caretOffset, 0, source.Length);

        if(TryGetAttributeContext(snapshot, caret, out int attributeStart, out string attributePrefix))
            return new HlsxCompletionResult(attributeStart, Filter(HlsxStaticCompletionCatalog.Attributes, attributePrefix));

        int replacementStart = FindIdentifierStart(source, caret);
        string prefix = source[replacementStart..caret];
        string? parentPath = ReadParentDottedPath(source, replacementStart);

        IReadOnlyList<HlsxCompletionItem> items = parentPath == null
            ? Sort(BuildRootCompletions(snapshot, caret, prefix))
            : BuildMemberCompletions(parentPath, snapshot, caret, prefix);

        return new HlsxCompletionResult(replacementStart, items);
    }

    public HlsxSignatureHelpResult? GetSignatureHelp(string? source, int caretOffset)
    {
        source ??= "";
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        int caret = Math.Clamp(caretOffset, 0, source.Length);
        if(!TryFindEnclosingCall(snapshot, caret, out string functionName, out int argumentIndex))
            return null;

        if(HlsxTextFunctionRegistry.TryResolve(functionName, out HlsxTextFunctionSpec text))
        {
            string[] signatures = HlsxTextFunctionRegistry.All.Where(x => x.Path == text.Path).Select(x => x.Signature).ToArray();
            return new HlsxSignatureHelpResult(text.Path, argumentIndex, signatures, text.Documentation.Summary);
        }

        if(HlsxRuntimeAudioFunctionRegistry.TryResolve(functionName, out HlsxRuntimeAudioFunctionSpec audio))
        {
            string[] signatures = HlsxRuntimeAudioFunctionRegistry.All.Where(x => string.Equals(x.Path, audio.Path, StringComparison.Ordinal)).Select(x => x.Signature).Distinct(StringComparer.Ordinal).ToArray();
            return new HlsxSignatureHelpResult(audio.Path, argumentIndex, signatures, audio.Documentation.Summary);
        }

        if(HlsxRuntimeMetricFunctionRegistry.TryResolve(functionName, out HlsxRuntimeMetricFunctionSpec metric))
        {
            string[] signatures = HlsxRuntimeMetricFunctionRegistry.All.Where(x => string.Equals(x.Path, metric.Path, StringComparison.Ordinal)).Select(x => x.Signature).Distinct(StringComparer.Ordinal).ToArray();
            return new HlsxSignatureHelpResult(metric.Path, argumentIndex, signatures, metric.Documentation.Summary);
        }

        if(TryResolveStandardLibraryFunction(functionName, out HlsxStandardLibrarySymbol? symbol) && symbol != null)
            return new HlsxSignatureHelpResult(symbol.Path, argumentIndex, symbol.Signatures, HlsxStandardLibraryApplicabilityText.Append(symbol.Documentation.Summary, symbol));

        if(TryFindUserFunction(snapshot, functionName, out string signature))
            return new HlsxSignatureHelpResult(functionName, argumentIndex, [signature], "User-authored function.");

        return null;
    }

    static List<HlsxCompletionItem> BuildRootCompletions(HlsxSourceSnapshot snapshot, int caret, string prefix)
    {
        IReadOnlyList<HlsxCompletionItem> stable = HlsxStaticCompletionCatalog.Root;
        List<HlsxCompletionItem> items = new(string.IsNullOrWhiteSpace(prefix) ? stable.Count + 16 : 16);
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach(HlsxCompletionItem item in stable)
        {
            if(MatchesPrefix(item.Text, prefix) && seen.Add(item.Text))
                items.Add(item);
        }
        foreach(HlsxSourceSymbol symbol in HlsxEditorSourceSymbolScanner.Scan(snapshot, caret))
        {
            if(MatchesPrefix(symbol.Name, prefix) && seen.Add(symbol.Name))
                items.Add(symbol.ToCompletion());
        }
        return items;
    }

    static IReadOnlyList<HlsxCompletionItem> BuildMemberCompletions(string parentPath, HlsxSourceSnapshot snapshot, int caret, string prefix)
    {
        if(string.IsNullOrWhiteSpace(parentPath))
            return [];
        parentPath = parentPath.Trim();

        if(HlsxStaticCompletionCatalog.TryGetMembers(parentPath, out IReadOnlyList<HlsxCompletionItem> builtIn))
            return Filter(builtIn, prefix);

        if(HlsxEditorSourceSymbolScanner.TryResolveExpressionType(snapshot, caret, parentPath, out string typeName))
        {
            if(HlsxVectorSwizzleFacts.TryGetVectorType(typeName, out string scalar, out int width))
                return BuildSwizzleCompletions(scalar, width, prefix);

            if(HlsxAuthoringTypeIntellisenseCatalog.TryGetMembers(typeName, out IReadOnlyList<HlsxAuthoringTypeMember> generatedMembers))
            {
                return Filter(generatedMembers.Select(member => new HlsxCompletionItem(member.Name, member.Name, HlsxCompletionKind.Field, "hlsx", member.Type + " " + member.Name, member.Documentation)).ToList(), prefix);
            }

            IReadOnlyList<HlsxSourceTypeMember> sourceMembers = HlsxEditorSourceSymbolScanner.GetTypeMembers(snapshot, typeName);
            if(sourceMembers.Count > 0)
            {
                return Filter(sourceMembers.Select(member => new HlsxCompletionItem(member.Name, member.Name, HlsxCompletionKind.Field, "source", member.Type + " " + member.Name, "User-authored field.")).ToList(), prefix);
            }
        }

        return [];
    }

    static IReadOnlyList<HlsxCompletionItem> BuildSwizzleCompletions(string scalar, int width, string prefix)
    {
        // Include every legal continuation so popup prefix caching is safe.
        List<HlsxCompletionItem> items = [];
        if(prefix.Length > 4)
            return items;
        for(int length = Math.Max(1, prefix.Length); length <= 4; length++)
        {
            AddSwizzles(HlsxVectorSwizzleFacts.PositionComponents, length);
            AddSwizzles(HlsxVectorSwizzleFacts.ColorComponents, length);
        }
        return items;

        void AddSwizzles(string alphabet, int length)
        {
            string start = prefix.ToLowerInvariant();
            if(start.Any(component => alphabet.IndexOf(component) < 0 || alphabet.IndexOf(component) >= width))
                return;
            Expand(start, alphabet, length);
        }

        void Expand(string value, string alphabet, int length)
        {
            if(value.Length == length)
            {
                items.Add(new HlsxCompletionItem(value, value, HlsxCompletionKind.Field, "hlsl", HlsxVectorSwizzleFacts.ResultType(scalar, length) + " " + value, "Vector swizzle."));
                return;
            }
            for(int i = 0; i < width; i++)
                Expand(value + alphabet[i], alphabet, length);
        }
    }

    static IReadOnlyList<HlsxCompletionItem> Filter(IReadOnlyList<HlsxCompletionItem> items, string prefix)
    {
        IEnumerable<HlsxCompletionItem> query = items;
        if(!string.IsNullOrWhiteSpace(prefix))
            query = query.Where(item => item.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        return Sort(query);
    }

    static IReadOnlyList<HlsxCompletionItem> Sort(IEnumerable<HlsxCompletionItem> items) => items.OrderBy(item => item.Kind == HlsxCompletionKind.Variable && item.Language == "source" ? -1 : CompletionPriority(item.Kind)).ThenBy(item => item.Text, StringComparer.OrdinalIgnoreCase).ToArray();

    static bool MatchesPrefix(string text, string prefix) => string.IsNullOrWhiteSpace(prefix) || text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    static int CompletionPriority(HlsxCompletionKind kind) => kind switch
    {
        HlsxCompletionKind.Namespace => 0,
        HlsxCompletionKind.Variable => 1,
        HlsxCompletionKind.Function => 2,
        HlsxCompletionKind.Field => 3,
        HlsxCompletionKind.Type => 4,
        HlsxCompletionKind.Intrinsic => 5,
        HlsxCompletionKind.Keyword => 6,
        _ => 7
    };

    static int FindIdentifierStart(string source, int caret)
    {
        int start = caret;
        while(start > 0 && HlsxIdentifierSyntax.IsPart(source[start - 1]))
            start--;
        return start;
    }

    static string? ReadParentDottedPath(string source, int replacementStart)
    {
        int cursor = replacementStart - 1;
        while(cursor >= 0 && char.IsWhiteSpace(source[cursor]))
            cursor--;
        if(cursor < 0 || source[cursor] != '.')
            return null;

        List<string> segments = [];
        while(cursor >= 0 && source[cursor] == '.')
        {
            cursor--;
            while(cursor >= 0 && char.IsWhiteSpace(source[cursor]))
                cursor--;

            int end = cursor + 1;
            while(cursor >= 0 && HlsxIdentifierSyntax.IsPart(source[cursor]))
                cursor--;
            int start = cursor + 1;
            if(start >= end)
                break;

            segments.Add(source[start..end]);
            while(cursor >= 0 && char.IsWhiteSpace(source[cursor]))
                cursor--;
        }

        if(segments.Count == 0)
            return null;
        segments.Reverse();
        return string.Join('.', segments);
    }

    static bool TryGetAttributeContext(HlsxSourceSnapshot snapshot, int caret, out int replacementStart, out string prefix)
    {
        string source = snapshot.Source;
        replacementStart = 0;
        prefix = "";
        int lineStart = source.LastIndexOf('\n', Math.Max(0, caret - 1)) + 1;
        int comment = snapshot.FindFirstLineCommentIndex(lineStart, Math.Max(0, caret - lineStart));
        if(comment < 0)
            return false;
        int open = source.LastIndexOf('[', Math.Max(comment + 2, caret - 1));
        int close = source.LastIndexOf(']', Math.Max(comment + 2, caret - 1));
        if(open < comment || close > open)
            return false;
        replacementStart = open + 1;
        while(replacementStart < caret && char.IsWhiteSpace(source[replacementStart]))
            replacementStart++;
        int tokenStart = FindIdentifierStart(source, caret);
        replacementStart = Math.Max(replacementStart, tokenStart);
        prefix = source[replacementStart..caret];
        return prefix.All(HlsxIdentifierSyntax.IsPart);
    }

    static bool TryFindEnclosingCall(HlsxSourceSnapshot snapshot, int caret, out string functionName, out int argumentIndex)
    {
        functionName = "";
        argumentIndex = 0;
        string code = snapshot.CodeMask;
        int limit = Math.Clamp(caret, 0, code.Length);
        int depth = 0;
        int commas = 0;
        for(int i = limit - 1; i >= 0; i--)
        {
            char c = code[i];
            if(c == ')')
            {
                depth++;
                continue;
            }
            if(c == '(')
            {
                if(depth > 0)
                {
                    depth--;
                    continue;
                }

                functionName = ReadCallableNameBeforeParen(code, i);
                argumentIndex = commas;
                return functionName.Length > 0;
            }
            if(c == ',' && depth == 0)
                commas++;
        }
        return false;
    }

    static string ReadCallableNameBeforeParen(string code, int openParen)
    {
        int cursor = openParen - 1;
        while(cursor >= 0 && char.IsWhiteSpace(code[cursor]))
            cursor--;
        if(cursor >= 0 && code[cursor] == '>')
        {
            int genericOpen = HlsxTextStructure.FindMatchingBackward(code, cursor, '<', '>');
            if(genericOpen >= 0)
            {
                cursor = genericOpen - 1;
                while(cursor >= 0 && char.IsWhiteSpace(code[cursor]))
                    cursor--;
            }
        }

        int end = cursor + 1;
        while(cursor >= 0 && (HlsxIdentifierSyntax.IsPart(code[cursor]) || code[cursor] == '.' || char.IsWhiteSpace(code[cursor])))
            cursor--;
        string raw = code[(cursor + 1)..end];
        return string.Concat(raw.Where(ch => !char.IsWhiteSpace(ch))).Trim('.');
    }

    static bool TryResolveStandardLibraryFunction(string name, out HlsxStandardLibrarySymbol? symbol)
    {
        symbol = null;
        if(name.IndexOf('.') < 0)
            return false;
        return HlsxStandardLibraryRegistry.TryGetSymbol(name, out symbol) && symbol?.Kind == HlsxStandardLibrarySymbolKind.Function;
    }

    static bool TryFindUserFunction(HlsxSourceSnapshot snapshot, string name, out string signature)
    {
        signature = "";
        foreach(HlsxSourceSymbol symbol in HlsxEditorSourceSymbolScanner.Scan(snapshot, snapshot.Source.Length))
        {
            if(symbol.Kind != HlsxCompletionKind.Function || !string.Equals(symbol.Name, name, StringComparison.Ordinal))
                continue;
            signature = symbol.Signature;
            return true;
        }
        return false;
    }

}
