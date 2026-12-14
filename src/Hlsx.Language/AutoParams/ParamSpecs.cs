using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.AutoParams;

internal static class ParamSpecs
{
    internal static CBufferField MakeField<TSpec>(TSpec spec, Func<TSpec, string> nameSelector, Func<TSpec, string> hlslTypeSelector)
    {
        if(spec is null)
            throw new ArgumentNullException(nameof(spec));
        string layoutName = nameSelector(spec) ?? "";
        if(string.IsNullOrWhiteSpace(layoutName))
            throw new ArgumentException("Parameter spec name cannot be empty.", nameof(spec));
        if(layoutName.IndexOf('.') >= 0)
            throw new InvalidOperationException($"Cbuffer storage name '{layoutName}' must be flat. Dotted names are author-facing shader paths, not physical storage fields.");
        string type = hlslTypeSelector(spec) ?? "";
        if(string.Equals(type, C.Types.Float, StringComparison.OrdinalIgnoreCase))
            return CBufferField.F(layoutName);
        if(string.Equals(type, C.Types.UInt, StringComparison.OrdinalIgnoreCase))
            return CBufferField.U(layoutName);
        if(string.Equals(type, C.Types.Float2, StringComparison.OrdinalIgnoreCase))
            return CBufferField.F2(layoutName);
        if(string.Equals(type, C.Types.Float3, StringComparison.OrdinalIgnoreCase))
            return CBufferField.F3(layoutName);
        return string.Equals(type, C.Types.Float4, StringComparison.OrdinalIgnoreCase)
            ? CBufferField.F4(layoutName)
            : throw new NotSupportedException("Unsupported cbuffer field type '" + type + "' for '" + layoutName + "'.");
    }
    internal static CBufferLayout BuildLayout<TSpec>(IReadOnlyList<TSpec> specs, Func<TSpec, string> nameSelector, Func<TSpec, string> hlslTypeSelector)
    {
        if(specs == null || specs.Count == 0)
            return CBufferLayout.Build();
        List<CBufferField> fields = [];
        for(int i = 0; i < specs.Count; i++)
        {
            TSpec spec = specs[i];
            if(spec is null)
                continue;
            fields.Add(MakeField(spec, nameSelector, hlslTypeSelector));
        }
        return CBufferLayout.Build(fields.ToArray());
    }
    internal static Dictionary<string, TSpec> UniqueByName<TSpec>(IReadOnlyList<TSpec> specs, Func<TSpec, string> nameSelector, string registryName)
    {
        return BuildUniqueStringMap(specs, nameSelector, registryName, "storage name", skipEmpty: false);
    }
    internal static Dictionary<string, TSpec> UniqueByShaderPath<TSpec>(IReadOnlyList<TSpec> specs, Func<TSpec, string> shaderPathSelector, string registryName)
    {
        return BuildUniqueStringMap(specs, shaderPathSelector, registryName, "shader path", skipEmpty: true);
    }
    internal static Dictionary<TId, TSpec> ById<TSpec, TId>(IReadOnlyList<TSpec> specs, Func<TSpec, TId> idSelector) where TId : struct
    {
        Dictionary<TId, TSpec> map = new();
        for(int i = 0; i < specs.Count; i++)
            map[idSelector(specs[i])] = specs[i];
        return map;
    }
    internal static TSpec[] ShaderFacing<TSpec>(IReadOnlyList<TSpec> specs, Func<TSpec, string> shaderPathSelector)
    {
        List<TSpec> result = new(specs.Count);
        for(int i = 0; i < specs.Count; i++)
            if(!string.IsNullOrWhiteSpace(shaderPathSelector(specs[i])))
                result.Add(specs[i]);
        return result.ToArray();
    }
    internal static string[] Names<TSpec>(IReadOnlyList<TSpec> specs, Func<TSpec, string> nameSelector)
    {
        string[] result = new string[specs.Count];
        for(int i = 0; i < specs.Count; i++)
            result[i] = nameSelector(specs[i]) ?? "";
        return result;
    }
    internal static string[] ShaderPaths<TSpec>(IReadOnlyList<TSpec> specs, Func<TSpec, string> shaderPathSelector, Func<TSpec, string> nameSelector)
    {
        string[] result = new string[specs.Count];
        for(int i = 0; i < specs.Count; i++)
        {
            TSpec spec = specs[i];
            string shaderPath = shaderPathSelector(spec) ?? "";
            result[i] = !string.IsNullOrWhiteSpace(shaderPath) ? shaderPath : nameSelector(spec) ?? "";
        }
        return result;
    }
    static Dictionary<string, TSpec> BuildUniqueStringMap<TSpec>(IReadOnlyList<TSpec> specs, Func<TSpec, string> keySelector, string registryName, string keyDescription, bool skipEmpty)
    {
        Dictionary<string, TSpec> map = new(specs.Count, StringComparer.Ordinal);
        for(int i = 0; i < specs.Count; i++)
        {
            TSpec spec = specs[i];
            string key = keySelector(spec) ?? "";
            if(skipEmpty && string.IsNullOrWhiteSpace(key))
                continue;
            if(!map.TryAdd(key, spec))
                throw new InvalidOperationException($"{registryName} {keyDescription} '{key}' is registered more than once.");
        }
        return map;
    }
}
