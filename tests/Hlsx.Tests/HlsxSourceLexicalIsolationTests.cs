using System.Linq;
using System.Text.RegularExpressions;
using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxSourceLexicalIsolationTests
{
    [Fact]
    public void Scanner_ClassifiesEveryNonCodeRegion_AndPreservesOffsets()
    {
        const string source = "float a = Time; // comment Time\n" +
                              "/* block Math.Pi */\n" +
                              "const char* text = \"Rand.Global\";\n" +
                              "char c = 'T';\n" +
                              "#define VALUE Time \\\n" +
                              "    + Time.Dt\n" +
                              "float b = Time.Dt;";

        IReadOnlyList<HlsxSourceSegment> segments = HlsxSourceScanner.Scan(source);
        string masked = HlsxSourceScanner.MaskNonCode(source);

        Assert.Contains(segments, segment => segment.Kind == HlsxSourceSegmentKind.Code);
        Assert.Contains(segments, segment => segment.Kind == HlsxSourceSegmentKind.LineComment);
        Assert.Contains(segments, segment => segment.Kind == HlsxSourceSegmentKind.BlockComment);
        Assert.Contains(segments, segment => segment.Kind == HlsxSourceSegmentKind.StringLiteral);
        Assert.Contains(segments, segment => segment.Kind == HlsxSourceSegmentKind.CharacterLiteral);
        Assert.Contains(segments, segment => segment.Kind == HlsxSourceSegmentKind.Preprocessor);
        Assert.Equal(source.Length, masked.Length);
        Assert.Equal(source.Where(character => character == '\n').Count(), masked.Where(character => character == '\n').Count());
        Assert.Contains("float a = Time", masked, StringComparison.Ordinal);
        Assert.Contains("float b = Time.Dt", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("comment Time", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("Rand.Global", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("#define", masked, StringComparison.Ordinal);
    }

    [Fact]
    public void UsageIndex_IgnoresCommentsLiteralsAndPreprocessorDirectives()
    {
        const string inertSource = @"
// Time Time.Dt Rand.Global Widget.IsHovered Metrics.Cpu.Usage
/* Time.Frame Mouse.HostPosition */
static const char* label = ""Time Rand.Global Metrics.Cpu.Usage"";
#define USE_TIME Time
#define USE_CPU Metrics.Cpu.Usage
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";

        HlsxSourceUsageIndex inert = HlsxSourceUsageIndex.Build(inertSource);
        HlsxSourceUsageIndex active = HlsxSourceUsageIndex.Build(inertSource + "\nfloat value = Time + Metrics.Cpu.Usage;");

        Assert.False(inert.HasAnyReferences);
        Assert.Equal(HlsxRuntimeMetricMask.None, inert.RuntimeMetrics);
        Assert.True(active.ReferencesGlobal(GlobalParamId.Time));
        Assert.True(active.ReferencesGlobal(GlobalParamId.Cpu));
        Assert.Equal(HlsxRuntimeMetricMask.Cpu, active.RuntimeMetrics);
    }

    [Fact]
    public void UsageCleaner_RemovesCBufferContainingPreprocessorDirectives()
    {
        const string source = @"
cbuffer Params : register(b0)
{
#if USE_ANIMATION
    float amount = Time;
#endif
};
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return 0; }";

        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        string cleaned = HlsxSourceUsageCleaner.RemoveNonUsageSource(source);

        Assert.False(usage.ReferencesGlobal(GlobalParamId.Time));
        Assert.DoesNotContain("cbuffer Params", cleaned, StringComparison.Ordinal);
        Assert.DoesNotContain("USE_ANIMATION", cleaned, StringComparison.Ordinal);
    }

    [Fact]
    public void FlatStorageRewrite_RewritesOnlyExecutableCode()
    {
        const string source = @"
// Time Rand.Global
#define SOURCE_TIME Time
static const char* label = ""Time Rand.Global"";
float value = Time + Rand.Global;";

        HlsxBackendSource rewritten = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.Contains("// Time Rand.Global", rewritten.Source, StringComparison.Ordinal);
        Assert.Contains("#define SOURCE_TIME Time", rewritten.Source, StringComparison.Ordinal);
        Assert.Contains("\"Time Rand.Global\"", rewritten.Source, StringComparison.Ordinal);
        Assert.Contains("float value = _time + _randomG;", rewritten.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void StandardLibraryRewrite_RewritesOnlyExecutableCode()
    {
        const string source = @"
// Math.Pi and Noise.Fbm(float2(1, 1))
#define PI_TEXT Math.Pi
static const char* label = ""Math.Pi"";
float value = Math.Pi;";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.Contains("static const float _Math_Pi", rewritten, StringComparison.Ordinal);
        Assert.Contains("// Math.Pi and Noise.Fbm(float2(1, 1))", rewritten, StringComparison.Ordinal);
        Assert.Contains("#define PI_TEXT Math.Pi", rewritten, StringComparison.Ordinal);
        Assert.Contains("\"Math.Pi\"", rewritten, StringComparison.Ordinal);
        Assert.Contains("float value = _Math_Pi;", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void GlobalRewrite_TreatsCommentsAsWhitespace_AndPreservesThem()
    {
        const string source = "float value = Time/* keep time note */.Dt;";

        HlsxBackendSource rewritten = HlsxBackendSourceTransform.ForFlatStorageBackend(source);

        Assert.Equal("float value = _dt/* keep time note */;", rewritten.Source);
        Assert.True(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, "Time.Dt"));
        Assert.True(HlsxSourceUsageIndex.Build(source).ReferencesGlobal(GlobalParamId.Dt));
    }

    [Fact]
    public void StandardLibraryRewrite_TreatsCommentsAsWhitespace_AndPreservesThem()
    {
        const string source = "float value = Math/* keep math note */.Pi;";

        string rewritten = HlsxStandardLibraryTransform.Rewrite(source);

        Assert.Contains("static const float _Math_Pi", rewritten, StringComparison.Ordinal);
        Assert.Contains("float value = _Math_Pi/* keep math note */;", rewritten, StringComparison.Ordinal);
        Assert.DoesNotContain("Math/* keep math note */.Pi", rewritten, StringComparison.Ordinal);
    }

    [Fact]
    public void StringsCharactersAndPreprocessorDirectives_AreHardReferenceBarriers()
    {
        const string source = "float a = Time\"ignored\".Dt;\nfloat b = Math'X'.Pi;\n#define VALUE Time.Dt";

        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, "Time.Dt"));
        Assert.False(HlsxStandardLibraryTransform.ContainsUnrewrittenReferences(source));
        Assert.Equal(source, HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source));
        Assert.Equal(source, HlsxStandardLibraryTransform.Rewrite(source));
    }

    [Fact]
    public void MemberAccessBeforeCommentedIdentifier_IsNotMistakenForEngineValue()
    {
        const string source = "float value = state./* keep member note */Time;";

        Assert.False(HlsxSourceIdentifierRewriter.SourceReferencesPath(source, "Time"));
        Assert.Equal(source, HlsxGlobalPathRewriter.RewriteGlobalsToStorageNames(source));
    }

    [Fact]
    public void CBufferReader_IgnoresCommentedDeclarations_ButReadsAttachedAnnotations()
    {
        const string source = @"
/*
cbuffer Fake : register(b0)
{
    float fakeWholeBuffer = 1.0; // [Range(0, 9)]
}
*/
cbuffer Params : register(b0)
{
    // float fakeLine = 1.0; // [Range(0, 9)]
    /* float fakeBlock = 1.0; */
    float amount = 0.5; // [Range(0, 1)] [Step(0.1)]
};";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        HlsxParameterSnapshot amount = Assert.Single(document.Parameters);

        Assert.Equal("amount", amount.Name);
        Assert.True(amount.HasExplicitRangeHint);
        Assert.Equal(0f, amount.MinValue);
        Assert.Equal(1f, amount.MaxValue);
        Assert.Equal(0.1f, amount.Step);
        Assert.DoesNotContain(document.Parameters, parameter => parameter.Name.StartsWith("fake", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ResourceAndSamplerParsers_IgnoreCommentedDeclarations_ButReadAttachedMetadata()
    {
        const string source = @"
// Texture2D fakeLine : register(t0); // [Media(""Fake"")]
/* Texture2D fakeBlock : register(t1); // [Media(""Fake"")] */
Texture2D realTexture : register(t2); // [Media(""Real Media"")] [Group(Media)]
// SamplerState fakeSampler : register(s0); // [Sampler(Address=Wrap)]
/* SamplerComparisonState fakeComparison : register(s1); */
SamplerState realSampler : register(s2); // [Sampler(Filter=Point, Address=Clamp)]";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        HlsxResourceSnapshot resource = Assert.Single(document.Resources);
        HlsxSamplerDeclaration sampler = Assert.Single(document.Samplers);

        Assert.Equal("realTexture", resource.Name);
        Assert.Equal("Real Media", resource.DisplayName);
        Assert.Equal("Media", resource.Group);
        Assert.Equal("realSampler", sampler.Name);
        Assert.Equal(2, sampler.Slot);
        Assert.Equal(HlsxSamplerFilter.Point, sampler.Settings.Filter);
        Assert.Equal(HlsxSamplerAddressMode.Clamp, sampler.Settings.AddressU);
    }

    [Fact]
    public void DeclarationFinder_IgnoresFakeDeclarationsInsideNonCodeRegions()
    {
        const string source = @"
// float amount = 9.0;
static const char* text = ""float amount = 8.0;"";
#define DECLARE_AMOUNT float amount = 7.0
cbuffer Params : register(b0)
{
    float amount = 0.5;
};";

        int expected = source.LastIndexOf("float amount", StringComparison.Ordinal);

        Assert.Equal(expected, HlsxSourceDeclarationFinder.FindParameterDeclarationIndex(source, "amount"));
        Assert.Equal(expected + "float ".Length, HlsxSourceDeclarationFinder.FindNameIndex(source, "amount"));
    }

    [Fact]
    public void RuntimeCBufferInjector_IgnoresCommentedAndPreprocessorDeclarations()
    {
        const string source = @"
// cbuffer FakeGlobals : register(b1) { float _time; }
#define FAKE_GLOBAL_BUFFER cbuffer FakeGlobals : register(b1)
float4 main(float4 pos : SV_POSITION) : SV_TARGET { return Time; }";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);

        string injected = HlsxRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(source, usage);
        int registerCount = Regex.Matches(injected, @"register\s*\(\s*b1\s*\)", RegexOptions.IgnoreCase).Count;

        Assert.Equal(3, registerCount);
        Assert.Contains("_time", injected, StringComparison.Ordinal);
    }

    [Fact]
    public void ResourceAnnotationUpdater_SkipsCommentedOutTargetDeclaration()
    {
        const string source = @"
// Texture2D mediaTexture : register(t0); // [Media(""Wrong"")]
Texture2D mediaTexture : register(t0);";

        string updated = ShaderResourceAnnotationUpdater.SetMediaAnnotation(source, "mediaTexture", 0, "Correct", "");
        string[] lines = updated.Replace("\r\n", "\n").Split('\n');

        Assert.Equal("// Texture2D mediaTexture : register(t0); // [Media(\"Wrong\")]", lines[1]);
        Assert.Contains("Texture2D mediaTexture : register(t0); // [Media(\"Correct\")] [Group(Media)]", updated, StringComparison.Ordinal);
    }

    [Fact]
    public void SourceText_DoesNotTreatCommentMarkersInsideStringsAsComments()
    {
        const string source = "static const char* value = \"// not a comment\"; // real comment";

        HlsxSourceText.SplitCodeAndCommentText(source, out string code, out string comment);

        Assert.Equal("static const char* value = \"// not a comment\"; ", code);
        Assert.Equal("real comment", comment);
    }

    [Fact]
    public void StandaloneAnnotationComments_DoNotApplyToLaterParameters()
    {
        const string source = @"
cbuffer Params : register(b0)
{
    // [Range(0, 100)] [Color] [Hide]
    float amount = 0.5;
};";

        HlsxParameterSnapshot parameter = Assert.Single(HlsxDocumentAnalyzer.Analyze(source).Parameters);

        Assert.False(parameter.HasExplicitRangeHint);
        Assert.False(parameter.IsColor);
        Assert.False(parameter.Hidden);
    }

    [Fact]
    public void AnnotationDiagnostics_PointToTheRealDeclaration_NotAnEarlierCommentedCopy()
    {
        const string source = @"
// float amount = 0.5; // [Range(nope)]
cbuffer Params : register(b0)
{
    float amount = 0.5; // [Range(nope)]
};";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);
        HlsxDiagnostic diagnostic = Assert.Single(document.Diagnostics.Where(item => item.Code == HlsxDiagnosticCodes.InvalidRangeAnnotation));

        Assert.Equal(source.LastIndexOf("[Range", StringComparison.Ordinal), diagnostic.StartIndex);
    }

    [Fact]
    public void InvalidAnnotationsInsideCommentedDeclarations_DoNotProduceDiagnostics()
    {
        const string source = @"
cbuffer Params : register(b0)
{
    // float fake = 0.0; // [Range(nope)]
    /* float otherFake = 0.0; // [HideIf(%%%)] */
    float real = 0.0;
};";

        HlsxDocument document = HlsxDocumentAnalyzer.Analyze(source);

        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidRangeAnnotation);
        Assert.DoesNotContain(document.Diagnostics, diagnostic => diagnostic.Code == HlsxDiagnosticCodes.InvalidHideIfAnnotation);
    }
}