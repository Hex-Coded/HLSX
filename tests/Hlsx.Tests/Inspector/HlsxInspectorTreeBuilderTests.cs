using System.Linq;
using Hlsx.Language.Inspector;
using Hlsx.Language.Materials;
using Xunit;

namespace Hlsx.Language.Tests.Inspector;

public sealed class HlsxInspectorTreeBuilderTests
{
    [Fact]
    public void BuildFromSource_MixesResourcesAndParametersBySourceOrderInsideSameGroup()
    {
        string source = """
Texture2D mediaA : register(t0); // [Media("Layer A")] [Group(Media.Layer A)]
SamplerState samLinear : register(s0);

cbuffer Params : register(b0)
{
    float2 mediaAScale = float2(1.0, 1.0); // [Group(Media.Layer A)]
    float2 mediaAOffset = float2(0.0, 0.0); // [Group(Media.Layer A)]
    float2 mediaAScroll = float2(0.05, 0.00); // [Group(Media.Layer A)]
};
""";

        ShaderParameter[] parameters =
        {
            P("mediaAScale", "float2", "Media.Layer A"),
            P("mediaAOffset", "float2", "Media.Layer A"),
            P("mediaAScroll", "float2", "Media.Layer A")
        };

        ShaderResourceDeclaration[] resources =
        {
            R("mediaA", 0, "Layer A", "Media.Layer A")
        };

        HlsxInspectorTree tree = HlsxInspectorTreeBuilder.BuildFromSource(source, parameters, resources);

        HlsxInspectorNode layerA = FindGroup(tree.Root, "Media.Layer A");

        Assert.Equal(
            new[] { "mediaA", "mediaAScale", "mediaAOffset", "mediaAScroll" },
            layerA.Children.Select(child => child.Name).ToArray());
    }

    [Fact]
    public void BuildFromSource_RepeatedGroupKeepsLaterParameterInCorrectGroupOrder()
    {
        string source = """
Texture2D mediaA : register(t0); // [Media("Layer A")] [Group(Media.Layer A)]
Texture2D mediaB : register(t1); // [Media("Layer B")] [Group(Media.Layer B)]

cbuffer Params : register(b0)
{
    float2 mediaAScale = float2(1.0, 1.0); // [Group(Media.Layer A)]
    float2 mediaAOffset = float2(0.0, 0.0); // [Group(Media.Layer A)]

    float2 mediaBScale = float2(1.0, 1.0); // [Group(Media.Layer B)]
    float2 mediaBOffset = float2(0.0, 0.0); // [Group(Media.Layer B)]
    float2 mediaBScroll = float2(-0.035, 0.025); // [Group(Media.Layer B)]

    float2 mediaAScroll = float2(0.05, 0.00); // [Group(Media.Layer A)]
};
""";

        ShaderParameter[] parameters =
        {
            P("mediaAScale", "float2", "Media.Layer A"),
            P("mediaAOffset", "float2", "Media.Layer A"),
            P("mediaBScale", "float2", "Media.Layer B"),
            P("mediaBOffset", "float2", "Media.Layer B"),
            P("mediaBScroll", "float2", "Media.Layer B"),
            P("mediaAScroll", "float2", "Media.Layer A")
        };

        ShaderResourceDeclaration[] resources =
        {
            R("mediaA", 0, "Layer A", "Media.Layer A"),
            R("mediaB", 1, "Layer B", "Media.Layer B")
        };

        HlsxInspectorTree tree = HlsxInspectorTreeBuilder.BuildFromSource(source, parameters, resources);

        HlsxInspectorNode layerA = FindGroup(tree.Root, "Media.Layer A");
        HlsxInspectorNode layerB = FindGroup(tree.Root, "Media.Layer B");

        Assert.Equal(
            new[] { "mediaA", "mediaAScale", "mediaAOffset", "mediaAScroll" },
            layerA.Children.Select(child => child.Name).ToArray());

        Assert.Equal(
            new[] { "mediaB", "mediaBScale", "mediaBOffset", "mediaBScroll" },
            layerB.Children.Select(child => child.Name).ToArray());
    }

    [Fact]
    public void BuildFromSource_OrdersTopLevelGroupsByFirstSourceAppearance()
    {
        string source = """
Texture2D mediaA : register(t0); // [Group(Media.Layer A)]
Texture2D audioTex : register(t2); // [Group(Audio)]

cbuffer Params : register(b0)
{
    float split = 0.5; // [Group(Test)]
    float4 fallbackA = float4(1, 1, 1, 1); // [Group(Fallback)]
};
""";

        ShaderParameter[] parameters =
        {
            P("split", "float", "Test"),
            P("fallbackA", "float4", "Fallback")
        };

        ShaderResourceDeclaration[] resources =
        {
            R("mediaA", 0, "Layer A", "Media.Layer A"),
            R("audioTex", 2, "FFT Audio", "Audio")
        };

        HlsxInspectorTree tree = HlsxInspectorTreeBuilder.BuildFromSource(source, parameters, resources);

        Assert.Equal(
            new[] { "Media", "Audio", "Test", "Fallback" },
            tree.Root.Children.Select(child => child.Name).ToArray());
    }

    [Fact]
    public void BuildFromSource_HidesHiddenItemsByDefault()
    {
        string source = """
Texture2D mediaA : register(t0); // [Group(Media)]
cbuffer Params : register(b0)
{
    float visibleValue = 1.0; // [Group(Test)]
    float hiddenValue = 0.0; // [Hide] [Group(Test)]
};
""";

        ShaderParameter[] parameters =
        {
            P("visibleValue", "float", "Test"),
            new ShaderParameter
            {
                Name = "hiddenValue",
                Type = "float",
                Group = "Test",
                Value = 0f,
                Hidden = true
            }
        };

        ShaderResourceDeclaration[] resources =
        {
            R("mediaA", 0, "Layer A", "Media")
        };

        HlsxInspectorTree tree = HlsxInspectorTreeBuilder.BuildFromSource(source, parameters, resources);

        Assert.Equal(
            new[] { "mediaA", "visibleValue" },
            tree.FlattenItems().Select(item => item.Name).ToArray());
    }

    [Fact]
    public void BuildFromSource_CanIncludeHiddenItems()
    {
        string source = """
cbuffer Params : register(b0)
{
    float visibleValue = 1.0; // [Group(Test)]
    float hiddenValue = 0.0; // [Hide] [Group(Test)]
};
""";

        ShaderParameter[] parameters =
        {
            P("visibleValue", "float", "Test"),
            new ShaderParameter
            {
                Name = "hiddenValue",
                Type = "float",
                Group = "Test",
                Value = 0f,
                Hidden = true
            }
        };

        HlsxInspectorTree tree = HlsxInspectorTreeBuilder.BuildFromSource(
            source,
            parameters,
            null,
            new HlsxInspectorTreeBuildOptions
            {
                IncludeHidden = true
            });

        Assert.Equal(
            new[] { "visibleValue", "hiddenValue" },
            FindGroup(tree.Root, "Test").Children.Select(item => item.Name).ToArray());
    }

    [Fact]
    public void BuildFromSource_GroupsUngroupedItemsWhenMixedWithGroupedItems()
    {
        string source = """
cbuffer Params : register(b0)
{
    float ungroupedA = 0.0;
    float groupedA = 1.0; // [Group(Test)]
    float ungroupedB = 2.0;
};
""";

        ShaderParameter[] parameters =
        {
            P("ungroupedA", "float", ""),
            P("groupedA", "float", "Test"),
            P("ungroupedB", "float", "")
        };

        HlsxInspectorTree tree = HlsxInspectorTreeBuilder.BuildFromSource(source, parameters, null);

        HlsxInspectorNode ungrouped = FindGroup(tree.Root, "Ungrouped");

        Assert.Equal(
            new[] { "ungroupedA", "ungroupedB" },
            ungrouped.Children.Select(item => item.Name).ToArray());
    }

    static ShaderParameter P(string name, string type, string group)
    {
        return new ShaderParameter
        {
            Name = name,
            Type = type,
            Group = group,
            Value = 0f
        };
    }

    static ShaderResourceDeclaration R(string name, int slot, string displayName, string group)
    {
        return new ShaderResourceDeclaration
        {
            Name = name,
            Slot = slot,
            Kind = ShaderResourceKind.MediaFile,
            DisplayName = displayName,
            Group = group
        };
    }

    static HlsxInspectorNode FindGroup(HlsxInspectorNode root, string path)
    {
        string[] parts = path.Split('.');
        HlsxInspectorNode current = root;

        for(int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];

            current = current.Children.Single(child =>
                child.Kind == HlsxInspectorNodeKind.Group &&
                child.Name == part);
        }

        return current;
    }
}