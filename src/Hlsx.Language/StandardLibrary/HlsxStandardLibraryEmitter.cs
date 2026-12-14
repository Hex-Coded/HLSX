using System.Text;

namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryEmitter
{
    public static string BuildPrefix(IReadOnlyList<HlsxStandardLibrarySymbol> emissionOrder, IReadOnlyDictionary<string, HashSet<int>> requestedOverloads)
    {
        StringBuilder prefix = new();
        _ = prefix.AppendLine("// HLSX standard library");
        _ = prefix.AppendLine("// Injected automatically from referenced symbols and dependencies.");
        _ = prefix.AppendLine();
        for(int i = 0; i < emissionOrder.Count; i++)
        {
            HlsxStandardLibrarySymbol symbol = emissionOrder[i];
            if(TryAppendRequestedOverloadHlsl(prefix, symbol, requestedOverloads))
            {
                _ = prefix.AppendLine();
                continue;
            }
            _ = prefix.AppendLine(symbol.Hlsl);
            _ = prefix.AppendLine();
        }
        return prefix.ToString();
    }

    static bool TryAppendRequestedOverloadHlsl(StringBuilder prefix, HlsxStandardLibrarySymbol symbol, IReadOnlyDictionary<string, HashSet<int>> requestedOverloads)
    {
        if(!requestedOverloads.TryGetValue(symbol.Path, out HashSet<int>? requestedCounts) || requestedCounts.Count == 0)
            return false;
        foreach(int requestedCount in requestedCounts)
        {
            HlsxStandardLibraryOverload[] matching = symbol.Overloads.Where(overload => overload.ParameterCount == requestedCount).ToArray();
            if(matching.Length == 0 || matching.Any(overload => !overload.HasDedicatedHlsl))
                return false;
        }
        bool emittedAny = false;
        HashSet<string> emitted = new(StringComparer.Ordinal);
        for(int i = 0; i < symbol.Overloads.Count; i++)
        {
            HlsxStandardLibraryOverload overload = symbol.Overloads[i];
            if(!requestedCounts.Contains(overload.ParameterCount) || !emitted.Add(overload.Hlsl))
                continue;
            if(emittedAny)
                _ = prefix.AppendLine();
            _ = prefix.AppendLine(overload.Hlsl);
            emittedAny = true;
        }
        return emittedAny;
    }
}
