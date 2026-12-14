namespace Hlsx.Language.AutoParams;
internal static class HlsxBackendSourceTransform
{
    public static HlsxBackendSource ForFlatStorageBackend(string? source)
    {
        source ??= "";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        return ForFlatStorageBackend(source, usage);
    }
    public static HlsxBackendSource ForFlatStorageBackend(string? source, HlsxSourceUsageIndex? usage)
    {
        source ??= "";
        usage ??= HlsxSourceUsageIndex.Build(source);
        string audioRewritten = HlsxRuntimeAudioFunctionTransform.Rewrite(source, out bool usesAudioFunctions);
        bool requiresAudioRuntime = usage.RequiresAudioRuntime || usesAudioFunctions;
        HlsxRuntimeAudioFunctionTransform.ValidateRuntimeBindings(source, requiresAudioRuntime);
        string functionRewritten = HlsxRuntimeMetricFunctionTransform.Rewrite(audioRewritten, out _);
        string rewritten = HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(functionRewritten, usage);
        return new HlsxBackendSource(rewritten, usage.RuntimeMetrics, usage.RequiresContinuousRendering, requiresAudioRuntime) { Usage = usage };
    }
    public static HlsxBackendSource ForBackend(string? source, Func<GlobalParamSpec, string> replacementFactory)
    {
        source ??= "";
        if(replacementFactory == null)
            throw new ArgumentNullException(nameof(replacementFactory));
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        return ForBackend(source, replacementFactory, usage);
    }
    public static HlsxBackendSource ForBackend(string? source, Func<GlobalParamSpec, string> replacementFactory, HlsxSourceUsageIndex? usage)
    {
        source ??= "";
        if(replacementFactory == null)
            throw new ArgumentNullException(nameof(replacementFactory));
        usage ??= HlsxSourceUsageIndex.Build(source);
        string rewritten = HlsxGlobalPathRewriter.RewriteGlobals(source, replacementFactory, usage);
        return new HlsxBackendSource(rewritten, usage.RuntimeMetrics, usage.RequiresContinuousRendering, usage.RequiresAudioRuntime) { Usage = usage };
    }
}

