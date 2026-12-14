using System.Linq;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using Xunit;

namespace Hlsx.Language.Tests.ShaderLanguage;

public sealed class ShaderParameterGroupTreeOrderingTests
{
    [Fact]
    public void Build_DoesNotAlphabetizeTopLevelGroups()
    {
        ShaderParameter[] parameters =
        {
            P("zetaValue", "Zeta"),
            P("alphaValue", "Alpha"),
            P("mediaScale", "Media.Layer A"),
            P("fallbackA", "Fallback")
        };

        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(parameters);

        Assert.Equal(
            new[] { "Zeta", "Alpha", "Media", "Fallback" },
            tree.Root.ChildrenInOrder.Select(child => child.Name).ToArray());
    }

    [Fact]
    public void Build_DoesNotAlphabetizeNestedGroups()
    {
        ShaderParameter[] parameters =
        {
            P("mediaBScale", "Media.Layer B"),
            P("mediaAScale", "Media.Layer A"),
            P("mediaCScale", "Media.Layer C")
        };

        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(parameters);
        ShaderParameterGroupNode media = tree.Root.ChildrenInOrder.Single(child => child.Name == "Media");

        Assert.Equal(
            new[] { "Layer B", "Layer A", "Layer C" },
            media.ChildrenInOrder.Select(child => child.Name).ToArray());
    }

    [Fact]
    public void Build_RepeatedGroupKeepsParameterSourceOrderInsideGroup()
    {
        ShaderParameter[] parameters =
        {
            P("split", "Test"),
            P("mediaAScale", "Media.Layer A"),
            P("mediaAOffset", "Media.Layer A"),
            P("mediaBScale", "Media.Layer B"),
            P("mediaBOffset", "Media.Layer B"),
            P("mediaBScroll", "Media.Layer B"),
            P("mediaAScroll", "Media.Layer A"),
            P("fallbackA", "Fallback")
        };

        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(parameters);

        ShaderParameterGroupNode media = tree.Root.ChildrenInOrder.Single(child => child.Name == "Media");
        ShaderParameterGroupNode layerA = media.ChildrenInOrder.Single(child => child.Name == "Layer A");
        ShaderParameterGroupNode layerB = media.ChildrenInOrder.Single(child => child.Name == "Layer B");

        Assert.Equal(
            new[] { "mediaAScale", "mediaAOffset", "mediaAScroll" },
            layerA.Parameters.Select(parameter => parameter.Name).ToArray());

        Assert.Equal(
            new[] { "mediaBScale", "mediaBOffset", "mediaBScroll" },
            layerB.Parameters.Select(parameter => parameter.Name).ToArray());
    }

    [Fact]
    public void Build_KeepsUngroupedParametersInSourceOrder()
    {
        ShaderParameter[] parameters =
        {
            P("firstUngrouped", ""),
            P("split", "Test"),
            P("secondUngrouped", ""),
            P("thirdUngrouped", "")
        };

        ShaderParameterGroupTree tree = ShaderParameterGroupTreeBuilder.Build(parameters);

        Assert.Equal(
            new[] { "firstUngrouped", "secondUngrouped", "thirdUngrouped" },
            tree.Ungrouped.Select(parameter => parameter.Name).ToArray());
    }

    static ShaderParameter P(string name, string group)
    {
        return new ShaderParameter
        {
            Name = name,
            Type = "float",
            Group = group,
            Value = 0f
        };
    }
}