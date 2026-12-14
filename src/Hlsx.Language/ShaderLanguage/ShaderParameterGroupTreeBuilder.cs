using Hlsx.Language.Inspector;
using Hlsx.Language.Materials;

namespace Hlsx.Language.ShaderLanguage;

/// <summary>
/// Builds the parameter-only grouping view. The canonical grouping system is
/// <see cref="HlsxInspectorTreeBuilder"/>; this builder is a thin projection
/// of an inspector tree rather than a second, independently-maintained
/// implementation of path splitting and group get-or-create.
/// </summary>
public static class ShaderParameterGroupTreeBuilder
{
    public static ShaderParameterGroupTree Build(IEnumerable<ShaderParameter>? parameters, Func<ShaderParameter, string?>? getGroupPath = null, Func<ShaderParameter, bool>? shouldInclude = null)
    {
        if(parameters == null)
            return FromInspectorTree(null);

        IReadOnlyList<ShaderParameter> list = parameters as IReadOnlyList<ShaderParameter> ?? parameters.ToList();

        // The group tree has no built-in filtering policy of its own: hidden,
        // automatic, and engine parameters all pass through unless the
        // caller's filter says otherwise. Only source order is irrelevant
        // here, so input order (via FallbackOrder) drives everything.
        HlsxInspectorTree inspector = HlsxInspectorTreeBuilder.BuildFromSource(
            "",
            list,
            resources: null,
            new HlsxInspectorTreeBuildOptions
            {
                IncludeResources = false,
                IncludeHidden = true,
                IncludeAutomaticParameters = true,
                IncludeEngineParameters = true,
                GroupUngroupedItemsWhenAnyGroupsExist = false,
                ParameterFilter = shouldInclude,
                ParameterGroupPathProvider = getGroupPath
            });

        return FromInspectorTree(inspector);
    }

    /// <summary>
    /// Projects an inspector tree onto the parameter-only group view: group
    /// nodes become <see cref="ShaderParameterGroupNode"/>s, root-level
    /// parameters become <see cref="ShaderParameterGroupTree.Ungrouped"/>, and
    /// resources are ignored. <see cref="ShaderParameterGroupTree.Grouped"/>
    /// lists grouped parameters in their original input order.
    /// </summary>
    internal static ShaderParameterGroupTree FromInspectorTree(HlsxInspectorTree? tree)
    {
        ShaderParameterGroupNode root = new("(root)", "", zIndex: 0);
        List<HlsxInspectorNode> groupedItems = [];

        if(tree?.Root != null)
            ProjectChildren(tree.Root, root, isRoot: true, groupedItems);

        groupedItems.Sort(static (a, b) => a.FallbackOrder.CompareTo(b.FallbackOrder));
        ShaderParameter[] grouped = new ShaderParameter[groupedItems.Count];
        for(int i = 0; i < groupedItems.Count; i++)
            grouped[i] = groupedItems[i].Parameter!;

        return new ShaderParameterGroupTree(root, grouped);
    }

    static void ProjectChildren(HlsxInspectorNode source, ShaderParameterGroupNode target, bool isRoot, List<HlsxInspectorNode> groupedItems)
    {
        for(int i = 0; i < source.Children.Count; i++)
        {
            HlsxInspectorNode child = source.Children[i];

            if(child == null)
                continue;

            if(child.IsGroup)
            {
                ShaderParameterGroupNode group = target.GetOrAdd(child.Name, child.FullPath);
                ProjectChildren(child, group, isRoot: false, groupedItems);
                continue;
            }

            if(child.Parameter == null)
                continue;

            target.AddParameter(child.Parameter);

            if(!isRoot)
                groupedItems.Add(child);
        }
    }
}