using Hlsx.Language.Collections;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
namespace Hlsx.Language.AutoParams;
public static class ShaderRuntimeParamRegistry
{
    static readonly string[] LegacyRuntimeOnlyNames =
    [
        C.AutoParam.BodyRectPx,
    ];

    static readonly string[] RuntimeOnlyNameList = BuildRuntimeOnlyNameList();
    public static string[] RuntimeOnlyNames => HlsxCollectionSnapshot.Clone(RuntimeOnlyNameList);
    static readonly HashSet<string> RuntimeOnlyNameLookup = new(RuntimeOnlyNames, StringComparer.Ordinal);
    public static bool IsRuntimeOnlyName(string name) => !string.IsNullOrWhiteSpace(name) && RuntimeOnlyNameLookup.Contains(name);
    public static bool IsKnownRuntimeName(string name) => HlsxEngineValuePaths.IsEngineValueNameOrPath(name) || IsRuntimeOnlyName(name);
    static string[] BuildRuntimeOnlyNameList()
    {
        List<string> result = [];
        HashSet<string> added = new(StringComparer.Ordinal);
        for(int i = 0; i < ShaderGlobalParamRegistry.StorageSpecs.Count; i++)
            Add(ShaderGlobalParamRegistry.StorageSpecs[i].Name);
        for(int i = 0; i < ShaderDrawParamRegistry.StorageSpecs.Count; i++)
            Add(ShaderDrawParamRegistry.StorageSpecs[i].Name);
        for(int i = 0; i < LegacyRuntimeOnlyNames.Length; i++)
            Add(LegacyRuntimeOnlyNames[i]);
        return result.ToArray();
        void Add(string name)
        {
            if(!string.IsNullOrWhiteSpace(name) && added.Add(name))
                result.Add(name);
        }
    }
}
