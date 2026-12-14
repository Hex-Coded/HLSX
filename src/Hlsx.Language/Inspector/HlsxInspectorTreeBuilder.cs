using Hlsx.Language.Analysis;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Inspector;

public static class HlsxInspectorTreeBuilder
{
    const int MissingOrderBase = 1000000;

    public static HlsxInspectorTree BuildFromSource(string source, IReadOnlyList<ShaderParameter>? parameters, IReadOnlyList<ShaderResourceDeclaration>? resources, HlsxInspectorTreeBuildOptions? options = null)
    {
        options ??= new HlsxInspectorTreeBuildOptions();

        List<HlsxInspectorNode> items = [];
        HlsxSourceDeclarationIndex declarations = HlsxSourceDeclarationIndex.Build(source);

        if(options.IncludeResources)
            AddResourceItems(items, declarations, resources, options);

        if(options.IncludeParameters)
            AddParameterItems(items, declarations, parameters, options);

        items.Sort(CompareNodes);

        bool hasAnyGroups = HasAnyGroupedItems(items);
        HlsxInspectorTree tree = new();

        for(int i = 0; i < items.Count; i++)
        {
            HlsxInspectorNode item = items[i];

            if(item == null)
                continue;

            string groupPath = item.GroupPath;

            if(string.IsNullOrWhiteSpace(groupPath) && hasAnyGroups && options.GroupUngroupedItemsWhenAnyGroupsExist)
                groupPath = string.IsNullOrWhiteSpace(options.UngroupedGroupName) ? "Ungrouped" : options.UngroupedGroupName.Trim();

            if(string.IsNullOrWhiteSpace(groupPath))
            {
                tree.Root.AddChild(item);
                continue;
            }

            HlsxInspectorNode group = GetOrAddGroupPath(tree.Root, groupPath, item.SourceOrder);
            group.AddChild(item);
        }

        SortRecursive(tree.Root);
        return tree;
    }

    static void AddParameterItems(List<HlsxInspectorNode> items, HlsxSourceDeclarationIndex declarations, IReadOnlyList<ShaderParameter>? parameters, HlsxInspectorTreeBuildOptions options)
    {
        if(items == null || parameters == null)
            return;

        for(int i = 0; i < parameters.Count; i++)
        {
            ShaderParameter parameter = parameters[i];

            if(parameter == null)
                continue;

            if(!options.IncludeEngineParameters && parameter.Role is ShaderParamRole.Global or ShaderParamRole.Draw)
                continue;

            if(parameter.IsAutomatic && !options.IncludeAutomaticParameters)
                continue;

            if(parameter.Hidden && !options.IncludeHidden)
                continue;

            if(options.ParameterFilter != null && !options.ParameterFilter(parameter))
                continue;

            string name = parameter.Name ?? "";
            int sourceOrder = declarations.FindParameterDeclarationIndex(parameter.Name);

            if(sourceOrder < 0)
                sourceOrder = MissingOrderBase + i;

            items.Add(new HlsxInspectorNode
            {
                Kind = HlsxInspectorNodeKind.Parameter,
                Name = name,
                DisplayName = HlsxNameFormatting.MakeFriendlyName(name, fallback: "Value"),
                GroupPath = HlsxGroupPaths.Normalize(options.ParameterGroupPathProvider != null ? options.ParameterGroupPathProvider(parameter) : parameter.Group),
                Type = parameter.Type ?? "",
                SourceOrder = sourceOrder,
                FallbackOrder = i,
                Parameter = parameter
            });
        }
    }

    static void AddResourceItems(List<HlsxInspectorNode> items, HlsxSourceDeclarationIndex declarations, IReadOnlyList<ShaderResourceDeclaration>? resources, HlsxInspectorTreeBuildOptions options)
    {
        if(items == null || resources == null)
            return;

        for(int i = 0; i < resources.Count; i++)
        {
            ShaderResourceDeclaration resource = resources[i];

            if(resource == null)
                continue;

            if(resource.Hidden && !options.IncludeHidden)
                continue;

            string name = resource.Name ?? "";
            int sourceOrder = declarations.FindResourceDeclarationIndex(resource.Name);

            if(sourceOrder < 0 && resource.SourceOrder != int.MaxValue)
                sourceOrder = resource.SourceOrder;

            if(sourceOrder is < 0 or int.MaxValue)
                sourceOrder = MissingOrderBase + i;

            items.Add(new HlsxInspectorNode
            {
                Kind = HlsxInspectorNodeKind.Resource,
                Name = name,
                DisplayName = !string.IsNullOrWhiteSpace(resource.DisplayName) ? resource.DisplayName : HlsxNameFormatting.MakeFriendlyName(name, fallback: "Value"),
                GroupPath = HlsxGroupPaths.Normalize(resource.Group),
                Type = "Texture2D",
                SourceOrder = sourceOrder,
                FallbackOrder = i,
                Resource = resource
            });
        }
    }

    static bool HasAnyGroupedItems(List<HlsxInspectorNode> items)
    {
        if(items == null)
            return false;

        for(int i = 0; i < items.Count; i++)
            if(items[i] != null && !string.IsNullOrWhiteSpace(items[i].GroupPath))
                return true;

        return false;
    }

    static HlsxInspectorNode GetOrAddGroupPath(HlsxInspectorNode root, string groupPath, int sourceOrder)
    {
        string[] parts = HlsxGroupPaths.Split(groupPath);
        HlsxInspectorNode current = root;

        for(int i = 0; i < parts.Length; i++)
        {
            string part = parts[i].Trim();

            if(string.IsNullOrWhiteSpace(part))
                continue;

            HlsxInspectorNode? child = FindChildGroup(current, part);

            if(child == null)
            {
                string fullPath = string.IsNullOrWhiteSpace(current.FullPath) ? part : current.FullPath + "." + part;

                child = new HlsxInspectorNode
                {
                    Kind = HlsxInspectorNodeKind.Group,
                    Name = part,
                    DisplayName = part,
                    GroupPath = fullPath,
                    FullPath = fullPath,
                    zIndex = current.zIndex + 1,
                    SourceOrder = sourceOrder,
                    FallbackOrder = current.Children.Count
                };

                current.AddChild(child);
            }
            else if(sourceOrder < child.SourceOrder)
                child.SourceOrder = sourceOrder;

            current = child;
        }

        return current;
    }

    static HlsxInspectorNode? FindChildGroup(HlsxInspectorNode node, string name)
    {
        if(node == null || string.IsNullOrWhiteSpace(name))
            return null;

        for(int i = 0; i < node.Children.Count; i++)
        {
            HlsxInspectorNode child = node.Children[i];

            if(child != null && child.Kind == HlsxInspectorNodeKind.Group && string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase))
                return child;
        }

        return null;
    }

    static void SortRecursive(HlsxInspectorNode node)
    {
        if(node == null)
            return;

        node.SortChildren(CompareNodes);

        for(int i = 0; i < node.Children.Count; i++)
            SortRecursive(node.Children[i]);
    }

    static int CompareNodes(HlsxInspectorNode? a, HlsxInspectorNode? b)
    {
        if(a == null && b == null)
            return 0;

        if(a == null)
            return 1;

        if(b == null)
            return -1;

        int orderCompare = a.SourceOrder.CompareTo(b.SourceOrder);

        if(orderCompare != 0)
            return orderCompare;

        int fallbackCompare = a.FallbackOrder.CompareTo(b.FallbackOrder);
        return fallbackCompare != 0 ? fallbackCompare : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
    }
}
