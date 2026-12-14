using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;

namespace Hlsx.Language.Text;

public sealed class HlsxTextFunctionSpec
{
    internal HlsxTextFunctionSpec(string name, string returnType, HlsxDocumentation documentation, string[] parameters)
    {
        Name = name;
        ReturnType = returnType;
        Parameters = HlsxCollectionSnapshot.Freeze(parameters);
        Documentation = documentation;
    }

    public string Name { get; }
    public string Path => "Text." + Name;
    public string ReturnType { get; }
    public IReadOnlyList<string> Parameters { get; }
    public string Signature => ReturnType + " " + Path + "(" + string.Join(", ", Parameters) + ")";
    public HlsxDocumentation Documentation { get; }
}

