using Hlsx.Language.Collections;

namespace Hlsx.Language.AutoParams;
public static class HlsxEngineValuePaths
{
    static readonly string[] ScalarSwizzleSuffixList =
    [
        ".x", ".xx", ".xxx", ".xxxx",
        ".r", ".rr", ".rrr", ".rrrr",
        ".s", ".ss", ".sss", ".ssss"
    ];
    static readonly IReadOnlyList<string> ReadOnlyScalarSwizzleSuffixes = HlsxCollectionSnapshot.Freeze(ScalarSwizzleSuffixList);
    public static IReadOnlyList<string> ScalarSwizzleSuffixes => ReadOnlyScalarSwizzleSuffixes;
    public static bool IsEngineValueNameOrPath(string? name)
    {
        if(string.IsNullOrWhiteSpace(name))
            return false;
        if(ShaderGlobalParamRegistry.TryGetStorageSpec(name, out _))
            return true;
        if(ShaderDrawParamRegistry.TryGetStorageSpec(name, out _))
            return true;
        return IsEngineValuePath(name);
    }
    public static string? GetGroupPath(string? nameOrPath)
    {
        if(string.IsNullOrWhiteSpace(nameOrPath))
            return null;
        if(ShaderGlobalParamRegistry.TryGetStorageSpec(nameOrPath, out GlobalParamSpec global) || ShaderGlobalParamRegistry.TryGetShaderSpec(nameOrPath, out global))
            return GetGroupPathForRegisteredPath(global.ShaderPath);
        if(ShaderDrawParamRegistry.TryGetStorageSpec(nameOrPath, out DrawParamSpec draw) || ShaderDrawParamRegistry.TryGetShaderSpec(nameOrPath, out draw))
            return GetGroupPathForRegisteredPath(draw.ShaderPath);
        return null;
    }
    public static bool IsEngineValuePathPrefix(string? path)
    {
        if(string.IsNullOrWhiteSpace(path))
            return false;
        string prefix = path + ".";
        IReadOnlyList<GlobalParamSpec> globals = ShaderGlobalParamRegistry.ShaderSpecs;
        for(int i = 0; i < globals.Count; i++)
        {
            if(globals[i].ShaderPath.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }
        IReadOnlyList<DrawParamSpec> draws = ShaderDrawParamRegistry.ShaderSpecs;
        for(int i = 0; i < draws.Count; i++)
        {
            if(draws[i].ShaderPath.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
    public static bool AllowsPathMemberAccess(string hlslType) => hlslType is "float2" or "float3" or "float4" or "int2" or "int3" or "int4" or "uint2" or "uint3" or "uint4";
    public static bool AllowsScalarSwizzle(string hlslType) => hlslType is "float" or "int" or "uint";
    public static bool IsEngineValuePath(string? path)
    {
        if(string.IsNullOrWhiteSpace(path))
            return false;
        if(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out _))
            return true;
        return ShaderDrawParamRegistry.TryGetShaderSpec(path, out _);
    }
    static string? GetGroupPathForRegisteredPath(string path)
    {
        string? parent = ParentOf(path);
        if(parent != null)
            return parent;
        return IsEngineValuePathPrefix(path) ? path : null;
    }
    static string? ParentOf(string path)
    {
        int lastDot = path.LastIndexOf('.');
        return lastDot <= 0 ? null : path.Substring(0, lastDot);
    }
}
