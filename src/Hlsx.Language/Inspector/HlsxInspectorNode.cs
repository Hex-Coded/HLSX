using Hlsx.Language.Materials;

namespace Hlsx.Language.Inspector;

public sealed class HlsxInspectorNode
{
    readonly List<HlsxInspectorNode> children = [];
    readonly IReadOnlyList<HlsxInspectorNode> childrenView;

    public HlsxInspectorNodeKind Kind { get; internal set; }

    public string Name { get; internal set; } = "";
    public string DisplayName { get; internal set; } = "";
    public string GroupPath { get; internal set; } = "";
    public string FullPath { get; internal set; } = "";
    public string Type { get; internal set; } = "";

    public int SourceOrder { get; internal set; } = int.MaxValue;
    public int FallbackOrder { get; internal set; }
    public int zIndex { get; internal set; }

    public ShaderParameter? Parameter { get; internal set; }
    public ShaderResourceDeclaration? Resource { get; internal set; }

    public IReadOnlyList<HlsxInspectorNode> Children => childrenView;

    public bool IsGroup => Kind == HlsxInspectorNodeKind.Group;
    public bool IsParameter => Kind == HlsxInspectorNodeKind.Parameter;
    public bool IsResource => Kind == HlsxInspectorNodeKind.Resource;
    public bool IsItem => IsParameter || IsResource;

    internal HlsxInspectorNode() => childrenView = children.AsReadOnly();

    internal void AddChild(HlsxInspectorNode child) => children.Add(child ?? throw new ArgumentNullException(nameof(child)));

    internal void SortChildren(Comparison<HlsxInspectorNode> comparison) => children.Sort(comparison ?? throw new ArgumentNullException(nameof(comparison)));

    public override string ToString() => Kind == HlsxInspectorNodeKind.Group ? $"Group: {FullPath}" : $"{Kind}: {Name} [{GroupPath}]";
}
