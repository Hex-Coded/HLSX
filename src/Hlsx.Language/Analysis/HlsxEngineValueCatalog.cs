using System.Collections.ObjectModel;
using Hlsx.Language.AutoParams;

namespace Hlsx.Language.Analysis;

public static class HlsxEngineValueCatalog
{
    static readonly IReadOnlyList<HlsxEngineValueSource> sources = Build();
    static readonly IReadOnlyDictionary<string, HlsxEngineValueSource> byPath = new ReadOnlyDictionary<string, HlsxEngineValueSource>(sources.ToDictionary(source => source.Path, StringComparer.Ordinal));

    public static IReadOnlyList<HlsxEngineValueSource> Sources => sources;

    public static bool TryGet(string? path, out HlsxEngineValueSource source)
    {
        if(!string.IsNullOrWhiteSpace(path) && byPath.TryGetValue(path, out HlsxEngineValueSource? found))
        {
            source = found;
            return true;
        }
        source = null!;
        return false;
    }

    public static IReadOnlyList<HlsxEngineValueSource> GetCompatible(string hlslType, string? group = null)
    {
        if(string.IsNullOrWhiteSpace(hlslType))
            return Array.Empty<HlsxEngineValueSource>();
        return Array.AsReadOnly(sources.Where(source => string.Equals(source.HlslType, hlslType, StringComparison.Ordinal) && (group == null || string.Equals(source.Group, group, StringComparison.Ordinal))).ToArray());
    }

    static IReadOnlyList<HlsxEngineValueSource> Build()
    {
        Dictionary<string, HlsxEngineValueSource> result = new(StringComparer.Ordinal);
        IReadOnlyList<GlobalParamSpec> globals = ShaderGlobalParamRegistry.ShaderSpecs;
        for(int i = 0; i < globals.Count; i++)
            Add(globals[i].ShaderPath, globals[i].HlslType);
        IReadOnlyList<DrawParamSpec> draws = ShaderDrawParamRegistry.ShaderSpecs;
        for(int i = 0; i < draws.Count; i++)
            Add(draws[i].ShaderPath, draws[i].HlslType);
        return new ReadOnlyCollection<HlsxEngineValueSource>(result.Values.OrderBy(source => source.Group, StringComparer.Ordinal).ThenBy(source => source.DisplayName, StringComparer.Ordinal).ToArray());

        void Add(string? path, string? hlslType)
        {
            if(string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(hlslType) || result.ContainsKey(path))
                return;
            int dot = path.IndexOf('.');
            string group = dot > 0 ? path[..dot] : "Globals";
            string displayName = dot >= 0 && dot < path.Length - 1 ? path[(dot + 1)..] : path;
            result[path] = new HlsxEngineValueSource(path, hlslType, group, displayName);
        }
    }
}
