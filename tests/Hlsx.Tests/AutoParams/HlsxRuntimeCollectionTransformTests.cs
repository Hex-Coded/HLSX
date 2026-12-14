using Hlsx.Language.AutoParams;
using Xunit;

namespace Hlsx.Tests.AutoParams;

public sealed class HlsxRuntimeCollectionTransformTests
{
    [Fact]
    public void Rewrite_InjectsOneGenericBufferForAllCollectionFamilies()
    {
        const string source = """
float core = Metrics.Cpu.Cores.Usage(0u);
float slot = Metrics.Ram.Slots.CapacityGigabytes(0u);
float usage = Metrics.Gpu.Hogs.UsageByPid(42u);
uint stableId = Metrics.Vram.Hogs.Id(0u);
""";

        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.Equal(1, Count(result.Source, "StructuredBuffer<uint4> Hlsx_RuntimeCollections"));
        Assert.Equal(1, Count(result.Source, "register(t126)"));
        Assert.Contains("Hlsx_Cpu_Cores_Usage(0u)", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Ram_Slots_CapacityGigabytes(0u)", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Gpu_Hogs_UsageByPid(42u)", result.Source, StringComparison.Ordinal);
        Assert.Contains("Hlsx_Vram_Hogs_Id(0u)", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Metrics.Cpu.Cores.Usage", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Metrics.Ram.Slots.CapacityGigabytes", result.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void UsageByPid_InjectsItsSharedDefinition()
    {
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend("float usage = Metrics.Cpu.Hogs.UsageByPid(pid);");

        Assert.Contains("float Hlsx_ProcessHog_UsageByPid(uint familyOffset, uint count, uint pid)", result.Source, StringComparison.Ordinal);
        Assert.Contains("int index = Hlsx_ProcessHog_IndexOfPid(familyOffset, count, pid);", result.Source, StringComparison.Ordinal);
        Assert.Contains("return index < 0 ? 0.0 : Hlsx_ProcessHog_Usage(familyOffset, count, uint(index));", result.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ScalarRamUsage_DoesNotInjectT126()
    {
        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend("float usage = Metrics.Ram.Usage;");

        Assert.DoesNotContain("register(t126)", result.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Hlsx_RuntimeCollections", result.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void CommentsAndStrings_DoNotTriggerCollectionInjection()
    {
        const string source = """
// Metrics.Cpu.Hogs.Usage(0u)
const char* text = "Metrics.Ram.Slots.IsPopulated(0u)";
float value = 1.0;
""";

        HlsxBackendSource result = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.DoesNotContain("register(t126)", result.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void UserT126_IsRejectedOnlyWhenDynamicCollectionIsRequired()
    {
        Assert.Throws<InvalidOperationException>(() => HlsxBackendSourceTransform.ForFlatStorageBackend("Texture2D userTex : register(t126); float x = Metrics.Gpu.Hogs.Usage(0u);"));

        HlsxBackendSource scalarOnly = HlsxBackendSourceTransform.ForFlatStorageBackend("Texture2D userTex : register(t126); float x = Metrics.Gpu.Usage;");
        Assert.Contains("register(t126)", scalarOnly.Source, StringComparison.Ordinal);
    }

    static int Count(string source, string value)
    {
        int count = 0;
        int index = 0;

        while((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
