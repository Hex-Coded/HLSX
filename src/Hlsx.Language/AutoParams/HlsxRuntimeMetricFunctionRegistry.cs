using System.Linq;
using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;

namespace Hlsx.Language.AutoParams;

[Flags]
public enum HlsxRuntimeMetricFunctionResource : byte
{
    None = 0,
    ProcessHogBuffer = 1 << 0
}

public sealed class HlsxRuntimeMetricFunctionSpec
{
    public string Path { get; }
    public string Name { get; }
    public string Signature { get; }
    public string ReturnType { get; }
    public IReadOnlyList<string> Parameters { get; }
    public string HelperName { get; }
    public string HelperHlsl { get; }
    public HlsxRuntimeMetricMask RuntimeMetricMask { get; }
    public IReadOnlyList<GlobalParamId> RequiredGlobalIds { get; }
    public HlsxRuntimeMetricFunctionResource RequiredResources { get; }
    public HlsxDocumentation Documentation { get; }

    public HlsxRuntimeMetricFunctionSpec(string path, string name, string signature, string returnType, IReadOnlyList<string> parameters, string helperName, string helperHlsl, HlsxRuntimeMetricMask runtimeMetricMask, IReadOnlyList<GlobalParamId> requiredGlobalIds, HlsxDocumentation documentation, HlsxRuntimeMetricFunctionResource requiredResources = HlsxRuntimeMetricFunctionResource.None)
    {
        Path = path ?? "";
        Name = name ?? "";
        Signature = signature ?? "";
        ReturnType = returnType ?? "";
        Parameters = HlsxCollectionSnapshot.Freeze(parameters);
        HelperName = helperName ?? "";
        HelperHlsl = helperHlsl ?? "";
        RuntimeMetricMask = runtimeMetricMask;
        RequiredGlobalIds = HlsxCollectionSnapshot.Freeze(requiredGlobalIds);
        Documentation = documentation ?? HlsxDocumentation.Empty;
        RequiredResources = requiredResources;
    }
}

public static class HlsxRuntimeMetricFunctionRegistry
{
    public static HlsxRuntimeMetricFunctionSpec CpuCoreUsage { get; } = new(
        "Metrics.Cpu.Cores.Usage",
        "Usage",
        "float Metrics.Cpu.Cores.Usage(uint index)",
        "float",
        new[] { "uint index" },
        "Hlsx_Cpu_Cores_Usage",
        $$"""
float Hlsx_Cpu_Cores_Usage(uint index)
{
    if(index >= _cpuVirtualCoreCount)
        return 0.0;
    return asfloat({{HlsxRuntimeHogLayout.BufferName}}[{{HlsxRuntimeHogLayout.CpuCoreOffset}}u + index].x);
}
""",
        HlsxRuntimeMetricMask.CpuCores,
        new[] { GlobalParamId.CpuVirtualCoreCount },
        new HlsxDocumentation("Returns normalized usage for a logical CPU by index.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1; returns 0 for an invalid index", example: "float usage = Metrics.Cpu.Cores.Usage(coreIndex);"),
        HlsxRuntimeMetricFunctionResource.ProcessHogBuffer);

    public static HlsxRuntimeMetricFunctionSpec RamSlotCapacityMegabytes { get; } = new(
        "Metrics.Ram.Slots.CapacityMegabytes",
        "CapacityMegabytes",
        "float Metrics.Ram.Slots.CapacityMegabytes(uint index)",
        "float",
        new[] { "uint index" },
        "Hlsx_Ram_Slots_CapacityMegabytes",
        $$"""
float Hlsx_Ram_Slots_CapacityMegabytes(uint index)
{
    if(index >= _ramSlotCount)
        return 0.0;
    return asfloat({{HlsxRuntimeHogLayout.BufferName}}[{{HlsxRuntimeHogLayout.RamSlotOffset}}u + index].x);
}
""",
        HlsxRuntimeMetricMask.Ram,
        new[] { GlobalParamId.RamSlotCount },
        new HlsxDocumentation("Returns installed capacity for a RAM slot in megabytes.", HlsxValueUnit.Megabytes, HlsxUpdateCadence.Stable, "0 or greater; returns 0 for an invalid or empty slot", example: "float mb = Metrics.Ram.Slots.CapacityMegabytes(slotIndex);"),
        HlsxRuntimeMetricFunctionResource.ProcessHogBuffer);

    public static HlsxRuntimeMetricFunctionSpec RamSlotCapacityGigabytes { get; } = new(
        "Metrics.Ram.Slots.CapacityGigabytes",
        "CapacityGigabytes",
        "float Metrics.Ram.Slots.CapacityGigabytes(uint index)",
        "float",
        new[] { "uint index" },
        "Hlsx_Ram_Slots_CapacityGigabytes",
        """
float Hlsx_Ram_Slots_CapacityGigabytes(uint index)
{
    return Hlsx_Ram_Slots_CapacityMegabytes(index) / 1024.0;
}
""",
        HlsxRuntimeMetricMask.Ram,
        new[] { GlobalParamId.RamSlotCount },
        new HlsxDocumentation("Returns installed capacity for a RAM slot in gigabytes.", HlsxValueUnit.Gigabytes, HlsxUpdateCadence.Stable, "0 or greater", example: "float gb = Metrics.Ram.Slots.CapacityGigabytes(slotIndex);"),
        HlsxRuntimeMetricFunctionResource.ProcessHogBuffer);

    public static HlsxRuntimeMetricFunctionSpec RamSlotIsPopulated { get; } = new(
        "Metrics.Ram.Slots.IsPopulated",
        "IsPopulated",
        "bool Metrics.Ram.Slots.IsPopulated(uint index)",
        "bool",
        new[] { "uint index" },
        "Hlsx_Ram_Slots_IsPopulated",
        $$"""
bool Hlsx_Ram_Slots_IsPopulated(uint index)
{
    if(index >= _ramSlotCount)
        return false;
    return {{HlsxRuntimeHogLayout.BufferName}}[{{HlsxRuntimeHogLayout.RamSlotOffset}}u + index].y != 0u;
}
""",
        HlsxRuntimeMetricMask.Ram,
        new[] { GlobalParamId.RamSlotCount },
        new HlsxDocumentation("Returns whether a RAM slot is populated.", HlsxValueUnit.Boolean, HlsxUpdateCadence.Stable, "true or false", example: "bool populated = Metrics.Ram.Slots.IsPopulated(slotIndex);"),
        HlsxRuntimeMetricFunctionResource.ProcessHogBuffer);

    static readonly HlsxRuntimeMetricFunctionSpec[] HogFunctions = BuildHogFunctions();

    public static IReadOnlyList<HlsxRuntimeMetricFunctionSpec> All { get; } = HlsxCollectionSnapshot.Freeze(new[] { CpuCoreUsage, RamSlotCapacityMegabytes, RamSlotCapacityGigabytes, RamSlotIsPopulated }.Concat(HogFunctions));

    public static string ProcessHogBufferHlsl { get; } = $$"""
StructuredBuffer<uint4> {{HlsxRuntimeHogLayout.BufferName}} : register(t{{HlsxRuntimeHogLayout.BufferTextureSlot}});

float Hlsx_ProcessHog_Usage(uint familyOffset, uint count, uint index)
{
    if(index >= count)
        return 0.0;
    return saturate(asfloat({{HlsxRuntimeHogLayout.BufferName}}[familyOffset + index].x));
}

float Hlsx_ProcessHog_Megabytes(uint familyOffset, uint count, uint index)
{
    if(index >= count)
        return 0.0;
    return max(0.0, asfloat({{HlsxRuntimeHogLayout.BufferName}}[familyOffset + index].y));
}

uint Hlsx_ProcessHog_Pid(uint familyOffset, uint count, uint index)
{
    return index < count ? {{HlsxRuntimeHogLayout.BufferName}}[familyOffset + index].z : 0u;
}

uint Hlsx_ProcessHog_Id(uint familyOffset, uint count, uint index)
{
    return index < count ? {{HlsxRuntimeHogLayout.BufferName}}[familyOffset + index].w : 0u;
}

int Hlsx_ProcessHog_IndexOfPid(uint familyOffset, uint count, uint pid)
{
    if(pid == 0u)
        return -1;
    [loop]
    for(uint index = 0u; index < count; index++)
        if({{HlsxRuntimeHogLayout.BufferName}}[familyOffset + index].z == pid)
            return int(index);
    return -1;
}

int Hlsx_ProcessHog_IndexOfId(uint familyOffset, uint count, uint id)
{
    if(id == 0u)
        return -1;
    [loop]
    for(uint index = 0u; index < count; index++)
        if({{HlsxRuntimeHogLayout.BufferName}}[familyOffset + index].w == id)
            return int(index);
    return -1;
}

float Hlsx_ProcessHog_UsageByPid(uint familyOffset, uint count, uint pid)
{
    int index = Hlsx_ProcessHog_IndexOfPid(familyOffset, count, pid);
    return index < 0 ? 0.0 : Hlsx_ProcessHog_Usage(familyOffset, count, uint(index));
}
""";

    public static bool TryGet(string path, out HlsxRuntimeMetricFunctionSpec spec)
    {
        if(!string.IsNullOrWhiteSpace(path))
        {
            for(int i = 0; i < All.Count; i++)
            {
                HlsxRuntimeMetricFunctionSpec candidate = All[i];
                if(string.Equals(candidate.Path, path, StringComparison.Ordinal))
                {
                    spec = candidate;
                    return true;
                }
            }
        }

        spec = null!;
        return false;
    }

    public static bool TryResolve(string qualifiedOrSimpleName, out HlsxRuntimeMetricFunctionSpec spec)
    {
        if(TryGet(qualifiedOrSimpleName, out spec))
            return true;

        if(string.IsNullOrWhiteSpace(qualifiedOrSimpleName))
        {
            spec = null!;
            return false;
        }

        HlsxRuntimeMetricFunctionSpec? match = null;

        for(int i = 0; i < All.Count; i++)
        {
            HlsxRuntimeMetricFunctionSpec candidate = All[i];

            if(!string.Equals(candidate.Name, qualifiedOrSimpleName, StringComparison.Ordinal))
                continue;

            if(match != null)
            {
                spec = null!;
                return false;
            }

            match = candidate;
        }

        if(match != null)
        {
            spec = match;
            return true;
        }

        spec = null!;
        return false;
    }

    static HlsxRuntimeMetricFunctionSpec[] BuildHogFunctions()
    {
        List<HlsxRuntimeMetricFunctionSpec> result = [];
        AddHogFamily(result, HlsxProcessHogFamily.Cpu, "Cpu", GlobalParamId.CpuHogCount);
        AddHogFamily(result, HlsxProcessHogFamily.Ram, "Ram", GlobalParamId.RamHogCount);
        AddHogFamily(result, HlsxProcessHogFamily.Gpu, "Gpu", GlobalParamId.GpuHogCount);
        AddHogFamily(result, HlsxProcessHogFamily.Vram, "Vram", GlobalParamId.VramHogCount);
        return result.ToArray();
    }

    static void AddHogFamily(List<HlsxRuntimeMetricFunctionSpec> result, HlsxProcessHogFamily family, string publicFamily, GlobalParamId countId)
    {
        string pathPrefix = $"Metrics.{publicFamily}.Hogs";
        string helperPrefix = $"Hlsx_{publicFamily}_Hogs";
        string countStorage = ShaderGlobalParamRegistry.StorageName(countId);
        int offset = HlsxRuntimeHogLayout.OffsetOf(family);
        HlsxRuntimeMetricMask mask = HlsxRuntimeHogLayout.MaskOf(family) | HlsxRuntimeMetricMask.ProcessHogBuffer;
        GlobalParamId[] required = [countId];
        HlsxRuntimeMetricFunctionResource resource = HlsxRuntimeMetricFunctionResource.ProcessHogBuffer;
        string indexFacts = $"Valid indices are 0 through {pathPrefix}.Count - 1. Invalid indices return zero.";

        Add("Usage", "float", "index", new HlsxDocumentation($"Returns normalized {publicFamily.ToUpperInvariant()} usage for a process-hog entry by sorted index.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1; returns 0 for an invalid index", facts: new[] { new HlsxDocumentationFact("Index", indexFacts, HlsxDocumentationTone.Info) }, example: $"float usage = {pathPrefix}.Usage(index);"));
        Add("Pid", "uint", "index", new HlsxDocumentation("Returns the operating-system process identifier for a process-hog entry by sorted index.", HlsxValueUnit.ProcessId, HlsxUpdateCadence.PerFrame, "positive PID; returns 0 for an invalid index", example: $"uint pid = {pathPrefix}.Pid(index);"));
        Add("Id", "uint", "index", new HlsxDocumentation("Returns the stable executable identity hash for a process-hog entry.", HlsxValueUnit.Identifier, HlsxUpdateCadence.PerFrame, "0 for invalid index", example: $"uint id = {pathPrefix}.Id(index);"));
        Add("IndexOfPid", "int", "pid", new HlsxDocumentation("Finds the current sorted process-hog index for a PID.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "0 through Count - 1; returns -1 when absent", facts: new[] { new HlsxDocumentationFact("Cost", $"Linear search across at most {HlsxRuntimeHogLayout.MaxHogsPerFamily} entries; avoid repeated per-pixel calls when direct indexing is possible.", HlsxDocumentationTone.Warning) }, example: $"int index = {pathPrefix}.IndexOfPid(pid);"));
        Add("UsageByPid", "float", "pid", new HlsxDocumentation("Returns current normalized process-hog usage for a PID.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 to 1; returns 0 when the PID is absent", facts: new[] { new HlsxDocumentationFact("Cost", $"Linear search across at most {HlsxRuntimeHogLayout.MaxHogsPerFamily} entries; cache or index directly in heavy fullscreen shaders.", HlsxDocumentationTone.Warning) }, example: $"float usage = {pathPrefix}.UsageByPid(pid);"));
        Add("IndexOfId", "int", "id", new HlsxDocumentation("Finds the current sorted process-hog index for a stable ID.", HlsxValueUnit.Index, HlsxUpdateCadence.PerFrame, "-1 when absent", example: $"int index = {pathPrefix}.IndexOfId(id);"));
        Add("UsageById", "float", "id", new HlsxDocumentation("Returns current normalized process-hog usage for a stable ID.", HlsxValueUnit.Normalized, HlsxUpdateCadence.PerFrame, "0 when absent", example: $"float usage = {pathPrefix}.UsageById(id);"), $$"""
    int index = Hlsx_ProcessHog_IndexOfId({{offset}}u, {{countStorage}}, id);
    return index < 0 ? 0.0 : Hlsx_ProcessHog_Usage({{offset}}u, {{countStorage}}, uint(index));
""");

        if(family == HlsxProcessHogFamily.Ram || family == HlsxProcessHogFamily.Vram)
        {
            Add("Megabytes", "float", "index", new HlsxDocumentation("Returns process memory usage in megabytes.", HlsxValueUnit.Megabytes, HlsxUpdateCadence.PerFrame, "0 or greater", example: $"float mb = {pathPrefix}.Megabytes(index);"));
            Add("Gigabytes", "float", "index", new HlsxDocumentation("Returns process memory usage in gigabytes.", HlsxValueUnit.Gigabytes, HlsxUpdateCadence.PerFrame, "0 or greater", example: $"float gb = {pathPrefix}.Gigabytes(index);"), $"    return Hlsx_ProcessHog_Megabytes({offset}u, {countStorage}, index) / 1024.0;");
        }

        void Add(string name, string returnType, string argumentName, HlsxDocumentation documentation, string? body = null)
        {
            string path = pathPrefix + "." + name;
            string helperName = helperPrefix + "_" + name;
            string parameter = "uint " + argumentName;
            body ??= $"    return Hlsx_ProcessHog_{name}({offset}u, {countStorage}, {argumentName});";
            string helperHlsl = $$"""
{{returnType}} {{helperName}}({{parameter}})
{
{{body}}
}
""";
            result.Add(new HlsxRuntimeMetricFunctionSpec(path, name, $"{returnType} {path}({parameter})", returnType, new[] { parameter }, helperName, helperHlsl, mask, required, documentation, resource));
        }
    }
}
