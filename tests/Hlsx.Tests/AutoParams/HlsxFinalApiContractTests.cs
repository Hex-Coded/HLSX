using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxFinalApiContractTests
{
    [Fact]
    public void DynamicCollectionLayout_UsesSinglePrivateT126Buffer()
    {
        Assert.Equal(126, HlsxRuntimeHogLayout.BufferTextureSlot);
        Assert.Equal(16, HlsxRuntimeHogLayout.EntryByteWidth);
        Assert.Equal(128, HlsxRuntimeHogLayout.MaxHogsPerFamily);
        Assert.True(HlsxRuntimeHogLayout.CpuCoreOffset < HlsxRuntimeHogLayout.RamSlotOffset);
        Assert.True(HlsxRuntimeHogLayout.RamSlotOffset < HlsxRuntimeHogLayout.CpuHogOffset);
    }

    [Theory]
    [InlineData("Metrics.Cpu.Hogs.CumulativeUsage")]
    [InlineData("Metrics.Cpu.Hogs.IndexAtUsage")]
    [InlineData("Metrics.Ram.Hogs.CumulativeUsage")]
    [InlineData("Metrics.Vram.Hogs.IndexAtUsage")]
    public void RejectedCumulativeApi_IsNotRegistered(string path)
    {
        Assert.False(HlsxRuntimeMetricFunctionRegistry.TryGet(path, out _));
    }

    [Theory]
    [InlineData(HlsxProcessHogFamily.Cpu, GlobalParamId.CpuHogCount, false)]
    [InlineData(HlsxProcessHogFamily.Ram, GlobalParamId.RamHogCount, true)]
    [InlineData(HlsxProcessHogFamily.Gpu, GlobalParamId.GpuHogCount, false)]
    [InlineData(HlsxProcessHogFamily.Vram, GlobalParamId.VramHogCount, true)]
    public void ProcessHogFunctions_PreserveSignaturesResourcesAndHelperBodies(HlsxProcessHogFamily family, GlobalParamId countId, bool hasMemoryMeasurements)
    {
        string prefix = $"Metrics.{family}.Hogs.";
        string helperPrefix = $"Hlsx_{family}_Hogs_";
        string storage = ShaderGlobalParamRegistry.StorageName(countId);
        int offset = HlsxRuntimeHogLayout.OffsetOf(family);
        (string Name, string Result, string Argument)[] expected =
        [
            ("Usage", "float", "index"), ("Pid", "uint", "index"), ("Id", "uint", "index"),
            ("IndexOfPid", "int", "pid"), ("UsageByPid", "float", "pid"), ("IndexOfId", "int", "id"), ("UsageById", "float", "id")
        ];
        if(hasMemoryMeasurements)
            expected = [..expected, ("Megabytes", "float", "index"), ("Gigabytes", "float", "index")];

        HlsxRuntimeMetricFunctionSpec[] functions = HlsxRuntimeMetricFunctionRegistry.All.Where(spec => spec.Path.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        Assert.Equal(expected.Select(item => item.Name), functions.Select(spec => spec.Name));
        for(int i = 0; i < expected.Length; i++)
        {
            var item = expected[i];
            HlsxRuntimeMetricFunctionSpec spec = functions[i];
            Assert.Equal(prefix + item.Name, spec.Path);
            Assert.Equal(item.Result, spec.ReturnType);
            Assert.Equal("uint " + item.Argument, Assert.Single(spec.Parameters));
            Assert.Equal($"{item.Result} {prefix}{item.Name}(uint {item.Argument})", spec.Signature);
            Assert.Equal(helperPrefix + item.Name, spec.HelperName);
            Assert.Equal(countId, Assert.Single(spec.RequiredGlobalIds));
            Assert.Equal(HlsxRuntimeHogLayout.MaskOf(family) | HlsxRuntimeMetricMask.ProcessHogBuffer, spec.RuntimeMetricMask);
            Assert.Equal(HlsxRuntimeMetricFunctionResource.ProcessHogBuffer, spec.RequiredResources);
            string body = item.Name switch
            {
                "UsageById" => $"    int index = Hlsx_ProcessHog_IndexOfId({offset}u, {storage}, id);\n    return index < 0 ? 0.0 : Hlsx_ProcessHog_Usage({offset}u, {storage}, uint(index));",
                "Gigabytes" => $"    return Hlsx_ProcessHog_Megabytes({offset}u, {storage}, index) / 1024.0;",
                _ => $"    return Hlsx_ProcessHog_{item.Name}({offset}u, {storage}, {item.Argument});"
            };
            Assert.Equal($"{item.Result} {helperPrefix}{item.Name}(uint {item.Argument})\n{{\n{body}\n}}", spec.HelperHlsl.Replace("\r\n", "\n"));
            Assert.True(HlsxRuntimeMetricFunctionRegistry.TryGet(spec.Path, out HlsxRuntimeMetricFunctionSpec resolved));
            Assert.Same(spec, resolved);
        }
    }

    [Fact]
    public void TextFunctionResolution_PreservesFirstOverloadAndExactArity()
    {
        var functions = Hlsx.Language.Text.HlsxTextFunctionRegistry.All;
        foreach(var group in functions.GroupBy(spec => spec.Path))
        {
            Assert.True(Hlsx.Language.Text.HlsxTextFunctionRegistry.TryResolve(group.Key, out var first));
            Assert.Same(group.First(), first);
            foreach(var overload in group)
            {
                Assert.True(Hlsx.Language.Text.HlsxTextFunctionRegistry.TryResolve(group.Key, overload.Parameters.Count, out var exact));
                Assert.Same(overload, exact);
            }
            Assert.False(Hlsx.Language.Text.HlsxTextFunctionRegistry.TryResolve(group.Key, -1, out _));
        }
        Assert.False(Hlsx.Language.Text.HlsxTextFunctionRegistry.TryResolve("Text.mask", out _));
        Assert.False(Hlsx.Language.Text.HlsxTextFunctionRegistry.TryResolve("Mask", out _));
    }

}
