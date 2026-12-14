using Hlsx.Language.Analysis;
using Hlsx.Language.AutoParams;
using Hlsx.Language.Compilation.WebGl;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.Text;
using Xunit;

namespace Hlsx.Tests;

public sealed class HlsxLanguageAnalysisTests
{
    [Theory]
    [InlineData("float2(1, 2), Pair<float, int>, values[indices[0, 1]],", 4)]
    [InlineData(",value,,", 4)]
    [InlineData("", 1)]
    [InlineData("value), other", 2)]
    public void TopLevelFindAndSplitAgreeOnDelimiterBoundaries(string source, int count)
    {
        IReadOnlyList<string> parts = HlsxTextStructure.SplitTopLevel(source, ',');

        Assert.Equal(count, parts.Count);
        Assert.Equal(source, string.Join(",", parts));
        Assert.Equal(count > 1 ? parts[0].Length : -1, HlsxTextStructure.FindTopLevel(source, ','));
    }

    [Fact]
    public void DeclarationPresenceDoesNotImplyAnExactVisibleNumericType()
    {
        const string source = "{ float value = 0; { int value = 1; CustomType item; float inside = 0; } value; }";
        int inner = source.IndexOf("float inside", StringComparison.Ordinal);
        int outer = source.LastIndexOf("value;", StringComparison.Ordinal);
        int bodyClose = source.Length - 1;

        Assert.True(HlsxSourceExactTypeFacts.TryInferExpressionType("value", source, inner, [], 0, bodyClose, out string innerType));
        Assert.Equal("int", innerType);
        Assert.True(HlsxSourceExactTypeFacts.TryInferExpressionType("value", source, outer, [], 0, bodyClose, out string outerType));
        Assert.Equal("float", outerType);
        Assert.True(HlsxSourceValueDeclarationFacts.IsDeclaredBefore(source, outer, [], 0, bodyClose, "item"));
        Assert.False(HlsxSourceExactTypeFacts.TryInferExpressionType("item", source, outer, [], 0, bodyClose, out _));
        Assert.True(HlsxSourceValueDeclarationFacts.IsDeclaredBefore(source, outer, [], 0, bodyClose, "inside"));
        Assert.False(HlsxSourceExactTypeFacts.TryInferExpressionType("inside", source, outer, [], 0, bodyClose, out _));
    }

    [Fact]
    public void ForInitializerRemainsVisibleToConservativeDeclarationDetection()
    {
        const string source = "{ for(int index = 0; index < 3; index++) { index; } }";
        int position = source.LastIndexOf("index;", StringComparison.Ordinal);

        Assert.True(HlsxSourceValueDeclarationFacts.IsDeclaredBefore(source, position, [], 0, source.Length - 1, "index"));
        Assert.False(HlsxSourceExactTypeFacts.TryInferExpressionType("index", source, position, [], 0, source.Length - 1, out _));
    }

    [Fact]
    public void DeclarationValidationPreservesWarningOrderAndSourceLocations()
    {
        const string source = "cbuffer Params : register(b0)\n{\n    float amount = 1.0;\n};\nTexture2D realTexture : register(t2); // [Media(\"Real Media\")] [Group(Media)]";
        var parameters = HlsxSourceParameterReflector.ReflectParameters(source);
        var parameter = Assert.Single(parameters);
        var resource = Assert.Single(ShaderResourceParser.GetOrParse(source));
        var declarations = HlsxSourceDeclarationIndex.Build(source);
        List<HlsxDiagnostic> diagnostics = [];

        HlsxDocumentDeclarationValidator.ValidateParameters(source, [parameter, parameter], declarations, diagnostics);
        HlsxDocumentDeclarationValidator.ValidateResources(source, [resource, resource], declarations, diagnostics);

        Assert.Equal(new[] { HlsxDiagnosticCodes.DuplicateParameterName, HlsxDiagnosticCodes.DuplicateResourceName, HlsxDiagnosticCodes.DuplicateResourceSlot }, diagnostics.Select(diagnostic => diagnostic.Code));
        Assert.All(diagnostics, diagnostic => Assert.Equal(HlsxDiagnosticSeverity.Warning, diagnostic.Severity));
        Assert.Equal(declarations.FindParameterNameIndex("amount"), diagnostics[0].StartIndex);
        Assert.Equal(declarations.FindResourceDeclarationIndex("realTexture"), diagnostics[1].StartIndex);
        Assert.Equal(declarations.FindTextureRegisterIndex(2), diagnostics[2].StartIndex);
        Assert.Equal(new[] { "amount", "realTexture", "t2" }, diagnostics.Select(diagnostic => diagnostic.TargetName));
    }

    [Fact]
    public void WebGlBufferInjectionPreservesFieldOrderAndExistingBuffers()
    {
        const string source = "float value = Time + Time.Dt;";
        HlsxSourceUsageIndex usage = HlsxSourceUsageIndex.Build(source);
        var fields = ShaderGlobalParamRegistry.StorageSpecs.Where(spec => usage.ReferencesGlobal(spec.Id)).ToArray();
        Assert.NotEmpty(fields);
        string newline = Environment.NewLine;
        string expected = $"cbuffer {HlsxConventions.CBuffer.GlobalName} : register(b{HlsxConventions.CBuffer.GlobalRegister}){newline}{{{newline}" + string.Concat(fields.Select(spec => $"    {spec.HlslType} {spec.Name};{newline}")) + $"}};{newline}{newline}{source}";

        string injected = HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(source, usage);
        Assert.Equal(expected, injected);
        Assert.Equal(injected, HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(injected, usage));
        Assert.Equal(source, HlsxWebGlRuntimeCBufferInjector.InjectMissingRuntimeCBuffers(source, HlsxSourceUsageIndex.Empty));
    }

    [Fact]
    public void TextLoweringReadsFontAndLayoutFromTheSameMaterialDeclaration()
    {
        const string source = "cbuffer Params : register(b0)\n{\n    string label = \"Hello\"; // [FontFamily(\"Segoe UI\")] [LetterSpacing(0.25)] [LineHeight(1.5)]\n    float size = 24.0;\n};\nfloat2 Measure() { return Text.Measure(label, size); }";

        HlsxTextPlan plan = HlsxTextPlan.Create(source);
        var request = Assert.Single(plan.Requests);

        Assert.Equal("Hello", request.Content.DefaultValue);
        Assert.Equal("label", request.Content.ParameterName);
        Assert.Equal("Segoe UI", request.FontFamily.DefaultValue);
        Assert.Equal(new HlsxTextLayoutOptions(0.25f, 1.5f, HlsxTextAlignment.Left, 0f, HlsxTextDirection.Horizontal), request.Layout);
        Assert.Contains("HlsxTextMeasure(0u,", plan.Source, StringComparison.Ordinal);
        Assert.Contains("float size = 24.0;", plan.Source, StringComparison.Ordinal);
        Assert.Equal(source.Count(character => character == '\n'), plan.Source.Count(character => character == '\n'));
    }
}
