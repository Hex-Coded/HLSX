using System.Collections.Generic;

namespace Hlsx.Language.AutoParams;

internal static class HlsxRuntimeMetricMaskResolver
{
    /// <summary>
    /// Resolves the runtime metric mask referenced by shader source.
    /// Callers that already have an HlsxSourceUsageIndex should use its
    /// RuntimeMetrics property instead of rescanning.
    /// </summary>
    public static HlsxRuntimeMetricMask FromSource(string? source)
    {
        return HlsxSourceUsageIndex.Build(source).RuntimeMetrics;
    }

    /// <summary>
    /// Resolves one canonical global shader path.
    /// Internal storage names, relative metric paths, legacy aliases, and
    /// alternate display paths are intentionally not accepted.
    /// </summary>
    public static HlsxRuntimeMetricMask FromGlobalName(string? globalName)
    {
        if(string.IsNullOrWhiteSpace(globalName))
            return HlsxRuntimeMetricMask.None;

        return ShaderGlobalParamRegistry.TryGetShaderSpec(globalName.Trim(), out GlobalParamSpec spec)
            ? spec.RuntimeMetricMask
            : HlsxRuntimeMetricMask.None;
    }

    public static HlsxRuntimeMetricMask FromGlobalNames(IEnumerable<string>? globalNames)
    {
        if(globalNames == null)
            return HlsxRuntimeMetricMask.None;

        HlsxRuntimeMetricMask result = HlsxRuntimeMetricMask.None;

        foreach(string name in globalNames)
            result |= FromGlobalName(name);

        return result;
    }
}