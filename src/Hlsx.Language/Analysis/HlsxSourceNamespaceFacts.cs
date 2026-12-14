using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal static class HlsxSourceNamespaceFacts
{
    public static IReadOnlyList<HlsxSourceNamespaceScope> FindScopes(string code)
    {
        if(string.IsNullOrEmpty(code))
            return [];

        List<HlsxSourceNamespaceScope> scopes = [];
        for(int i = 0; i < code.Length;)
        {
            if(!HlsxIdentifierSyntax.IsStart(code[i]))
            {
                i++;
                continue;
            }

            int tokenStart = i++;
            while(i < code.Length && HlsxIdentifierSyntax.IsPart(code[i]))
                i++;
            if(!code.AsSpan(tokenStart, i - tokenStart).SequenceEqual("namespace".AsSpan()))
                continue;

            int cursor = SkipWhitespace(code, i);
            if(!TryReadNamespacePath(code, ref cursor, out string localPath))
                continue;
            cursor = SkipWhitespace(code, cursor);
            if(cursor >= code.Length || code[cursor] != '{')
                continue;

            int bodyClose = HlsxTextStructure.FindMatchingForward(code, cursor, '{', '}');
            if(bodyClose < 0)
                continue;

            string parentPath = FindContainingNamespacePath(scopes, tokenStart);
            string qualifiedName = parentPath.Length == 0 ? localPath : parentPath + "." + localPath;
            scopes.Add(new HlsxSourceNamespaceScope(qualifiedName, cursor, bodyClose));
        }
        return scopes;
    }

    public static int[] BuildBraceDepthMap(string code)
    {
        int[] depths = new int[(code?.Length ?? 0) + 1];
        if(string.IsNullOrEmpty(code))
            return depths;

        int depth = 0;
        for(int i = 0; i < code.Length; i++)
        {
            depths[i] = depth;
            if(code[i] == '{')
                depth++;
            else if(code[i] == '}' && depth > 0)
                depth--;
        }
        depths[code.Length] = depth;
        return depths;
    }

    public static bool TryGetDeclarationNamespace(IReadOnlyList<HlsxSourceNamespaceScope> scopes, int[] braceDepthMap, int position, out string namespaceName)
    {
        namespaceName = "";
        if(position < 0 || position >= braceDepthMap.Length)
            return false;

        int namespaceDepth = 0;
        int innermostOpen = -1;
        for(int i = 0; i < scopes.Count; i++)
        {
            HlsxSourceNamespaceScope scope = scopes[i];
            if(position <= scope.BodyOpen || position >= scope.BodyClose)
                continue;
            namespaceDepth++;
            if(scope.BodyOpen <= innermostOpen)
                continue;
            innermostOpen = scope.BodyOpen;
            namespaceName = scope.QualifiedName;
        }

        return braceDepthMap[position] == namespaceDepth;
    }

    static bool TryReadNamespacePath(string code, ref int cursor, out string path)
    {
        path = "";
        List<string> parts = [];
        while(cursor < code.Length)
        {
            cursor = SkipWhitespace(code, cursor);
            if(cursor >= code.Length || !HlsxIdentifierSyntax.IsStart(code[cursor]))
                return false;

            int start = cursor++;
            while(cursor < code.Length && HlsxIdentifierSyntax.IsPart(code[cursor]))
                cursor++;
            parts.Add(code[start..cursor]);

            int separator = SkipWhitespace(code, cursor);
            if(separator < code.Length && code[separator] == '.')
            {
                cursor = separator + 1;
                continue;
            }
            if(separator + 1 < code.Length && code[separator] == ':' && code[separator + 1] == ':')
            {
                cursor = separator + 2;
                continue;
            }
            cursor = separator;
            break;
        }

        path = string.Join('.', parts);
        return path.Length > 0;
    }

    static string FindContainingNamespacePath(IReadOnlyList<HlsxSourceNamespaceScope> scopes, int position)
    {
        string path = "";
        int innermostOpen = -1;
        for(int i = 0; i < scopes.Count; i++)
        {
            HlsxSourceNamespaceScope scope = scopes[i];
            if(position <= scope.BodyOpen || position >= scope.BodyClose || scope.BodyOpen <= innermostOpen)
                continue;
            innermostOpen = scope.BodyOpen;
            path = scope.QualifiedName;
        }
        return path;
    }

    static int SkipWhitespace(string code, int index)
    {
        while(index < code.Length && char.IsWhiteSpace(code[index]))
            index++;
        return index;
    }
}
