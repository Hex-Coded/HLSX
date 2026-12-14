using Hlsx.Language.AutoParams;
using Hlsx.Language.Documentation;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Hlsx.Language.StandardLibrary.AA;
using Hlsx.Language.StandardLibrary.Blend;
using Hlsx.Language.StandardLibrary.Color;
using Hlsx.Language.StandardLibrary.Ease;
using Hlsx.Language.StandardLibrary.Math;
using Hlsx.Language.StandardLibrary.Noise;
using Hlsx.Language.StandardLibrary.Rand;
using Hlsx.Language.StandardLibrary.Shapes;
using Hlsx.Language.StandardLibrary.Shapes3D;
using Hlsx.Language.StandardLibrary.Math3D;
using Hlsx.Language.StandardLibrary.UV;
using Hlsx.Language.StandardLibrary.Wave;
using Xunit;

namespace Hlsx.Tests.Api;

public sealed class HlsxPublicMetadataImmutabilityTests
{
    [Fact]
    public void EngineRegistryArraySurfaces_ReturnDetachedCopies()
    {
        AssertDetachedArray(ShaderGlobalParamRegistry.StorageNames, () => ShaderGlobalParamRegistry.StorageNames);
        AssertDetachedArray(ShaderGlobalParamRegistry.ShaderPaths, () => ShaderGlobalParamRegistry.ShaderPaths);
        AssertDetachedArray(ShaderDrawParamRegistry.StorageNames, () => ShaderDrawParamRegistry.StorageNames);
        AssertDetachedArray(ShaderDrawParamRegistry.ShaderPaths, () => ShaderDrawParamRegistry.ShaderPaths);
        AssertDetachedArray(ShaderRuntimeParamRegistry.RuntimeOnlyNames, () => ShaderRuntimeParamRegistry.RuntimeOnlyNames);
        AssertDetachedArray(HlsxConventions.AutoParam.RuntimeOnlyNames, () => HlsxConventions.AutoParam.RuntimeOnlyNames);
    }

    [Fact]
    public void EngineRegistryAndUsageCollections_AreReadOnlySnapshots()
    {
        AssertReadOnlyList(ShaderGlobalParamRegistry.StorageSpecs);
        AssertReadOnlyList(ShaderGlobalParamRegistry.ShaderSpecs);
        AssertReadOnlyList(ShaderGlobalParamRegistry.Metrics);
        AssertReadOnlyList(ShaderGlobalParamRegistry.Audio);
        AssertReadOnlyList(ShaderDrawParamRegistry.StorageSpecs);
        AssertReadOnlyList(ShaderDrawParamRegistry.ShaderSpecs);
        AssertReadOnlyList(HlsxEngineValuePaths.ScalarSwizzleSuffixes);
        AssertReadOnlyList(ShaderGlobalParamRegistry.Layout.PlacedFields);
        AssertReadOnlyList(ShaderDrawParamRegistry.Layout.PlacedFields);

        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build("float value = Time + Widget.TimeHovered;");
        AssertReadOnlyCollection(usage.ReferencedGlobalIds);
        AssertReadOnlyCollection(usage.ReferencedDrawIds);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.True(usage.ReferencesDraw(DrawParamId.TimeHovered));
    }

    [Fact]
    public void RuntimeFunctionSpecs_DetachCallerOwnedCollections()
    {
        string[] parameters = ["uint index"];
        GlobalParamId[] requiredGlobalIds = [GlobalParamId.CpuVirtualCoreCount];

        HlsxRuntimeMetricFunctionSpec metricSpec = new(
            "Metrics.Test.Value",
            "Value",
            "float Metrics.Test.Value(uint index)",
            "float",
            parameters,
            "Hlsx_Test_Value",
            "",
            HlsxRuntimeMetricMask.Cpu,
            requiredGlobalIds,
            HlsxDocumentation.Empty);

        parameters[0] = "corrupted";
        requiredGlobalIds[0] = GlobalParamId.None;

        Assert.Equal("uint index", Assert.Single(metricSpec.Parameters));
        Assert.Equal(GlobalParamId.CpuVirtualCoreCount, Assert.Single(metricSpec.RequiredGlobalIds));
        AssertReadOnlyList(metricSpec.Parameters);
        AssertReadOnlyList(metricSpec.RequiredGlobalIds);

        string[] audioParameters = ["float t"];
        HlsxRuntimeAudioFunctionSpec audioSpec = new(
            "Audio.Test",
            "Test",
            "float Audio.Test(float t)",
            "float",
            audioParameters,
            "Hlsx_Audio_Test",
            HlsxDocumentation.Empty);

        audioParameters[0] = "corrupted";

        Assert.Equal("float t", Assert.Single(audioSpec.Parameters));
        AssertReadOnlyList(audioSpec.Parameters);
        AssertReadOnlyList(HlsxRuntimeMetricFunctionRegistry.All);
        AssertReadOnlyList(HlsxRuntimeAudioFunctionRegistry.All);
        AssertReadOnlyList(HlsxRuntimeAudioFunctionRegistry.RuntimeRequiredGlobalIds);
    }

    [Fact]
    public void StandardLibraryCatalogAndSymbols_AreReadOnlySnapshots()
    {
        IReadOnlyList<HlsxStandardLibrarySymbol>[] libraryLists =
        [
            HlsxMathLibrary.Symbols,
            HlsxEaseLibrary.Symbols,
            HlsxWaveLibrary.Symbols,
            HlsxUvLibrary.Symbols,
            HlsxBlendLibrary.Symbols,
            HlsxColorLibrary.Symbols,
            Hlsx.Language.StandardLibrary.Lighting.HlsxLightingLibrary.Symbols,
            HlsxRandLibrary.Symbols,
            HlsxNoiseLibrary.Symbols,
            HlsxShapesLibrary.Symbols,
            HlsxShapes3DLibrary.Symbols,
            HlsxMath3DLibrary.Symbols,
            HlsxAaLibrary.Symbols,
            Hlsx.Language.StandardLibrary.Normal.HlsxNormalLibrary.Symbols
        ];

        for(int i = 0; i < libraryLists.Length; i++)
            AssertReadOnlyList(libraryLists[i]);

        AssertReadOnlyList(HlsxStandardLibraryRegistry.All);
        AssertReadOnlyCollection(HlsxStandardLibraryRegistry.KnownNamespaces);

        IDictionary<string, HlsxStandardLibrarySymbol> byPath =
            Assert.IsAssignableFrom<IDictionary<string, HlsxStandardLibrarySymbol>>(HlsxStandardLibraryRegistry.ByPath);

        Assert.Throws<NotSupportedException>(() =>
            byPath.Add("Test.ShouldNotRegister", HlsxStandardLibraryRegistry.All[0]));
        Assert.False(HlsxStandardLibraryRegistry.ByPath.ContainsKey("Test.ShouldNotRegister"));

        string[] signatures = ["float Test.Value(float value)"];
        string[] dependencies = ["Math.Pi"];
        HlsxStandardLibrarySymbol symbol = new(
            "Test",
            "Value",
            HlsxStandardLibrarySymbolKind.Function,
            signatures,
            HlsxDocumentation.Empty,
            "float _Test_Value(float value) { return value; }",
            dependencies);

        signatures[0] = "corrupted";
        dependencies[0] = "corrupted";

        Assert.Equal("float Test.Value(float value)", Assert.Single(symbol.Signatures));
        Assert.Equal("Math.Pi", Assert.Single(symbol.Dependencies));
        AssertReadOnlyList(symbol.Signatures);

        string[] returnedDependencies = symbol.Dependencies;
        returnedDependencies[0] = "corrupted again";
        Assert.Equal("Math.Pi", Assert.Single(symbol.Dependencies));
    }

    [Fact]
    public void DocumentationMetadata_DetachesAndFreezesNestedCollections()
    {
        List<HlsxDocumentationCase> cases =
        [
            new("0", "Disabled")
        ];
        HlsxDocumentationQuirk quirk = new("Sentinel", cases);

        List<HlsxDocumentationFact> facts =
        [
            new("Unit", "Pixels")
        ];
        List<HlsxDocumentationQuirk> quirks = [quirk];

        HlsxDocumentation documentation = new(
            "Summary",
            facts: facts,
            quirks: quirks);

        cases[0] = new HlsxDocumentationCase("1", "Corrupted");
        facts[0] = new HlsxDocumentationFact("Unit", "Corrupted");
        quirks.Clear();

        Assert.Equal("0", Assert.Single(quirk.Cases).Value);
        Assert.Equal("Pixels", Assert.Single(documentation.Facts).Value);
        Assert.Same(quirk, Assert.Single(documentation.Quirks));
        AssertReadOnlyList(quirk.Cases);
        AssertReadOnlyList(documentation.Facts);
        AssertReadOnlyList(documentation.Quirks);
    }

    static void AssertDetachedArray<T>(T[] first, Func<T[]> getCurrent)
    {
        Assert.NotEmpty(first);
        T original = first[0];
        first[0] = default!;

        T[] second = getCurrent();

        Assert.NotSame(first, second);
        Assert.Equal(original, second[0]);
    }

    static void AssertReadOnlyList<T>(IReadOnlyList<T> values)
    {
        Assert.NotEmpty(values);
        ICollection<T> collection = Assert.IsAssignableFrom<ICollection<T>>(values);
        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection.Add(values[0]));
    }

    static void AssertReadOnlyCollection<T>(IReadOnlyCollection<T> values)
    {
        Assert.NotEmpty(values);
        ICollection<T> collection = Assert.IsAssignableFrom<ICollection<T>>(values);
        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection.Add(values.First()));
    }
}
