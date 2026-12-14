namespace Hlsx.Language.AutoParams;

public readonly struct DrawParamSpec
{
    public DrawParamId Id { get; }
    public string Name { get; }
    public string ShaderPath { get; }
    public string HlslType { get; }
    public bool IsLive { get; }
    public string Declaration => $"{HlslType} {Name}";

    internal DrawParamSpec(DrawParamId id, string name, string hlslType, bool isLive = false) : this(id, name, name, hlslType, isLive) { }

    internal DrawParamSpec(DrawParamId id, string name, string shaderPath, string hlslType, bool isLive = false)
    {
        Id = id;
        Name = name ?? "";
        ShaderPath = shaderPath ?? "";
        HlslType = hlslType ?? "";
        IsLive = isLive;
    }
}
