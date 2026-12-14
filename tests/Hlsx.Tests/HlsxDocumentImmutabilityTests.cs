using System.Reflection;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Binding;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxDocumentImmutabilityTests
{
    [Fact]
    public void SnapshotFactory_DetachesParameterStateAndNestedCollections()
    {
        ShaderParameter original = new()
        {
            Name = "amount",
            Type = "float2",
            Value = new float[] { 1f, 2f },
            EnumOptions = ["A", "B"],
            EnumOptionValues = [1, 2],
            VectorLabels = ["X", "Y"],
            HideIf = HideIfParser.Parse("mode == 1")
        };

        HlsxDocument document = HlsxDocumentSnapshotFactory.Create(
            "float4 main() : SV_TARGET { return 0; }",
            [original],
            [],
            [],
            [],
            HlsxParameterRestoreHints.Empty,
            HlsxSourceUsageIndex.Empty);

        original.Name = "changed";
        ((float[])original.Value)[0] = 99f;
        original.EnumOptions![0] = "Changed";
        original.EnumOptionValues![0] = 99;
        original.VectorLabels![0] = "Changed";

        if(original.HideIf is HideIfCompare compare)
            compare.Operator = "!=";

        HlsxParameterSnapshot snapshot = Assert.Single(document.Parameters);

        Assert.Equal("amount", snapshot.Name);
        Assert.Equal(new float[] { 1f, 2f }, Assert.IsType<float[]>(snapshot.Value));
        Assert.Equal("A", snapshot.EnumOptions![0]);
        Assert.Equal(1, snapshot.EnumOptionValues![0]);
        Assert.Equal("X", snapshot.VectorLabels![0]);
        Assert.True(snapshot.HideIf!.Evaluate(name => name == "mode" ? 1f : null));
    }

    [Fact]
    public void SnapshotValue_ReturnsDetachedArrayEveryTime()
    {
        ShaderParameter original = new() { Name = "value", Type = "float2", Value = new float[] { 3f, 4f } };
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze("", _ => [original]);
        HlsxParameterSnapshot snapshot = Assert.Single(document.Parameters);

        float[] first = Assert.IsType<float[]>(snapshot.Value);
        first[0] = 100f;
        float[] second = Assert.IsType<float[]>(snapshot.Value);

        Assert.Equal(3f, second[0]);
        Assert.NotSame(first, second);
    }

    [Fact]
    public void MutableParameterCopy_IsDetachedFromDocumentAndBinding()
    {
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze("", _ =>
        [
            new ShaderParameter { Name = "amount", Type = "float", Value = 0.5f }
        ]);

        List<ShaderParameter> mutable = document.CreateMutableParameters();
        mutable[0].Name = "changed";
        mutable[0].Value = 99f;

        HlsxParameterSnapshot snapshot = Assert.Single(document.Parameters);
        Assert.Equal("amount", snapshot.Name);
        Assert.Equal(0.5f, snapshot.Value);

        Assert.True(document.Bindings.TryGetParameterByHlsxName("amount", out HlsxParameterBinding binding));
        Assert.Same(snapshot, binding.Parameter);
        Assert.False(document.Bindings.TryGetParameterByHlsxName("changed", out _));
    }

    [Fact]
    public void ResourceSnapshotAndMutableCopy_AreDetached()
    {
        const string source = "Texture2D media : register(t0); // [Media(\"Media\")] [HideIf(mode == 1)]";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        HlsxResourceSnapshot snapshot = Assert.Single(document.Resources);

        ShaderResourceDeclaration mutable = snapshot.CreateMutableCopy();
        mutable.Name = "changed";
        mutable.DefaultAssetPath = "changed";
        mutable.HideIf = null;

        Assert.Equal("media", snapshot.Name);
        Assert.NotNull(snapshot.HideIf);
        Assert.True(document.Bindings.TryGetResourceByHlsxName("media", out HlsxResourceBinding binding));
        Assert.Same(snapshot, binding.Resource);
    }

    [Fact]
    public void DocumentCollections_AreReadOnly()
    {
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze("", _ =>
        [
            new ShaderParameter { Name = "amount", Type = "float", Value = 0.5f }
        ]);

        IList<HlsxParameterSnapshot> parameters = Assert.IsAssignableFrom<IList<HlsxParameterSnapshot>>(document.Parameters);

        Assert.Throws<NotSupportedException>(() => parameters[0] = parameters[0]);
    }

    [Fact]
    public void DocumentFeaturesAndDiagnostics_HaveNoPublicSetters()
    {
        AssertNoPublicSetters(typeof(HlsxDocumentFeatures));
        AssertNoPublicSetters(typeof(HlsxDiagnostic));
        AssertNoPublicSetters(typeof(HlsxParameterSnapshot));
        AssertNoPublicSetters(typeof(HlsxResourceSnapshot));
        AssertNoPublicSetters(typeof(HlsxParameterBinding));
        AssertNoPublicSetters(typeof(HlsxResourceBinding));
    }

    [Fact]
    public void DocumentConstructor_IsNotPublic()
    {
        ConstructorInfo[] constructors = typeof(HlsxDocument).GetConstructors(BindingFlags.Public | BindingFlags.Instance);

        Assert.Empty(constructors);
    }

    [Fact]
    public void HideIfExpression_DoesNotExposeMutableRoot()
    {
        PropertyInfo[] properties = typeof(HlsxHideIfExpression).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        Assert.DoesNotContain(properties, property => typeof(HideIfNode).IsAssignableFrom(property.PropertyType));
    }

    static void AssertNoPublicSetters(Type type)
    {
        Assert.DoesNotContain(type.GetProperties(BindingFlags.Public | BindingFlags.Instance), property => property.SetMethod?.IsPublic == true);
    }
}