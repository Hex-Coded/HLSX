using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxStandardLibraryDependencyOrderTests
{
    [Fact]
    public void CurrentRegistry_EmissionOrder_IsTopological()
    {
        IReadOnlyList<HlsxStandardLibrarySymbol> symbols = HlsxStandardLibraryRegistry.All;
        IReadOnlyList<HlsxStandardLibrarySymbol> ordered = HlsxStandardLibraryTransform.ResolveEmissionOrder(symbols, symbols.Select(symbol => symbol.Path));
        Dictionary<string, int> emittedIndex = ordered.Select((symbol, index) => new { symbol.Path, Index = index }).ToDictionary(item => item.Path, item => item.Index, StringComparer.Ordinal);

        Assert.Equal(symbols.Count, ordered.Count);

        foreach(HlsxStandardLibrarySymbol symbol in symbols)
        {
            Assert.True(emittedIndex.TryGetValue(symbol.Path, out int symbolIndex), "Missing emitted symbol: " + symbol.Path);

            for(int i = 0; i < symbol.Dependencies.Length; i++)
            {
                string dependencyPath = symbol.Dependencies[i];
                Assert.True(emittedIndex.TryGetValue(dependencyPath, out int dependencyIndex), "Missing emitted dependency: " + dependencyPath);
                Assert.True(dependencyIndex < symbolIndex, dependencyPath + " must be emitted before " + symbol.Path + ".");
            }
        }
    }

    [Fact]
    public void LateRegisteredDependency_IsPromotedBeforeConsumer()
    {
        HlsxStandardLibrarySymbol consumer = Function("Consumer", "Test.Dependency");
        HlsxStandardLibrarySymbol unrelated = Function("Unrelated");
        HlsxStandardLibrarySymbol dependency = Function("Dependency");
        HlsxStandardLibrarySymbol[] symbols = [consumer, unrelated, dependency];

        IReadOnlyList<HlsxStandardLibrarySymbol> ordered = HlsxStandardLibraryTransform.ResolveEmissionOrder(symbols, ["Test.Consumer"]);

        Assert.Equal(2, ordered.Count);
        Assert.Equal("Test.Dependency", ordered[0].Path);
        Assert.Equal("Test.Consumer", ordered[1].Path);
    }

    [Fact]
    public void DiamondDependency_IsEmittedOnce_AndRegistryOrderBreaksSiblingTies()
    {
        HlsxStandardLibrarySymbol root = Function("Root", "Test.Left", "Test.Right");
        HlsxStandardLibrarySymbol right = Function("Right", "Test.Shared");
        HlsxStandardLibrarySymbol shared = Function("Shared");
        HlsxStandardLibrarySymbol left = Function("Left", "Test.Shared");
        HlsxStandardLibrarySymbol[] symbols = [root, right, shared, left];

        IReadOnlyList<HlsxStandardLibrarySymbol> ordered = HlsxStandardLibraryTransform.ResolveEmissionOrder(symbols, ["Test.Root"]);

        Assert.Equal(4, ordered.Count);
        Assert.Equal("Test.Shared", ordered[0].Path);
        Assert.Equal("Test.Right", ordered[1].Path);
        Assert.Equal("Test.Left", ordered[2].Path);
        Assert.Equal("Test.Root", ordered[3].Path);
        Assert.Equal(1, ordered.Count(symbol => symbol.Path == "Test.Shared"));
    }

    [Fact]
    public void RequestedRootOrder_DoesNotChangeUnrelatedRegistryOrder()
    {
        HlsxStandardLibrarySymbol first = Function("First");
        HlsxStandardLibrarySymbol second = Function("Second");
        HlsxStandardLibrarySymbol[] symbols = [first, second];

        IReadOnlyList<HlsxStandardLibrarySymbol> forward = HlsxStandardLibraryTransform.ResolveEmissionOrder(symbols, ["Test.First", "Test.Second"]);
        IReadOnlyList<HlsxStandardLibrarySymbol> reverse = HlsxStandardLibraryTransform.ResolveEmissionOrder(symbols, ["Test.Second", "Test.First"]);

        Assert.True(forward.Select(symbol => symbol.Path).SequenceEqual(["Test.First", "Test.Second"]));
        Assert.True(reverse.Select(symbol => symbol.Path).SequenceEqual(["Test.First", "Test.Second"]));
    }

    [Fact]
    public void ConstantDependency_IsEmittedBeforeFunction_EvenWhenRegisteredLater()
    {
        HlsxStandardLibrarySymbol function = Function("UsesConstant", "Test.Value");
        HlsxStandardLibrarySymbol constant = Constant("Value");
        HlsxStandardLibrarySymbol[] symbols = [function, constant];

        IReadOnlyList<HlsxStandardLibrarySymbol> ordered = HlsxStandardLibraryTransform.ResolveEmissionOrder(symbols, ["Test.UsesConstant"]);

        Assert.Equal(2, ordered.Count);
        Assert.Equal("Test.Value", ordered[0].Path);
        Assert.Equal(HlsxStandardLibrarySymbolKind.Constant, ordered[0].Kind);
        Assert.Equal("Test.UsesConstant", ordered[1].Path);
    }

    [Fact]
    public void CircularDependency_ThrowsBeforeEmission()
    {
        HlsxStandardLibrarySymbol first = Function("First", "Test.Second");
        HlsxStandardLibrarySymbol second = Function("Second", "Test.Third");
        HlsxStandardLibrarySymbol third = Function("Third", "Test.First");
        HlsxStandardLibrarySymbol[] symbols = [first, second, third];

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => HlsxStandardLibraryTransform.ResolveEmissionOrder(symbols, ["Test.First"]));

        Assert.Contains("Circular HLSX standard library dependency", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Test.First", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Test.Second", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Test.Third", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownDependency_ReportsConsumerAndMissingPath()
    {
        HlsxStandardLibrarySymbol consumer = Function("Consumer", "Test.Missing");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => HlsxStandardLibraryTransform.ResolveEmissionOrder([consumer], ["Test.Consumer"]));

        Assert.Contains("Test.Missing", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Test.Consumer", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rewrite_UseOrderDoesNotChangeInjectedPrefix()
    {
        const string firstSource = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float noiseValue = Noise.Fbm(pos.xy);
    float directionValue = Rand.Direction2(pos.x).x;
    return float4(noiseValue + directionValue, 0.0, 0.0, 1.0);
}
""";

        const string secondSource = """
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float directionValue = Rand.Direction2(pos.x).x;
    float noiseValue = Noise.Fbm(pos.xy);
    return float4(noiseValue + directionValue, 0.0, 0.0, 1.0);
}
""";

        string firstRewritten = HlsxStandardLibraryTransform.Rewrite(firstSource);
        string secondRewritten = HlsxStandardLibraryTransform.Rewrite(secondSource);

        string firstPrefix = firstRewritten[..firstRewritten.IndexOf("float4 main", StringComparison.Ordinal)];
        string secondPrefix = secondRewritten[..secondRewritten.IndexOf("float4 main", StringComparison.Ordinal)];

        Assert.Equal(firstPrefix, secondPrefix);
    }

    static HlsxStandardLibrarySymbol Function(string name, params string[] dependencies)
    {
        return new HlsxStandardLibrarySymbol("Test", name, HlsxStandardLibrarySymbolKind.Function, "float Test." + name + "(float value)", "", "float _Test_" + name + "(float value) { return value; }", dependencies);
    }

    static HlsxStandardLibrarySymbol Constant(string name)
    {
        return new HlsxStandardLibrarySymbol("Test", name, HlsxStandardLibrarySymbolKind.Constant, "float Test." + name, "", "static const float _Test_" + name + " = 1.0;");
    }
}
