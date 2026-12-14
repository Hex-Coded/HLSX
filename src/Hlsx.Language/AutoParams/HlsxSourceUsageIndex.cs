using Hlsx.Language.ShaderLanguage;
namespace Hlsx.Language.AutoParams;
public sealed class HlsxSourceUsageIndex
{
    public static HlsxSourceUsageIndex Empty { get; } = new("", new HashSet<GlobalParamId>(), new HashSet<DrawParamId>(), HlsxRuntimeMetricMask.None, false, new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
    readonly HashSet<GlobalParamId> globalIds;
    readonly HashSet<DrawParamId> drawIds;
    readonly HashSet<string> audioFunctionPaths;
    readonly HashSet<string> runtimeMetricFunctionSignatures;
    readonly IReadOnlyCollection<GlobalParamId> referencedGlobalIds;
    readonly IReadOnlyCollection<DrawParamId> referencedDrawIds;
    readonly IReadOnlyCollection<string> referencedAudioFunctionPaths;
    readonly IReadOnlyCollection<string> referencedRuntimeMetricFunctionSignatures;
    public string UsageSource { get; }
    public HlsxRuntimeMetricMask RuntimeMetrics { get; }
    public IReadOnlyCollection<GlobalParamId> ReferencedGlobalIds => referencedGlobalIds;
    public IReadOnlyCollection<DrawParamId> ReferencedDrawIds => referencedDrawIds;
    public IReadOnlyCollection<string> ReferencedAudioFunctionPaths => referencedAudioFunctionPaths;
    public IReadOnlyCollection<string> ReferencedRuntimeMetricFunctionSignatures => referencedRuntimeMetricFunctionSignatures;
    public bool HasAnyReferences => globalIds.Count > 0 || drawIds.Count > 0;
    public bool RequiresAudioRuntime { get; }
    public bool RequiresContinuousRendering => RequiresAudioRuntime || RuntimeMetrics != HlsxRuntimeMetricMask.None || ReferencesGlobal(GlobalParamId.Time) || ReferencesGlobal(GlobalParamId.Dt) || ReferencesGlobal(GlobalParamId.Frame) || ReferencesGlobal(GlobalParamId.Fps) || ReferencesDateValue() || ReferencesLiveGlobalMouseValue() || ReferencesLiveDrawValue();
    HlsxSourceUsageIndex(string usageSource, HashSet<GlobalParamId> globalIds, HashSet<DrawParamId> drawIds, HlsxRuntimeMetricMask runtimeMetrics, bool requiresAudioRuntime, HashSet<string> audioFunctionPaths, HashSet<string> runtimeMetricFunctionSignatures)
    {
        UsageSource = usageSource ?? "";
        this.globalIds = globalIds;
        this.drawIds = drawIds;
        this.audioFunctionPaths = audioFunctionPaths;
        this.runtimeMetricFunctionSignatures = runtimeMetricFunctionSignatures;
        referencedGlobalIds = Array.AsReadOnly(globalIds.ToArray());
        referencedDrawIds = Array.AsReadOnly(drawIds.ToArray());
        referencedAudioFunctionPaths = Array.AsReadOnly(audioFunctionPaths.ToArray());
        referencedRuntimeMetricFunctionSignatures = Array.AsReadOnly(runtimeMetricFunctionSignatures.ToArray());
        RuntimeMetrics = runtimeMetrics;
        RequiresAudioRuntime = requiresAudioRuntime;
    }
    public bool ReferencesGlobal(GlobalParamId id) => globalIds.Contains(id);
    public bool ReferencesDraw(DrawParamId id) => drawIds.Contains(id);
    public static HlsxSourceUsageIndex Build(string? source)
    {
        if(string.IsNullOrWhiteSpace(source))
            return Empty;
        string usageSource = HlsxSourceUsageCleaner.RemoveNonUsageSource(source);
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(usageSource);
        string codeOnlySource = snapshot.CodeMask;
        Dictionary<string, bool> rootPresence = new(StringComparer.Ordinal);
        bool mayReferenceAudio = RootIsPresent(codeOnlySource, "Audio", rootPresence);
        bool mayReferenceMetrics = RootIsPresent(codeOnlySource, "Metrics", rootPresence);
        HashSet<GlobalParamId> globalIds = [];
        HashSet<DrawParamId> drawIds = [];
        HashSet<string> audioFunctionPaths = new(StringComparer.Ordinal);
        HashSet<string> runtimeMetricFunctionSignatures = new(StringComparer.Ordinal);
        HlsxRuntimeMetricMask runtimeMetrics = HlsxRuntimeMetricMask.None;
        bool requiresAudioRuntime = false;
        if(mayReferenceAudio)
        {
            audioFunctionPaths = HlsxRuntimeAudioFunctionTransform.FindReferencedPaths(usageSource);
            requiresAudioRuntime = audioFunctionPaths.Count > 0;
            if(requiresAudioRuntime)
            {
                runtimeMetrics |= HlsxRuntimeMetricMask.Audio;
                IReadOnlyList<GlobalParamId> requiredAudioGlobals = HlsxRuntimeAudioFunctionRegistry.RuntimeRequiredGlobalIds;
                for(int i = 0; i < requiredAudioGlobals.Count; i++)
                    _ = globalIds.Add(requiredAudioGlobals[i]);
            }
        }
        IReadOnlyList<GlobalParamSpec> globals = ShaderGlobalParamRegistry.ShaderSpecs;
        for(int i = 0; i < globals.Count; i++)
        {
            GlobalParamSpec spec = globals[i];
            if(string.IsNullOrWhiteSpace(spec.Name) || !ShouldInspectRegisteredPath(codeOnlySource, spec.ShaderPath, rootPresence))
                continue;
            if(!ReferencesAnyShaderPath(codeOnlySource, spec))
                continue;
            _ = globalIds.Add(spec.Id);
            runtimeMetrics |= spec.RuntimeMetricMask;
        }
        if(mayReferenceMetrics)
        {
            HashSet<HlsxRuntimeMetricFunctionSpec> metricFunctions = HlsxRuntimeMetricFunctionTransform.FindReferencedFunctions(usageSource);
            foreach(HlsxRuntimeMetricFunctionSpec function in metricFunctions)
            {
                _ = runtimeMetricFunctionSignatures.Add(function.Signature);
                runtimeMetrics |= function.RuntimeMetricMask;
                if((function.RequiredResources & HlsxRuntimeMetricFunctionResource.ProcessHogBuffer) != 0)
                    runtimeMetrics |= HlsxRuntimeMetricMask.ProcessHogBuffer;
                for(int requiredIndex = 0; requiredIndex < function.RequiredGlobalIds.Count; requiredIndex++)
                    _ = globalIds.Add(function.RequiredGlobalIds[requiredIndex]);
            }
        }
        IReadOnlyList<DrawParamSpec> draws = ShaderDrawParamRegistry.ShaderSpecs;
        for(int i = 0; i < draws.Count; i++)
        {
            DrawParamSpec spec = draws[i];
            if(string.IsNullOrWhiteSpace(spec.ShaderPath) || !ShouldInspectRegisteredPath(codeOnlySource, spec.ShaderPath, rootPresence))
                continue;
            if(HlsxGlobalPathRewriter.SourceReferencesRegisteredPathInCode(codeOnlySource, spec.ShaderPath, spec.HlslType))
                _ = drawIds.Add(spec.Id);
        }
        IReadOnlyList<DrawParamSpec> storageDraws = ShaderDrawParamRegistry.StorageSpecs;
        for(int i = 0; i < storageDraws.Count; i++)
        {
            DrawParamSpec spec = storageDraws[i];
            if(ShaderDrawParamRegistry.TryGetShaderSpec(spec.ShaderPath, out _))
                continue;
            if(HlsxGlobalPathRewriter.SourceReferencesRegisteredPathInCode(codeOnlySource, spec.Name, spec.HlslType))
                _ = drawIds.Add(spec.Id);
        }
        requiresAudioRuntime |= (runtimeMetrics & HlsxRuntimeMetricMask.Audio) != 0;
        return new HlsxSourceUsageIndex(usageSource, globalIds, drawIds, runtimeMetrics, requiresAudioRuntime, audioFunctionPaths, runtimeMetricFunctionSignatures);
    }
    bool ReferencesDateValue()
    {
        foreach(GlobalParamId id in globalIds)
            if(HlsxDateSnapshot.IsDateParam(id))
                return true;
        return false;
    }
    bool ReferencesLiveGlobalMouseValue()
    {
        return ReferencesGlobal(GlobalParamId.MouseHostPosition) || ReferencesGlobal(GlobalParamId.MouseHostUV) || ReferencesGlobal(GlobalParamId.MouseMonitorPosition) || ReferencesGlobal(GlobalParamId.MouseMonitorUV);
    }
    bool ReferencesLiveDrawValue()
    {
        foreach(DrawParamId id in drawIds)
            if(ShaderDrawParamRegistry.IsLive(id))
                return true;
        return false;
    }
    static bool ReferencesAnyShaderPath(string codeOnlySource, GlobalParamSpec spec)
    {
        if(string.IsNullOrWhiteSpace(spec.ShaderPath))
            return false;
        return HlsxGlobalPathRewriter.SourceReferencesRegisteredPathInCode(codeOnlySource, spec.ShaderPath, spec.HlslType);
    }
    static bool ShouldInspectRegisteredPath(string codeOnlySource, string path, Dictionary<string, bool> rootPresence)
    {
        if(string.IsNullOrWhiteSpace(path))
            return false;
        int dot = path.IndexOf('.');
        if(dot <= 0)
            return true;
        string root = path.Substring(0, dot);
        return RootIsPresent(codeOnlySource, root, rootPresence);
    }
    static bool RootIsPresent(string codeOnlySource, string root, Dictionary<string, bool> rootPresence)
    {
        if(rootPresence.TryGetValue(root, out bool present))
            return present;
        present = HlsxSourceFastPrefilter.ContainsPathRoot(codeOnlySource, root);
        rootPresence[root] = present;
        return present;
    }
}

