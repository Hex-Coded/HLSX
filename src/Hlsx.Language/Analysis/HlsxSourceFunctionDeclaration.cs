namespace Hlsx.Language.Analysis;

internal sealed class HlsxSourceFunctionDeclaration
{
    public HlsxSourceFunctionDeclaration(string name, string returnType, string genericClause, int parameterCount, IReadOnlyList<HlsxSourceFunctionParameter> parameters, int openParen, int closeParen, int bodyOpen, int bodyClose)
    {
        Name = name;
        ReturnType = returnType;
        GenericClause = genericClause;
        ParameterCount = parameterCount;
        Parameters = parameters;
        OpenParen = openParen;
        CloseParen = closeParen;
        BodyOpen = bodyOpen;
        BodyClose = bodyClose;
    }

    public string Name { get; }
    public string ReturnType { get; }
    public string GenericClause { get; }
    public int ParameterCount { get; }
    public IReadOnlyList<HlsxSourceFunctionParameter> Parameters { get; }
    public int OpenParen { get; }
    public int CloseParen { get; }
    public int BodyOpen { get; }
    public int BodyClose { get; }
}
