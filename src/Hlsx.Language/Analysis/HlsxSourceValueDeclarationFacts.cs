using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal static class HlsxSourceValueDeclarationFacts
{
    public static bool IsDeclaredBefore(string code, int beforeIndex, IReadOnlyList<HlsxSourceFunctionParameter> parameters, int bodyOpen, int bodyClose, string name)
    {
        if(string.IsNullOrWhiteSpace(name))
            return false;
        for(int i = 0; i < parameters.Count; i++)
            if(string.Equals(parameters[i].Name, name, StringComparison.Ordinal))
                return true;
        return HasLocalDeclaration(code, bodyOpen, bodyClose, beforeIndex, name);
    }

    static bool HasLocalDeclaration(string code, int bodyOpen, int bodyClose, int beforeIndex, string name)
    {
        int end = System.Math.Min(beforeIndex, bodyClose);
        if(end <= bodyOpen + 1)
            return false;
        int statementStart = bodyOpen + 1;
        for(int i = bodyOpen + 1; i < end; i++)
        {
            char c = code[i];
            if(c is '{' or '}')
            {
                statementStart = i + 1;
                continue;
            }
            if(c != ';')
                continue;
            if(TryReadLocalDeclaration(code[statementStart..i], allowForInitializer: true, out HlsxSourceFunctionParameter local) && string.Equals(local.Name, name, StringComparison.Ordinal))
                return true;
            statementStart = i + 1;
        }
        return false;
    }

    internal static bool TryReadLocalDeclaration(string text, bool allowForInitializer, out HlsxSourceFunctionParameter local)
    {
        local = default;
        string statement = text.Trim();
        if(statement.Length == 0 || statement.StartsWith("return ", StringComparison.Ordinal) || statement.StartsWith("if", StringComparison.Ordinal) || statement.StartsWith("while", StringComparison.Ordinal) || statement.StartsWith("switch", StringComparison.Ordinal) || statement.StartsWith("do", StringComparison.Ordinal) || statement.StartsWith("break", StringComparison.Ordinal) || statement.StartsWith("continue", StringComparison.Ordinal) || statement.StartsWith("discard", StringComparison.Ordinal))
            return false;
        if(statement.StartsWith("for", StringComparison.Ordinal))
        {
            if(!allowForInitializer)
                return false;
            int open = statement.IndexOf('(');
            if(open >= 0)
                statement = statement[(open + 1)..].TrimStart();
        }
        return HlsxSourceFunctionFacts.TryReadParameter(statement, out local);
    }
}
