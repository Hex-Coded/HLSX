namespace Hlsx.Language.AutoParams;

public readonly struct GlobalParamSpec
{
    public GlobalParamId Id { get; }
    public string Name { get; }
    public string ShaderPath { get; }
    public string HlslType { get; }
    public bool IsLive { get; }
    public string Declaration => $"{HlslType} {MemberName}";
    public HlsxRuntimeMetricMask RuntimeMetricMask { get; }
    public HlsxValueDomain ValueDomain { get; }
    internal string StructName { get; }
    public string MemberName { get; }
    internal bool IsStructMember { get; }
    internal GlobalParamSpec(GlobalParamId id, string name, string hlslType, bool isLive, HlsxRuntimeMetricMask runtimeMetricMask = HlsxRuntimeMetricMask.None, HlsxValueDomain valueDomain = HlsxValueDomain.Unspecified)
        : this(id, name, name, hlslType, isLive, runtimeMetricMask, valueDomain)
    {
    }
    internal GlobalParamSpec(GlobalParamId id, string name, string shaderPath, string hlslType, bool isLive, HlsxRuntimeMetricMask runtimeMetricMask = HlsxRuntimeMetricMask.None, HlsxValueDomain valueDomain = HlsxValueDomain.Unspecified)
        : this(id, name, shaderPath, hlslType, isLive, runtimeMetricMask, valueDomain, false)
    {
    }
    internal GlobalParamSpec(GlobalParamId id, string name, string shaderPath, string hlslType, bool isLive, HlsxRuntimeMetricMask runtimeMetricMask, HlsxValueDomain valueDomain, bool preserveEmptyShaderPath)
    {
        Id = id;
        Name = name ?? "";
        ShaderPath = preserveEmptyShaderPath ? shaderPath ?? "" : string.IsNullOrWhiteSpace(shaderPath) ? Name : shaderPath;
        HlslType = hlslType ?? "";
        IsLive = isLive;
        RuntimeMetricMask = runtimeMetricMask;
        ValueDomain = valueDomain;
        string[] pathParts = HlsxMetricPathNames.SplitPath(ShaderPath);
        StructName = pathParts.Length > 1 ? pathParts[0] : "";
        MemberName = pathParts.Length == 0 ? Name : pathParts[^1];
        IsStructMember = pathParts.Length > 1;
    }
}
