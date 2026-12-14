using Hlsx.Language.Materials;
namespace Hlsx.Language.AutoParams;
public static class EngineParamSet
{
    public static IEnumerable<ShaderParameter> CreateImplicitParameters()
    {
        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.StorageSpecs)
            yield return Make(spec.Name, spec.HlslType, ShaderParamRole.Global);
        foreach(DrawParamSpec spec in ShaderDrawParamRegistry.StorageSpecs)
            yield return Make(spec.Name, spec.HlslType, ShaderParamRole.Draw);
    }
    public static IEnumerable<ShaderParameter> CreateReferencedImplicitParameters(string hlsl, IEnumerable<string> declaredNames) => CreateReferencedImplicitParameters(HlsxSourceUsageIndex.Build(hlsl), declaredNames);
    public static IEnumerable<ShaderParameter> CreateReferencedImplicitParameters(HlsxSourceUsageIndex? usage, IEnumerable<string> declaredNames)
    {
        if(usage == null || !usage.HasAnyReferences)
            yield break;
        HashSet<string> declared = new(declaredNames ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        foreach(GlobalParamSpec spec in ShaderGlobalParamRegistry.StorageSpecs)
        {
            if(!declared.Contains(spec.Name) && usage.ReferencesGlobal(spec.Id))
                yield return Make(spec.Name, spec.HlslType, ShaderParamRole.Global);
        }
        foreach(DrawParamSpec spec in ShaderDrawParamRegistry.StorageSpecs)
        {
            if(!declared.Contains(spec.Name) && usage.ReferencesDraw(spec.Id))
                yield return Make(spec.Name, spec.HlslType, ShaderParamRole.Draw);
        }
    }
    static ShaderParameter Make(string name, string type, ShaderParamRole role) => new() { Name = name, Type = type, IsAutomatic = true, Role = role };
}
