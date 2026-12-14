using Hlsx.Language.Materials;

namespace Hlsx.Language.ShaderLanguage;

public sealed class ShaderParameterGroupTree
{
    public ShaderParameterGroupNode Root { get; }
    public IReadOnlyList<ShaderParameter> Ungrouped => Root.Parameters;
    public IReadOnlyList<ShaderParameter> Grouped { get; }

    public bool HasAnyGroups => Root.ChildrenInOrder.Count > 0;

    internal ShaderParameterGroupTree(ShaderParameterGroupNode root, IReadOnlyList<ShaderParameter> grouped)
    {
        Root = root ?? throw new ArgumentNullException(nameof(root));
        Grouped = Hlsx.Language.Collections.HlsxCollectionSnapshot.Freeze(grouped);
    }
}

public sealed class ShaderParameterGroupNode
{
    readonly Dictionary<string, ShaderParameterGroupNode> childrenByName = new(StringComparer.OrdinalIgnoreCase);
    readonly List<ShaderParameterGroupNode> childrenInOrder = [];
    readonly IReadOnlyList<ShaderParameterGroupNode> childrenInOrderView;
    readonly List<ShaderParameter> parameters = [];
    readonly IReadOnlyList<ShaderParameter> parametersView;

    public string Name { get; }
    public string Path { get; }
    public int zIndex { get; }
    public IReadOnlyList<ShaderParameter> Parameters => parametersView;
    public IReadOnlyList<ShaderParameterGroupNode> ChildrenInOrder => childrenInOrderView;

    public bool HasAnyGroups => childrenInOrder.Count > 0;

    internal ShaderParameterGroupNode(string name, string path, int zIndex)
    {
        Name = name ?? "";
        Path = path ?? "";
        this.zIndex = zIndex;
        childrenInOrderView = childrenInOrder.AsReadOnly();
        parametersView = parameters.AsReadOnly();
    }

    internal void AddParameter(ShaderParameter parameter) => parameters.Add(parameter ?? throw new ArgumentNullException(nameof(parameter)));

    internal ShaderParameterGroupNode GetOrAdd(string name, string path)
    {
        name = name?.Trim() ?? "";

        if(name.Length == 0)
            name = "Unnamed";

        if(childrenByName.TryGetValue(name, out ShaderParameterGroupNode? existing))
            return existing;

        ShaderParameterGroupNode node = new(name, path, zIndex + 1);

        childrenByName.Add(name, node);
        childrenInOrder.Add(node);

        return node;
    }
}
