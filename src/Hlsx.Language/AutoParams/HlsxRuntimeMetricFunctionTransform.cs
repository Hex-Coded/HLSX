using System.Text;
using Hlsx.Language.ShaderLanguage;
namespace Hlsx.Language.AutoParams;
internal static class HlsxRuntimeMetricFunctionTransform
{
    public static bool SourceReferences(string? source, HlsxRuntimeMetricFunctionSpec spec)
    {
        if(string.IsNullOrWhiteSpace(source) || spec == null || !HlsxSourceFastPrefilter.ContainsPathRoot(source, "Metrics"))
            return false;
        return HlsxQualifiedFunctionTransform.Rewrite(source, HlsxRuntimeMetricFunctionRegistry.All, spec, static candidate => candidate.Path, static candidate => candidate.HelperName, replace: false, out _, out _);
    }

    internal static HashSet<HlsxRuntimeMetricFunctionSpec> FindReferencedFunctions(string? source)
    {
        if(!HlsxSourceFastPrefilter.ContainsPathRoot(source, "Metrics"))
            return [];

        _ = HlsxQualifiedFunctionTransform.Rewrite(source ?? "", HlsxRuntimeMetricFunctionRegistry.All, null, static spec => spec.Path, static spec => spec.HelperName, replace: false, out _, out HashSet<HlsxRuntimeMetricFunctionSpec> usedFunctions);
        return usedFunctions;
    }

    public static bool SourceReferencesCpuCoreUsage(string? source) => SourceReferences(source, HlsxRuntimeMetricFunctionRegistry.CpuCoreUsage);

    public static string Rewrite(string? source, out bool usesRuntimeMetricFunctions)
    {
        string input = source ?? "";
        if(input.Length == 0 || !HlsxSourceFastPrefilter.ContainsPathRoot(input, "Metrics"))
        {
            usesRuntimeMetricFunctions = false;
            return input;
        }

        _ = HlsxQualifiedFunctionTransform.Rewrite(input, HlsxRuntimeMetricFunctionRegistry.All, null, static spec => spec.Path, static spec => spec.HelperName, replace: true, out string rewritten, out HashSet<HlsxRuntimeMetricFunctionSpec> usedFunctions);
        usesRuntimeMetricFunctions = usedFunctions.Count > 0;

        if(!usesRuntimeMetricFunctions)
            return input;

        HlsxRuntimeMetricFunctionResource requiredResources = HlsxRuntimeMetricFunctionResource.None;
        foreach(HlsxRuntimeMetricFunctionSpec used in usedFunctions)
            requiredResources |= used.RequiredResources;

        if((requiredResources & HlsxRuntimeMetricFunctionResource.ProcessHogBuffer) != 0 && HlsxRegisterSyntax.ContainsDefaultSpaceRegister(input, 't', HlsxRuntimeHogLayout.BufferTextureSlot))
            throw new InvalidOperationException($"Dynamic Metrics collections reserve register(t{HlsxRuntimeHogLayout.BufferTextureSlot}); move the user-declared resource to another slot.");

        StringBuilder output = new(input.Length + 2048);

        if((requiredResources & HlsxRuntimeMetricFunctionResource.ProcessHogBuffer) != 0)
        {
            _ = output.AppendLine(HlsxRuntimeMetricFunctionRegistry.ProcessHogBufferHlsl.TrimEnd());
            _ = output.AppendLine();
        }

        for(int i = 0; i < HlsxRuntimeMetricFunctionRegistry.All.Count; i++)
        {
            HlsxRuntimeMetricFunctionSpec spec = HlsxRuntimeMetricFunctionRegistry.All[i];
            if(!usedFunctions.Contains(spec))
                continue;

            _ = output.AppendLine(spec.HelperHlsl.TrimEnd());
            _ = output.AppendLine();
        }

        _ = output.Append(rewritten);
        return output.ToString();
    }
}
