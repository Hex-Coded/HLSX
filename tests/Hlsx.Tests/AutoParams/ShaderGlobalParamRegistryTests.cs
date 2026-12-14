using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Language.Tests.AutoParams;

public sealed class ShaderGlobalParamRegistryTests
{
    [Theory]
    [InlineData("Metrics.Cpu.Usage", GlobalParamId.Cpu, "_cpu", HlsxRuntimeMetricMask.Cpu)]
    [InlineData("Metrics.Gpu.HeatAvailable", GlobalParamId.GpuHeatAvailable, "_gpuHeatAvailable", HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Gpu.Heat", GlobalParamId.GpuHeat, "_gpuHeat", HlsxRuntimeMetricMask.Gpu)]
    [InlineData("Metrics.Ram.Slots.InstalledSlotMask", GlobalParamId.RamInstalledSlotMask, "_ramInstalledSlotMask", HlsxRuntimeMetricMask.Ram)]
    [InlineData("Metrics.Ram.CommitUsage", GlobalParamId.RamCommit, "_ramCommit", HlsxRuntimeMetricMask.Ram)]
    [InlineData("Metrics.Cpu.Hogs.Count", GlobalParamId.CpuHogCount, "_cpuHogCount", HlsxRuntimeMetricMask.ProcessCpuHogs)]
    [InlineData("Metrics.Vram.Hogs.OtherUsage", GlobalParamId.VramHogOtherUsage, "_vramHogOtherUsage", HlsxRuntimeMetricMask.ProcessVramHogs)]
    public void Registry_MapsCanonicalScalarPaths(string path, GlobalParamId id, string storageName, HlsxRuntimeMetricMask mask)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec spec));
        Assert.Equal(id, spec.Id);
        Assert.Equal(storageName, spec.Name);
        Assert.Equal(path, spec.ShaderPath);
        Assert.Equal(mask, spec.RuntimeMetricMask);
        Assert.Equal(id, ShaderGlobalParamRegistry.ResolveShaderPath(path));
    }

    [Theory]
    [InlineData("Metrics.Cpu.Core0")]
    [InlineData("Metrics.Cpu.Hog0")]
    [InlineData("Metrics.Ram.Hog0")]
    [InlineData("Metrics.Gpu.Hog0")]
    [InlineData("Metrics.Vram.Hog0")]
    [InlineData("Metrics.Ram.Commit")]
    [InlineData("Metrics.Ram.InstalledSlotMask")]
    public void Registry_DoesNotRegisterRetiredAliases(string path)
    {
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out _));
        Assert.Equal(GlobalParamId.None, ShaderGlobalParamRegistry.ResolveShaderPath(path));
    }

    [Fact]
    public void Registry_StillResolvesStorageNamesSeparately()
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetStorageSpec("_cpu", out GlobalParamSpec cpu));
        Assert.True(ShaderGlobalParamRegistry.TryGetStorageSpec("_gpuHeat", out GlobalParamSpec heat));
        Assert.True(ShaderGlobalParamRegistry.TryGetStorageSpec("_ramInstalledSlotMask", out GlobalParamSpec mask));

        Assert.Equal("Metrics.Cpu.Usage", cpu.ShaderPath);
        Assert.Equal("Metrics.Gpu.Heat", heat.ShaderPath);
        Assert.Equal("Metrics.Ram.Slots.InstalledSlotMask", mask.ShaderPath);

        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec("_cpu", out _));
    }

    [Fact]
    public void Registry_ShaderAndStorageSurfaces_AreExplicitAndAligned()
    {
        Assert.Equal(ShaderGlobalParamRegistry.ShaderSpecs.Count, ShaderGlobalParamRegistry.ShaderPaths.Length);
        Assert.Equal(ShaderGlobalParamRegistry.StorageSpecs.Count, ShaderGlobalParamRegistry.StorageNames.Length);

        for(int i = 0; i < ShaderGlobalParamRegistry.ShaderSpecs.Count; i++)
            Assert.Equal(ShaderGlobalParamRegistry.ShaderSpecs[i].ShaderPath, ShaderGlobalParamRegistry.ShaderPaths[i]);

        for(int i = 0; i < ShaderGlobalParamRegistry.StorageSpecs.Count; i++)
            Assert.Equal(ShaderGlobalParamRegistry.StorageSpecs[i].Name, ShaderGlobalParamRegistry.StorageNames[i]);

        Assert.DoesNotContain(ShaderGlobalParamRegistry.ShaderSpecs, spec => spec.Id == GlobalParamId.AudioVisualGain);
        GlobalParamSpec runtimeOnly = Assert.Single(ShaderGlobalParamRegistry.StorageSpecs, spec => spec.Id == GlobalParamId.AudioVisualGain);
        Assert.Equal("", runtimeOnly.ShaderPath);
        Assert.Equal("_audioVisualGain", runtimeOnly.MemberName);
        Assert.Equal("float _audioVisualGain", runtimeOnly.Declaration);
    }

    [Fact]
    public void RuntimeMetricMaskOf_RejectsNonCanonicalCasing()
    {
        Assert.Equal(HlsxRuntimeMetricMask.None, ShaderGlobalParamRegistry.RuntimeMetricMaskOf("metrics.cpu.usage"));
        Assert.Equal(HlsxRuntimeMetricMask.None, ShaderGlobalParamRegistry.RuntimeMetricMaskOf("METRICS.GPU.HEAT"));
        Assert.Equal(HlsxRuntimeMetricMask.None, ShaderGlobalParamRegistry.RuntimeMetricMaskOf("Metrics.ram.Slots.InstalledSlotMask"));
    }

    [Fact]
    public void DynamicCollectionEntries_AreFunctionsNotScalarGlobals()
    {
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Cpu.Cores.Usage", out _));
        Assert.False(ShaderGlobalParamRegistry.TryGetShaderSpec("Metrics.Gpu.Hogs.Usage", out _));

        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet("Metrics.Cpu.Cores.Usage", out _));
        Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet("Metrics.Gpu.Hogs.Usage", out _));
    }
    [Theory]
    [InlineData("Metrics.Cpu.Available")]
    [InlineData("Metrics.Gpu.Available")]
    [InlineData("Metrics.Ram.Available")]
    [InlineData("Metrics.Vram.Available")]
    [InlineData("Metrics.Battery.Available")]
    [InlineData("Metrics.Battery.Charging")]
    [InlineData("Metrics.Net.Available")]
    public void DiscreteMetricState_IsPublishedAsUInt(string path)
    {
        Assert.True(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec spec));
        Assert.Equal("uint", spec.HlslType);
        Assert.Contains($"uint {spec.Name};", ShaderGlobalParamRegistry.GlobalCBufferHlsl);
    }
}
