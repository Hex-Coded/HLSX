using Hlsx.Language.Analysis;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

internal sealed class HlsxStandardLibraryStageFunction
{
    public HlsxStandardLibraryStageFunction(HlsxSourceFunctionDeclaration declaration, string namespaceName)
    {
        NamespaceName = namespaceName;
        Name = declaration.Name;
        QualifiedName = namespaceName.Length == 0 ? Name : namespaceName + "." + Name;
        ParameterCount = declaration.ParameterCount;
        Parameters = declaration.Parameters.Select(parameter => new HlsxSourceFunctionParameter(HlsxSourceFunctionFacts.NormalizeTypeText(parameter.Type), parameter.Name)).ToArray();
        BodyOpen = declaration.BodyOpen;
        BodyClose = declaration.BodyClose;
    }

    public string NamespaceName { get; }
    public string Name { get; }
    public string QualifiedName { get; }
    public int ParameterCount { get; }
    public IReadOnlyList<HlsxSourceFunctionParameter> Parameters { get; }
    public int BodyOpen { get; }
    public int BodyClose { get; }
    public List<HlsxStandardLibraryStageFunction> Callees { get; } = [];
    public HlsxShaderStageMask Stages { get; set; }
}
