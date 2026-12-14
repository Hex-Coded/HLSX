using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Materials;
using Hlsx.Language.Multipass;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Hlsx.Language.Vertex;
using Xunit;
namespace Hlsx.Tests;
public sealed class HlsxSlangSyntaxToleranceTests
{
    [Fact]
    public void Analyzer_TreatsSlangOwnedDeclarationsAsOrdinarySource()
    {
        const string source = """
interface IScale
{
    static float Apply(float value);
}
interface IAdvancedScale : IScale
{
    static float Bias();
}
struct DoubleScale : IAdvancedScale
{
    static float Apply(float value) { return value * 2.0; }
    static float Bias() { return 0.125; }
}
struct Box<T>
{
    T value;
}
typealias Scalar = float;
Scalar ApplyScale<T>(Scalar value) where T : IScale
{
    return T.Apply(value);
}
extension<T> Box<T> where T : IScale
{
    float ExtensionMarker() { return 1.0; }
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    Box<Box<float>> nested;
    return float4(ApplyScale<DoubleScale>(0.25), 0.25, 0.75, 1.0);
}
""";
        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.False(document.HasErrors);
        Assert.Empty(document.Parameters);
        Assert.Empty(document.Resources);
        Assert.Empty(document.Samplers);
        Assert.Same(HlsxPassGraph.Empty, document.PassGraph);
    }
    [Fact]
    public void HlsxTransforms_PreserveSlangOwnedSyntaxWhileLoweringAmbientValues()
    {
        const string source = """
interface IScale
{
    static float Apply(float value);
}
struct DoubleScale : IScale
{
    static float Apply(float value) { return value * 2.0; }
}
struct Box<T>
{
    T value;
}
typealias Scalar = float;
Scalar ApplyScale<T>(Scalar value) where T : IScale
{
    return T.Apply(value);
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    Box<Box<float>> nested;
    Scalar value = ApplyScale<DoubleScale>(Time);
    float odd = Math.IsOdd(floor(pos.x));
    return float4(value, odd, 0.0, 1.0);
}
""";
        string standardLibrarySource = HlsxStandardLibraryTransform.Rewrite(source);
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(standardLibrarySource);
        string rewritten = backend.Source;
        Assert.Contains("interface IScale", rewritten, StringComparison.Ordinal);
        Assert.Contains("struct Box<T>", rewritten, StringComparison.Ordinal);
        Assert.Contains("Box<Box<float>>", rewritten, StringComparison.Ordinal);
        Assert.Contains("ApplyScale<T>", rewritten, StringComparison.Ordinal);
        Assert.Contains("where T : IScale", rewritten, StringComparison.Ordinal);
        Assert.Contains("typealias Scalar = float", rewritten, StringComparison.Ordinal);
        Assert.Contains("_time", rewritten, StringComparison.Ordinal);
        Assert.Contains("_Math_IsOdd", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Math.IsOdd", rewritten, StringComparison.Ordinal);
    }
    [Fact]
    public void UsageIndex_FindsAmbientReferencesInsideSlangGenericBodies()
    {
        const string source = """
interface IValue
{
    static float Read();
}
struct AmbientValue : IValue
{
    static float Read() { return 0.0; }
}
float ReadAmbient<T>() where T : IValue
{
    return Time + Metrics.Cpu.Usage + Mouse.UV.x;
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(ReadAmbient<AmbientValue>(), 0.0, 0.0, 1.0);
}
""";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.True(usage.ReferencesGlobal(GlobalParamId.Cpu));
        Assert.True(usage.ReferencesDraw(DrawParamId.MouseUV));
        Assert.True((usage.RuntimeMetrics & HlsxRuntimeMetricMask.Cpu) != 0);
    }
    [Fact]
    public void PassAndVertexParsers_IgnoreSlangIdentifiersWithoutHlsxAnnotations()
    {
        const string source = """
interface Pass
{
    static float Apply(float value);
}
struct PassTexture<T>
{
    T value;
}
struct Vertex<T>
{
    T value;
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(0.25, 0.5, 0.75, 1.0);
}
""";
        HlsxPassGraph passGraph = HlsxPassGraphParser.Parse(source);
        HlsxVertexDeclaration? vertex = HlsxVertexDeclarationParser.Parse(source);
        Assert.Same(HlsxPassGraph.Empty, passGraph);
        Assert.Null(vertex);
    }
    [Fact]
    public void Scanner_LeavesSlangGenericSyntaxExecutableAndMasksOnlyInertRegions()
    {
        const string source = """
static const char* label = "Vertex Math.IsOdd";
#define FAKE_PASS Pass
interface IScale
{
    static float Apply(float value);
}
struct Box<T>
{
    T value;
}
typealias Scalar = float;
float ApplyScale<T>(float value) where T : IScale
{
    Box<Box<float>> nested;
    return T.Apply(value);
}
extension<T> Box<T> where T : IScale
{
    float ExtensionMarker() { return 1.0; }
}
""";
        string codeOnly = HlsxSourceScanner.MaskNonCode(source);
        Assert.Equal(source.Length, codeOnly.Length);
        Assert.Contains("interface IScale", codeOnly, StringComparison.Ordinal);
        Assert.Contains("Box<Box<float>>", codeOnly, StringComparison.Ordinal);
        Assert.Contains("where T : IScale", codeOnly, StringComparison.Ordinal);
        Assert.Contains("typealias Scalar = float", codeOnly, StringComparison.Ordinal);
        Assert.Contains("extension<T> Box<T>", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("Metrics.Cpu.Usage", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("Vertex Math.IsOdd", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("#define FAKE_PASS", codeOnly, StringComparison.Ordinal);
    }
    [Fact]
    public void DeclarationFinder_PrefersB0ParameterOverSlangNestedAndFunctionDecoys()
    {
        const string source = """
struct Settings<T>
{
    float amount;
    T value;
}

float ReadAmount(float amount)
{
    return amount;
}

cbuffer ShaderParams : register(b0)
{
    float amount;
    float offset;
}
""";

        int expected = source.LastIndexOf("float amount;", StringComparison.Ordinal);

        Assert.Equal(expected, HlsxSourceDeclarationFinder.FindParameterDeclarationIndex(source, "amount"));
        Assert.Equal(source.IndexOf("float offset;", StringComparison.Ordinal), HlsxSourceDeclarationFinder.FindParameterDeclarationIndex(source, "offset"));
    }

    [Fact]
    public void DeclarationFinder_IgnoresSlangNestedAndFunctionResourceDecoys()
    {
        const string source = """
struct ResourceHolder<T>
{
    Texture2D<float4> texture;
    T value;
}

float4 ReadTexture(Texture2D<float4> texture, float2 uv)
{
    return texture.Load(int3(0, 0, 0));
}

Texture2D<float4> texture;
Texture2D<float4> actualTexture : register(t4);
""";

        int expectedTexture = source.LastIndexOf("Texture2D<float4> texture;", StringComparison.Ordinal);
        int expectedActual = source.IndexOf("Texture2D<float4> actualTexture", StringComparison.Ordinal);

        Assert.Equal(expectedTexture, HlsxSourceDeclarationFinder.FindResourceDeclarationIndex(source, "texture"));
        Assert.Equal(expectedActual, HlsxSourceDeclarationFinder.FindResourceDeclarationIndex(source, "actualTexture"));
        Assert.True(HlsxSourceDeclarationFinder.FindTextureRegisterIndex(source, 4) >= expectedActual);
    }

    [Fact]
    public void DeclarationCleaner_RemovesWholeCBufferWhenSlangNestedTypesContainBraces()
    {
        const string source = """
struct Outside
{
    float keep;
}

cbuffer Globals : register(b1)
{
    struct Nested
    {
        float value;
    } nested;

    /* inert braces must not affect balancing: } { */
    float afterNested;
};

interface IKeep
{
    float Read();
}

cbuffer Secondary : register(b3)
{
    float secondValue;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    Outside value;
    value.keep = 1.0;
    return float4(value.keep, 0.0, 0.0, 1.0);
}
""";

        string cleaned = HlsxSourceUsageCleaner.RemoveDeclarations(source);

        Assert.Contains("struct Outside", cleaned, StringComparison.Ordinal);
        Assert.Contains("interface IKeep", cleaned, StringComparison.Ordinal);
        Assert.Contains("float4 main", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("cbuffer Globals", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("struct Nested", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("afterNested", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("cbuffer Secondary", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("secondValue", cleaned, StringComparison.Ordinal);
    }

    [Fact]
    public void Scanner_TreatsSlangRawStringsAsSingleInertRegions()
    {
        const string source = """
String plain = R"(Math.IsOdd Metrics.Cpu.Usage \" quoted)";
String custom = R"hlsx(
Texture2D<float4> fakeTexture : register(t7);
SamplerState fakeSampler : register(s7);
cbuffer Fake : register(b7) { float Time; };
#define FAKE_PASS Pass
// Mouse.UV
"quoted text"
)hlsx";
float live = Time;
""";

        string codeOnly = HlsxSourceScanner.MaskNonCode(source);

        Assert.Equal(source.Length, codeOnly.Length);
        Assert.DoesNotContain("Math.IsOdd", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("Metrics.Cpu.Usage", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("fakeTexture", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("fakeSampler", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("cbuffer Fake", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("#define FAKE_PASS", codeOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("Mouse.UV", codeOnly, StringComparison.Ordinal);
        Assert.Contains("float live = Time;", codeOnly, StringComparison.Ordinal);
    }

    [Fact]
    public void HlsxTransforms_IgnoreHlsxLookingTextInsideSlangRawStrings()
    {
        const string source = """
String diagnostic = R"hlsx(
"quoted text"
Math.IsOdd(1.0)
Metrics.Cpu.Usage
Mouse.UV
Texture2D<float4> fakeTexture : register(t7);
SamplerState fakeSampler : register(s7);
)hlsx";
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(Time, 0.0, 0.0, 1.0);
}
""";

        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.False(usage.ReferencesGlobal(GlobalParamId.Cpu));
        Assert.False(usage.ReferencesDraw(DrawParamId.MouseUV));

        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, "Metrics.Cpu.Usage"));
        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, "Mouse.UV"));
        Assert.Equal(source, HlsxSourceUsageCleaner.RemoveResourceDeclarations(source));
        Assert.Equal(source, HlsxSourceUsageCleaner.RemoveSamplerDeclarations(source));

        string standardLibrarySource = HlsxStandardLibraryTransform.Rewrite(source);
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(standardLibrarySource);

        Assert.Contains("Math.IsOdd(1.0)", backend.Source, StringComparison.Ordinal);
        Assert.Contains("Metrics.Cpu.Usage", backend.Source, StringComparison.Ordinal);
        Assert.Contains("Mouse.UV", backend.Source, StringComparison.Ordinal);
        Assert.Contains("Texture2D<float4> fakeTexture : register(t7);", backend.Source, StringComparison.Ordinal);
        Assert.Contains("SamplerState fakeSampler : register(s7);", backend.Source, StringComparison.Ordinal);
        Assert.Contains("_time", backend.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void HlsxTransforms_PreserveSlangOperatorOverloadsWhileLoweringAmbientValues()
    {
        const string source = """
struct ValueBox
{
    float Value;
}
ValueBox operator+(ValueBox lhs, ValueBox rhs)
{
    ValueBox result;
    result.Value = lhs.Value + rhs.Value;
    return result;
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    ValueBox lhs;
    lhs.Value = Time;
    ValueBox rhs;
    rhs.Value = Math.IsOdd(floor(pos.x));
    ValueBox sum = lhs + rhs;
    return float4(sum.Value, 0.0, 0.0, 1.0);
}
""";
        string standardLibrarySource = HlsxStandardLibraryTransform.Rewrite(source);
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(standardLibrarySource);
        Assert.Contains("ValueBox operator+", backend.Source, StringComparison.Ordinal);
        Assert.Contains("lhs + rhs", backend.Source, StringComparison.Ordinal);
        Assert.Contains("_time", backend.Source, StringComparison.Ordinal);
        Assert.Contains("_Math_IsOdd", backend.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("Math.IsOdd", backend.Source, StringComparison.Ordinal);
    }
    [Fact]
    public void AnnotationDiagnostics_IgnoreNestedSlangResourceAnnotations()
    {
        const string source = """
struct NestedBindings<T>
{
    Texture2D<float4> nestedTexture : register(t7); // [Media("")]
    T value;
}

extension<T> NestedBindings<T>
{
    Texture2D<float4> extensionTexture : register(t8); // [AudioTexture("")]
}

float4 ReadNested()
{
    Texture2D<float4> localTexture : register(t9); // [LiveAudio("")]
    return float4(0.0, 0.0, 0.0, 1.0);
}

Texture2D<float4> realTexture : register(t2); // [Media("Real")]
""";

        List<Hlsx.Language.Diagnostics.HlsxDiagnostic> diagnostics = [];
        Hlsx.Language.Diagnostics.HlsxAnnotationDiagnostics.Validate(source, diagnostics);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void AnnotationDiagnostics_StillValidateTopLevelMaterialResources()
    {
        const string source = """
struct NestedBindings
{
    Texture2D<float4> nestedTexture : register(t7); // [Media("")]
}

Texture2D<float4> realTexture : register(t2); // [Media("")]
""";

        List<Hlsx.Language.Diagnostics.HlsxDiagnostic> diagnostics = [];
        Hlsx.Language.Diagnostics.HlsxAnnotationDiagnostics.Validate(source, diagnostics);

        Assert.Single(diagnostics);
    }

    [Fact]
    public void MaterialParsers_OnlyOwnTopLevelExplicitBindings()
    {
        const string source = """
struct NestedBindings<T>
{
    Texture2D<float4> nestedTexture : register(t7); // [Media]
    SamplerState nestedSampler : register(s7); // [Sampler(Filter=Point)]
    T value;
}

extension<T> NestedBindings<T>
{
    Texture2D<float4> extensionTexture : register(t8); // [Media]
    SamplerState extensionSampler : register(s8); // [Sampler(Filter=Linear)]
}

float4 ReadNested()
{
    Texture2D<float4> localTexture : register(t9); // [Media]
    SamplerState localSampler : register(s9); // [Sampler(Filter=Point)]
    return float4(0.0, 0.0, 0.0, 1.0);
}

Texture2D<float4> realTexture : register(t2); // [Media]
SamplerState realSampler : register(s3); // [Sampler(Filter=Linear)]
""";

        IReadOnlyList<ShaderResourceDeclaration> resources = ShaderResourceParser.Parse(source);
        IReadOnlyList<HlsxSamplerDeclaration> samplers = HlsxSamplerParser.Parse(source);

        ShaderResourceDeclaration resource = Assert.Single(resources);
        Assert.Equal("realTexture", resource.Name);
        Assert.Equal(2, resource.Slot);

        HlsxSamplerDeclaration sampler = Assert.Single(samplers);
        Assert.Equal("realSampler", sampler.Name);
        Assert.Equal(3, sampler.Slot);
    }

    [Fact]
    public void MaterialParserScopeCheck_IgnoresNestingTokensInsideInertRegions()
    {
        const string source = """
String fake = R"hlsx(
{
    Texture2D<float4> fakeTexture : register(t6); // [Media]
    SamplerState fakeSampler : register(s6); // [Sampler(Filter=Point)]
}
)hlsx";

/* { ( [ */
Texture2D<float4> realTexture : register(t4); // [Media]
SamplerState realSampler : register(s5); // [Sampler(Filter=Point)]
/* ] ) } */
""";

        IReadOnlyList<ShaderResourceDeclaration> resources = ShaderResourceParser.Parse(source);
        IReadOnlyList<HlsxSamplerDeclaration> samplers = HlsxSamplerParser.Parse(source);

        ShaderResourceDeclaration resource = Assert.Single(resources);
        Assert.Equal("realTexture", resource.Name);
        Assert.Equal(4, resource.Slot);

        HlsxSamplerDeclaration sampler = Assert.Single(samplers);
        Assert.Equal("realSampler", sampler.Name);
        Assert.Equal(5, sampler.Slot);
    }

    [Fact]
    public void StandardLibraryAndBackendTransforms_PreserveSlang2026TupleSyntax()
    {
        const string source = """
float2 Build()
{
    float2 vectorCandidate = (1.0, 2.0);
    Tuple<int, float> tupleValue = (1, 2.0);
    float parity = Math.IsOdd(3.0);
    return vectorCandidate * parity;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(Build(), Time, 1.0);
}
""";

        string standardLibrarySource = HlsxStandardLibraryTransform.Rewrite(source);
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(standardLibrarySource);

        Assert.Contains("float2 vectorCandidate = (1.0, 2.0);", backend.Source, StringComparison.Ordinal);
        Assert.Contains("Tuple<int, float> tupleValue = (1, 2.0);", backend.Source, StringComparison.Ordinal);
        Assert.Contains("_Math_IsOdd", backend.Source, StringComparison.Ordinal);
        Assert.Contains("_time", backend.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("float2 vectorCandidate = float2(1.0, 2.0);", backend.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void ResourceAndSamplerScanners_DoNotMistakeSlangGenericTypesForHlsxBindings()
    {
        const string source = """
typealias SampleTexture = Texture2D<float4>;
struct Holder<T>
{
    T value;
}
struct GenericBindings<TTexture, TSampler>
{
    TTexture texture;
    TSampler sampler;
}
Texture2D<float4> plainTexture;
SamplerState realSampler : register(s2);
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    return float4(0.25, 0.5, 0.75, 1.0);
}
""";
        IReadOnlyList<ShaderResourceDeclaration> resources = ShaderResourceParser.Parse(source);
        IReadOnlyList<HlsxSamplerDeclaration> samplers = HlsxSamplerParser.Parse(source);
        Assert.Empty(resources);
        HlsxSamplerDeclaration sampler = Assert.Single(samplers);
        Assert.Equal("realSampler", sampler.Name);
        Assert.Equal(2, sampler.Slot);
        Assert.True(HlsxSourceDeclarationFinder.FindResourceDeclarationIndex(source, "plainTexture") >= 0);
    }

    [Fact]
    public void NamespacePropertyOptionalAndSubscriptSyntax_SurvivesHlsxAnalysisAndTransforms()
    {
        const string source = """
namespace User.Tools
{
    struct SampleBuffer
    {
        float values[4];

        property float First
        {
            get { return values[0] + Time; }
            set(float value) { values[0] = value; }
        }

        __subscript(int index) -> float
        {
            get { return values[index] + (Math.IsOdd(index) ? 1.0 : 0.0); }
            set { values[index] = newValue; }
        }
    }

    Optional<float> TryRead(bool enabled)
    {
        if(enabled)
            return Time;
        return none;
    }
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    User.Tools.SampleBuffer buffer;
    buffer[0] = 0.25;
    Optional<float> value = User.Tools.TryRead(true);
    return float4(buffer.First, value.value, 0.0, 1.0);
}
""";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        Assert.False(document.HasErrors);

        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        Assert.True(usage.ReferencesGlobal(GlobalParamId.Time));

        string standardLibrarySource = HlsxStandardLibraryTransform.Rewrite(source);
        HlsxBackendSource backend = HlsxBackendSourceTransform.ForFlatStorageBackend(standardLibrarySource);
        string rewritten = backend.Source;

        Assert.Contains("namespace User.Tools", rewritten, StringComparison.Ordinal);
        Assert.Contains("property float First", rewritten, StringComparison.Ordinal);
        Assert.Contains("Optional<float> TryRead", rewritten, StringComparison.Ordinal);
        Assert.Contains("__subscript(int index) -> float", rewritten, StringComparison.Ordinal);
        Assert.Contains("return none;", rewritten, StringComparison.Ordinal);
        Assert.Contains("_Math_IsOdd", rewritten, StringComparison.Ordinal);
        Assert.Contains("_time", rewritten, StringComparison.Ordinal);
    }

}
