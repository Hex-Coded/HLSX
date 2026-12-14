namespace Hlsx.Language.AutoParams;

public readonly record struct HlsxBackendSource(string Source, HlsxRuntimeMetricMask RequiredMetricMask, bool RequiresContinuousRendering, bool RequiresAudioRuntime = false)
{
    public Hlsx.Language.Text.HlsxTextPlan? TextPlan { get; init; }
    public HlsxSourceUsageIndex Usage { get; init; } = HlsxSourceUsageIndex.Empty;
}
