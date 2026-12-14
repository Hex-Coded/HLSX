using System.Collections.ObjectModel;
using Hlsx.Language.Collections;
using Hlsx.Language.StandardLibrary.AA;
using Hlsx.Language.StandardLibrary.Blend;
using Hlsx.Language.StandardLibrary.Color;
using Hlsx.Language.StandardLibrary.Ease;
using Hlsx.Language.StandardLibrary.Math;
using Hlsx.Language.StandardLibrary.Noise;
using Hlsx.Language.StandardLibrary.Normal;
using Hlsx.Language.StandardLibrary.Lighting;
using Hlsx.Language.StandardLibrary.Rand;
using Hlsx.Language.StandardLibrary.Shapes;
using Hlsx.Language.StandardLibrary.Shapes3D;
using Hlsx.Language.StandardLibrary.Math3D;
using Hlsx.Language.StandardLibrary.Raymarch3D;
using Hlsx.Language.StandardLibrary.UV;
using Hlsx.Language.StandardLibrary.Warp;
using Hlsx.Language.StandardLibrary.Wave;
namespace Hlsx.Language.StandardLibrary;
public static class HlsxStandardLibraryRegistry
{
    static readonly HlsxStandardLibrarySymbol[] Symbols =
    [
        ..HlsxMathLibrary.Symbols,
        ..HlsxMath3DLibrary.Symbols,
        ..HlsxEaseLibrary.Symbols,
        ..HlsxWaveLibrary.Symbols,
        ..HlsxUvLibrary.Symbols,
        ..HlsxWarpLibrary.Symbols,
        ..HlsxBlendLibrary.Symbols,
        ..HlsxColorLibrary.Symbols,
        ..HlsxRandLibrary.Symbols,
        ..HlsxNoiseLibrary.Symbols,
        ..HlsxNormalLibrary.Symbols,
        ..HlsxLightingLibrary.Symbols,
        ..HlsxShapesLibrary.Symbols,
        ..HlsxShapes3DLibrary.Symbols,
        ..HlsxRaymarch3DLibrary.Symbols,
        ..HlsxAaLibrary.Symbols
    ];
    static readonly Dictionary<string, HlsxStandardLibrarySymbol> SymbolsByPath = BuildSymbolMap();
    static readonly HashSet<string> NamespaceSet = BuildNamespaceSet();
    static readonly IReadOnlyDictionary<string, HlsxStandardLibrarySymbol> TypeSymbolsByName = BuildTypeSymbolMap();
    static readonly IReadOnlyList<HlsxStandardLibrarySymbol> ReadOnlySymbols = HlsxCollectionSnapshot.Freeze(Symbols);
    static readonly IReadOnlyDictionary<string, HlsxStandardLibrarySymbol> ReadOnlySymbolsByPath = new ReadOnlyDictionary<string, HlsxStandardLibrarySymbol>(SymbolsByPath);
    static readonly IReadOnlyCollection<string> ReadOnlyNamespaces = HlsxCollectionSnapshot.Freeze(NamespaceSet);
    public static IReadOnlyList<HlsxStandardLibrarySymbol> All => ReadOnlySymbols;
    public static IReadOnlyDictionary<string, HlsxStandardLibrarySymbol> ByPath => ReadOnlySymbolsByPath;
    public static IReadOnlyCollection<string> KnownNamespaces => ReadOnlyNamespaces;
    public static IReadOnlyDictionary<string, HlsxStandardLibrarySymbol> PublicTypes => TypeSymbolsByName;
    public static bool IsKnownNamespace(string namespaceName)
    {
        if(string.IsNullOrWhiteSpace(namespaceName))
            return false;
        return NamespaceSet.Contains(namespaceName);
    }
    public static bool TryGetSymbol(string path, out HlsxStandardLibrarySymbol? symbol)
    {
        if(string.IsNullOrWhiteSpace(path))
        {
            symbol = null;
            return false;
        }
        return SymbolsByPath.TryGetValue(path, out symbol);
    }
    static Dictionary<string, HlsxStandardLibrarySymbol> BuildSymbolMap()
    {
        Dictionary<string, HlsxStandardLibrarySymbol> map = new(StringComparer.Ordinal);
        for(int i = 0; i < Symbols.Length; i++)
        {
            HlsxStandardLibrarySymbol symbol = Symbols[i];
            if(!map.TryAdd(symbol.Path, symbol))
                throw new InvalidOperationException("Duplicate HLSX standard library symbol `" + symbol.Path + "`.");
        }
        return map;
    }
    static IReadOnlyDictionary<string, HlsxStandardLibrarySymbol> BuildTypeSymbolMap()
    {
        Dictionary<string, HlsxStandardLibrarySymbol> types = new(StringComparer.Ordinal);
        foreach(HlsxStandardLibrarySymbol symbol in Symbols)
        {
            if(symbol.Kind != HlsxStandardLibrarySymbolKind.Type)
                continue;
            if(!types.TryAdd(symbol.Name, symbol))
                throw new InvalidOperationException("Duplicate HLSX standard-library type `" + symbol.Name + "`.");
        }
        return new ReadOnlyDictionary<string, HlsxStandardLibrarySymbol>(types);
    }
    static HashSet<string> BuildNamespaceSet()
    {
        HashSet<string> set = new(StringComparer.Ordinal);
        for(int i = 0; i < Symbols.Length; i++)
            _ = set.Add(Symbols[i].NamespaceName);
        return set;
    }
}
