using System.Linq;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Tests;

// Golden tests for ShaderParameterGroupTreeBuilder, written against the
// original standalone implementation and required to keep passing after the
// builder became a projection of the canonical HlsxInspectorTree.
public class ShaderParameterGroupTreeGoldenTests
{
    static ShaderParameter P(string name, string group = "", bool hidden = false) => new()
    {
        Name = name,
        Type = "float",
        Group = group,
        Value = 0f,
        Hidden = hidden
    };

    [Fact]
    public void Build_PreservesInputOrder_ForGroupsUngroupedAndGroupedLists()
    {
        ShaderParameter u1 = P("u1"), gA1 = P("gA1", "A"), u2 = P("u2"), gB1 = P("gB1", "B"), gA2 = P("gA2", "A");
        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(new[] { u1, gA1, u2, gB1, gA2 });

        Assert.Equal(new[] { "u1", "u2" }, tree.Ungrouped.Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "A", "B" }, tree.Root.ChildrenInOrder.Select(n => n.Name).ToArray());
        Assert.Equal(new[] { "gA1", "gA2" }, tree.Root.ChildrenInOrder[0].Parameters.Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "gB1" }, tree.Root.ChildrenInOrder[1].Parameters.Select(p => p.Name).ToArray());
        // Grouped keeps overall input order across groups.
        Assert.Equal(new[] { "gA1", "gB1", "gA2" }, tree.Grouped.Select(p => p.Name).ToArray());
        Assert.True(tree.HasAnyGroups);
    }

    [Fact]
    public void Build_NestedPaths_CreateChain_WithPathAndZIndex()
    {
        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(new[] { P("x", "Media.Layer A") });

        ShaderParameterGroupNode media = Assert.Single(tree.Root.ChildrenInOrder);
        Assert.Equal("Media", media.Name);
        Assert.Equal("Media", media.Path);
        Assert.Equal(1, media.zIndex);
        Assert.Empty(media.Parameters);

        ShaderParameterGroupNode layerA = Assert.Single(media.ChildrenInOrder);
        Assert.Equal("Layer A", layerA.Name);
        Assert.Equal("Media.Layer A", layerA.Path);
        Assert.Equal(2, layerA.zIndex);
        Assert.Equal(new[] { "x" }, layerA.Parameters.Select(p => p.Name).ToArray());
    }

    [Fact]
    public void Build_GroupNames_MergeCaseInsensitively_KeepingFirstSpelling()
    {
        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(new[] { P("a", "audio"), P("b", "Audio") });

        ShaderParameterGroupNode group = Assert.Single(tree.Root.ChildrenInOrder);
        Assert.Equal("audio", group.Name);
        Assert.Equal(new[] { "a", "b" }, group.Parameters.Select(p => p.Name).ToArray());
    }

    [Fact]
    public void Build_NormalizesSloppyGroupPaths()
    {
        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(new[]
        {
            P("a", " Media . Layer A "),
            P("b", "Media.Layer A"),
            P("c", "..Solo..")
        });

        Assert.Equal(new[] { "Media", "Solo" }, tree.Root.ChildrenInOrder.Select(n => n.Name).ToArray());
        ShaderParameterGroupNode layerA = Assert.Single(tree.Root.ChildrenInOrder[0].ChildrenInOrder);
        Assert.Equal(new[] { "a", "b" }, layerA.Parameters.Select(p => p.Name).ToArray());
        Assert.Equal(new[] { "c" }, tree.Root.ChildrenInOrder[1].Parameters.Select(p => p.Name).ToArray());
    }

    [Fact]
    public void Build_Delegates_ControlInclusionAndGrouping()
    {
        ShaderParameter visible = P("visible", "Original"), hidden = P("hidden", "Original", hidden: true);
        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(
            new[] { visible, hidden },
            getGroupPath: p => "Custom." + p.Name,
            shouldInclude: p => !p.Hidden);

        ShaderParameterGroupNode custom = Assert.Single(tree.Root.ChildrenInOrder);
        Assert.Equal("Custom", custom.Name);
        ShaderParameterGroupNode leaf = Assert.Single(custom.ChildrenInOrder);
        Assert.Equal("visible", leaf.Name);
        Assert.Equal(new[] { "visible" }, tree.Grouped.Select(p => p.Name).ToArray());
        Assert.DoesNotContain(tree.Grouped, p => p.Name == "hidden");
    }

    [Fact]
    public void Build_WithoutFilters_IncludesHiddenAndAutomaticParameters()
    {
        // Unlike the inspector tree's default policy, the parameter group tree
        // applies no built-in filtering: what you pass is what gets grouped.
        ShaderParameter hidden = P("hidden", "G", hidden: true);
        ShaderParameter auto = new() { Name = "auto", Type = "float", Group = "G", IsAutomatic = true };
        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(new[] { hidden, auto });

        Assert.Equal(
            new[] { "hidden", "auto" },
            Assert.Single(tree.Root.ChildrenInOrder).Parameters.Select(p => p.Name).ToArray());
    }

    [Fact]
    public void Build_NullOrEmptyInput_YieldsEmptyTree()
    {
        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(null);
        Assert.Empty(tree.Ungrouped);
        Assert.Empty(tree.Grouped);
        Assert.False(tree.HasAnyGroups);
        Assert.Equal(0, tree.Root.zIndex);
    }
}

// Post-merge additions: the projection API itself.
public class ShaderParameterGroupTreeProjectionTests
{
    [Fact]
    public void FromInspectorTree_ProjectsSourceOrderedTree_IgnoringResources()
    {
        string source = "Texture2D tex : register(t0); // [Group(Media)]\n" +
            "cbuffer P : register(b0) { float b = 1.0; /* Media */ float a = 0.0; }";
        var texture = new Hlsx.Language.Materials.ShaderResourceDeclaration
        {
            Name = "tex",
            Slot = 0,
            Kind = ShaderResourceKind.MediaFile,
            DisplayName = "Tex",
            Group = "Media"
        };
        var b = new Hlsx.Language.Materials.ShaderParameter { Name = "b", Type = "float", Group = "Media" };
        var a = new Hlsx.Language.Materials.ShaderParameter { Name = "a", Type = "float", Group = "Media" };

        var inspector = Hlsx.Language.Inspector.HlsxInspectorTreeBuilder.BuildFromSource(
            source, new[] { a, b }, new[] { texture });
        var projected = Hlsx.Language.ShaderLanguage.ShaderParameterGroupTreeBuilder.FromInspectorTree(inspector);

        var media = Assert.Single(projected.Root.ChildrenInOrder);
        // Source order (b declared before a) wins in the projection, and the
        // resource never leaks into the parameter view.
        Assert.Equal(new[] { "b", "a" }, media.Parameters.Select(p => p.Name).ToArray());
        Assert.Empty(projected.Ungrouped);
        Assert.Equal(2, projected.Grouped.Count);
    }
}