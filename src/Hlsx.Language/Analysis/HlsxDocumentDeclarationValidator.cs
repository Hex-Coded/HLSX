using Hlsx.Language.AutoParams;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

internal static class HlsxDocumentDeclarationValidator
{
    internal static void ValidateParameters(string hlsl, IReadOnlyList<ShaderParameter> parameters, HlsxSourceDeclarationIndex declarations, List<HlsxDiagnostic> diagnostics)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        for(int i = 0; i < parameters.Count; i++)
        {
            ShaderParameter parameter = parameters[i];
            if(parameter == null || string.IsNullOrWhiteSpace(parameter.Name))
                continue;
            if(ShaderGlobalParamRegistry.IsShaderPath(parameter.Name) || ShaderGlobalParamRegistry.TryGetStorageSpec(parameter.Name, out _))
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.ReservedBuiltinName, $"'{parameter.Name}' is a built-in global provided by the framework. Remove it from your cbuffer — it's already available; redeclaring it will fail to compile.", hlsl, declarations.FindParameterNameIndex(parameter.Name), parameter.Name.Length, parameter.Name));
            else if(ShaderDrawParamRegistry.IsStorageName(parameter.Name) || ShaderDrawParamRegistry.TryGetShaderSpec(parameter.Name, out _))
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.ReservedBuiltinName, $"'{parameter.Name}' is a built-in draw constant provided by the framework. Remove it from your cbuffer — it's already available; redeclaring it will fail to compile.", hlsl, declarations.FindParameterNameIndex(parameter.Name), parameter.Name.Length, parameter.Name));
            if(!seen.Add(parameter.Name))
                diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.DuplicateParameterName, $"Duplicate parameter name '{parameter.Name}' was found.", hlsl, declarations.FindParameterNameIndex(parameter.Name), parameter.Name.Length, parameter.Name));
        }
    }
    internal static void ValidateResources(string hlsl, IReadOnlyList<ShaderResourceDeclaration> resources, HlsxSourceDeclarationIndex declarations, List<HlsxDiagnostic> diagnostics)
    {
        HashSet<string> byName = new(StringComparer.Ordinal);
        HashSet<int> bySlot = [];
        for(int i = 0; i < resources.Count; i++)
        {
            ShaderResourceDeclaration resource = resources[i];
            if(resource == null)
                continue;
            if(!string.IsNullOrWhiteSpace(resource.Name) && !byName.Add(resource.Name))
                diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.DuplicateResourceName, $"Duplicate resource name '{resource.Name}' was found.", hlsl, declarations.FindResourceDeclarationIndex(resource.Name), resource.Name.Length, resource.Name));
            if(!bySlot.Add(resource.Slot))
            {
                string slotName = "t" + resource.Slot;
                diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.DuplicateResourceSlot, $"Duplicate texture slot t{resource.Slot} was found.", hlsl, declarations.FindTextureRegisterIndex(resource.Slot), slotName.Length, slotName));
            }
        }
    }
}
