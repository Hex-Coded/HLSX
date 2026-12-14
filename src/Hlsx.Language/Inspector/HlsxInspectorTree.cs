namespace Hlsx.Language.Inspector;

public sealed class HlsxInspectorTree
{
    internal HlsxInspectorTree() { }

    public HlsxInspectorNode Root { get; } = new()
    {
        Kind = HlsxInspectorNodeKind.Group,
        Name = "Root",
        DisplayName = "Root",
        FullPath = "",
        GroupPath = "",
        zIndex = -1,
        SourceOrder = 0
    };

    public int ItemCount => CountItems(Root);

    public bool HasAnyGroups
    {
        get
        {
            for(int i = 0; i < Root.Children.Count; i++)
                if(Root.Children[i].IsGroup)
                    return true;

            return false;
        }
    }

    public List<HlsxInspectorNode> FlattenItems()
    {
        List<HlsxInspectorNode> result = [];
        AddItemsRecursive(Root, result);
        return result;
    }

    static int CountItems(HlsxInspectorNode node)
    {
        if(node == null)
            return 0;

        int count = node.IsItem ? 1 : 0;

        for(int i = 0; i < node.Children.Count; i++)
            count += CountItems(node.Children[i]);

        return count;
    }

    static void AddItemsRecursive(HlsxInspectorNode node, List<HlsxInspectorNode> result)
    {
        if(node == null || result == null)
            return;

        if(node.IsItem)
            result.Add(node);

        for(int i = 0; i < node.Children.Count; i++)
            AddItemsRecursive(node.Children[i], result);
    }
}