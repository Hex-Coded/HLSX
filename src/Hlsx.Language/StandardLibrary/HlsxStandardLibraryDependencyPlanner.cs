namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryDependencyPlanner
{
    public static IReadOnlyList<HlsxStandardLibrarySymbol> ResolveEmissionOrder(IReadOnlyList<HlsxStandardLibrarySymbol> symbols, IEnumerable<string> requestedPaths)
    {
        if(symbols == null)
            throw new ArgumentNullException(nameof(symbols));
        if(requestedPaths == null)
            throw new ArgumentNullException(nameof(requestedPaths));

        Dictionary<string, int> indexByPath = new(StringComparer.Ordinal);
        for(int i = 0; i < symbols.Count; i++)
        {
            HlsxStandardLibrarySymbol symbol = symbols[i] ?? throw new InvalidOperationException("The HLSX standard library registry contains a null symbol.");
            if(!indexByPath.TryAdd(symbol.Path, i))
                throw new InvalidOperationException("Duplicate HLSX standard library symbol `" + symbol.Path + "`.");
        }

        bool[] selected = new bool[symbols.Count];
        int selectedCount = 0;
        foreach(string requestedPath in requestedPaths)
        {
            if(string.IsNullOrWhiteSpace(requestedPath))
                continue;
            if(!indexByPath.TryGetValue(requestedPath, out int requestedIndex))
                throw new InvalidOperationException("Unknown HLSX standard library symbol `" + requestedPath + "`.");
            SelectWithDependencies(requestedIndex, symbols, indexByPath, selected, ref selectedCount);
        }
        if(selectedCount == 0)
            return Array.Empty<HlsxStandardLibrarySymbol>();

        int[] indegree = new int[symbols.Count];
        List<int>?[] dependents = new List<int>?[symbols.Count];
        for(int symbolIndex = 0; symbolIndex < symbols.Count; symbolIndex++)
        {
            if(!selected[symbolIndex])
                continue;
            HlsxStandardLibrarySymbol symbol = symbols[symbolIndex];
            for(int dependencyIndex = 0; dependencyIndex < symbol.DependencyList.Count; dependencyIndex++)
            {
                string dependencyPath = symbol.DependencyList[dependencyIndex];
                if(!indexByPath.TryGetValue(dependencyPath, out int dependencySymbolIndex))
                    throw new InvalidOperationException("Unknown HLSX standard library dependency `" + dependencyPath + "` required by `" + symbol.Path + "`.");
                indegree[symbolIndex]++;
                (dependents[dependencySymbolIndex] ??= []).Add(symbolIndex);
            }
        }

        SortedSet<int> ready = [];
        for(int i = 0; i < symbols.Count; i++)
            if(selected[i] && indegree[i] == 0)
                _ = ready.Add(i);

        List<HlsxStandardLibrarySymbol> ordered = new(selectedCount);
        while(ready.Count > 0)
        {
            int symbolIndex = ready.Min;
            _ = ready.Remove(symbolIndex);
            ordered.Add(symbols[symbolIndex]);
            List<int>? symbolDependents = dependents[symbolIndex];
            if(symbolDependents == null)
                continue;
            for(int i = 0; i < symbolDependents.Count; i++)
            {
                int dependentIndex = symbolDependents[i];
                indegree[dependentIndex]--;
                if(indegree[dependentIndex] == 0)
                    _ = ready.Add(dependentIndex);
            }
        }

        if(ordered.Count != selectedCount)
            throw CreateCircularDependencyException(symbols, selected, indegree);
        return ordered;
    }

    static void SelectWithDependencies(int symbolIndex, IReadOnlyList<HlsxStandardLibrarySymbol> symbols, IReadOnlyDictionary<string, int> indexByPath, bool[] selected, ref int selectedCount)
    {
        if(selected[symbolIndex])
            return;
        selected[symbolIndex] = true;
        selectedCount++;
        HlsxStandardLibrarySymbol symbol = symbols[symbolIndex];
        for(int i = 0; i < symbol.DependencyList.Count; i++)
        {
            string dependencyPath = symbol.DependencyList[i];
            if(!indexByPath.TryGetValue(dependencyPath, out int dependencyIndex))
                throw new InvalidOperationException("Unknown HLSX standard library dependency `" + dependencyPath + "` required by `" + symbol.Path + "`.");
            SelectWithDependencies(dependencyIndex, symbols, indexByPath, selected, ref selectedCount);
        }
    }

    static InvalidOperationException CreateCircularDependencyException(IReadOnlyList<HlsxStandardLibrarySymbol> symbols, bool[] selected, int[] indegree)
    {
        List<string> unresolved = [];
        for(int i = 0; i < symbols.Count; i++)
            if(selected[i] && indegree[i] > 0)
                unresolved.Add(symbols[i].Path);
        string paths = unresolved.Count == 0 ? "unknown symbols" : string.Join(" -> ", unresolved);
        return new InvalidOperationException("Circular HLSX standard library dependency involving `" + paths + "`.");
    }
}
