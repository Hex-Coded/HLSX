using Hlsx.Language.Editor.Intellisense;
using Xunit;

namespace Hlsx.Tests.Editor;

public sealed class HlsxEditorIntellisenseServiceTests
{
    readonly HlsxEditorIntellisenseService _service = new();

    [Fact]
    public void RootCompletion_ContainsHlslSlangAndHlsxOwnedSymbols()
    {
        HlsxCompletionResult result = _service.GetCompletions("", 0);

        Assert.Contains(result.Items, item => item.Text == "float4" && item.Language == "hlsl");
        Assert.Contains(result.Items, item => item.Text == "typealias" && item.Language == "slang");
        Assert.Contains(result.Items, item => item.Text == "namespace" && item.Language == "slang");
        Assert.Contains(result.Items, item => item.Text == "__subscript" && item.Language == "slang");
        Assert.Contains(result.Items, item => item.Text == "Optional" && item.Language == "slang" && item.Kind == HlsxCompletionKind.Type);
        Assert.Contains(result.Items, item => item.Text == "none" && item.Language == "slang");
        Assert.Contains(result.Items, item => item.Text == "Math" && item.Language == "hlsx");
        Assert.Contains(result.Items, item => item.Text == "Warp" && item.Language == "hlsx");
        Assert.Contains(result.Items, item => item.Text == "WorleyResult" && item.Language == "hlsx" && item.Kind == HlsxCompletionKind.Type);
        Assert.DoesNotContain(result.Items, item => item.Text == "UVCell" && item.Language == "hlsx");
        Assert.Contains(result.Items, item => item.Text == "Time" && item.Language == "hlsx");
    }

    [Fact]
    public void StandardLibraryMemberCompletion_UsesCanonicalRegistry()
    {
        const string source = "float x = Math.";
        HlsxCompletionResult result = _service.GetCompletions(source, source.Length);

        Assert.Contains(result.Items, item => item.Text == "IsOdd" && item.Language == "hlsx");
    }

    [Fact]
    public void WarpMemberCompletion_UsesCanonicalRegistry()
    {
        const string source = "float2 uv = Warp.";
        HlsxCompletionResult result = _service.GetCompletions(source, source.Length);

        Assert.Contains(result.Items, item => item.Text == "PerspectiveFloor" && item.Language == "hlsx");
        Assert.Contains(result.Items, item => item.Text == "Kaleidoscope" && item.Language == "hlsx");
    }

    [Fact]
    public void AudioMemberCompletion_IncludesValuesAndFunctions()
    {
        const string source = "float x = Audio.";
        HlsxCompletionResult result = _service.GetCompletions(source, source.Length);

        Assert.Contains(result.Items, item => item.Text == "Bar" && item.Kind == HlsxCompletionKind.Function);
        Assert.Contains(result.Items, item => item.Text == "Available" && item.Kind == HlsxCompletionKind.Variable);
    }

    [Fact]
    public void AttributeCompletion_UsesHlsxMetadataCatalog()
    {
        const string source = "float amount = 0.5; // [Ran";
        HlsxCompletionResult result = _service.GetCompletions(source, source.Length);

        HlsxCompletionItem range = Assert.Single(result.Items.Where(item => item.Text == "Range"));
        Assert.Equal("hlsx", range.Language);
        Assert.Equal("Range(|cursor|)]", range.InsertText);
    }

    [Fact]
    public void ModernSlangSourceSymbols_DoNotBreakCompletionScanning()
    {
        const string source = """
struct ValueBox<T>
{
    T Value;
}

typealias Scalar = float;

float ApplyScale<T>(T value) where T : IScale
{
    return 1.0;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    ValueBox<float> box;
    Sc
}
""";
        int caret = source.LastIndexOf("Sc", StringComparison.Ordinal) + 2;
        HlsxCompletionResult result = _service.GetCompletions(source, caret);

        Assert.Contains(result.Items, item => item.Text == "Scalar" && item.Kind == HlsxCompletionKind.Type);
    }


    [Fact]
    public void GeneratedAuthoringTypeParameter_ProvidesCanonicalMembers()
    {
        const string source = "float4 main(PixelData pixel) : SV_TARGET { return pixel.";
        HlsxCompletionResult result = _service.GetCompletions(source, source.Length);

        Assert.Contains(result.Items, item => item.Text == "UV" && item.Language == "hlsx" && item.Kind == HlsxCompletionKind.Field);
        Assert.Contains(result.Items, item => item.Text == "InstanceIndex01" && item.Language == "hlsx");
    }

    [Fact]
    public void GenericStructVariable_ProvidesSourceFieldCompletion()
    {
        const string source = """
struct ValueBox<T>
{
    T Value;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    ValueBox<float> box;
    return float4(box.
}
""";
        HlsxCompletionResult result = _service.GetCompletions(source, source.LastIndexOf("box.", StringComparison.Ordinal) + 4);

        HlsxCompletionItem value = Assert.Single(result.Items.Where(item => item.Text == "Value"));
        Assert.Equal("source", value.Language);
        Assert.Equal("float Value", value.Signature);
    }

    [Fact]
    public void NestedGenericStructMember_ResolvesConcreteNestedType()
    {
        const string source = """
struct ValueBox<T>
{
    T Value;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    ValueBox<ValueBox<float>> outer;
    return float4(outer.Value.
}
""";
        HlsxCompletionResult result = _service.GetCompletions(source, source.LastIndexOf("outer.Value.", StringComparison.Ordinal) + "outer.Value.".Length);

        HlsxCompletionItem value = Assert.Single(result.Items.Where(item => item.Text == "Value"));
        Assert.Equal("float Value", value.Signature);
    }

    [Fact]
    public void GenericUserFunctionSignatureHelp_PreservesGenericDeclaration()
    {
        const string source = """
interface IScale { }
float ApplyScale<T>(T value) where T : IScale
{
    return 1.0;
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float x = ApplyScale<float>(1.0,
}
""";
        HlsxSignatureHelpResult? result = _service.GetSignatureHelp(source, source.LastIndexOf(',') + 1);

        Assert.NotNull(result);
        Assert.Equal("ApplyScale", result!.FunctionName);
        Assert.Equal(1, result.ArgumentIndex);
        Assert.Contains(result.Signatures, signature => signature.Contains("ApplyScale<T>", StringComparison.Ordinal));
    }

    [Fact]
    public void SignatureHelp_IgnoresCommasInsideCommentsAndStrings()
    {
        const string source = "Math.Remap(1 /* , */, \"a,b\",";
        HlsxSignatureHelpResult? result = _service.GetSignatureHelp(source, source.Length);

        Assert.NotNull(result);
        Assert.Equal(2, result!.ArgumentIndex);
    }

    [Fact]
    public void SignatureHelp_ResolvesQualifiedHlsxFunction()
    {
        const string source = "float x = Math.IsOdd(";
        HlsxSignatureHelpResult? result = _service.GetSignatureHelp(source, source.Length);

        Assert.NotNull(result);
        Assert.Equal("Math.IsOdd", result!.FunctionName);
        Assert.NotEmpty(result.Signatures);
    }

    [Fact]
    public void SignatureHelp_DoesNotTreatUnqualifiedUserFunctionAsStandardLibraryFunction()
    {
        const string source = """
float Fill(float value)
{
    return value;
}
float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float value = Fill(
}
""";
        int caret = source.LastIndexOf("Fill(", StringComparison.Ordinal) + "Fill(".Length;
        HlsxSignatureHelpResult? result = _service.GetSignatureHelp(source, caret);

        Assert.NotNull(result);
        Assert.Equal("Fill", result!.FunctionName);
        Assert.Contains("float Fill(float value)", result.Signatures);
        Assert.DoesNotContain(result.Signatures, signature => signature.Contains("AA.Fill", StringComparison.Ordinal) || signature.Contains("UV.Fill", StringComparison.Ordinal));
    }

    [Fact]
    public void SlangProperty_ProvidesSourceMemberCompletion()
    {
        const string source = """
struct Settings
{
    float rawValue;

    property Value : Optional<float>
    {
        get { return rawValue; }
        set { rawValue = newValue.value; }
    }
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    Settings settings;
    return float4(settings.
}
""";
        HlsxCompletionResult result = _service.GetCompletions(source, source.LastIndexOf("settings.", StringComparison.Ordinal) + "settings.".Length);

        HlsxCompletionItem value = Assert.Single(result.Items.Where(item => item.Text == "Value"));
        Assert.Equal("source", value.Language);
        Assert.Equal("Optional<float> Value", value.Signature);
    }

    [Theory]
    [InlineData("Math.", "is", "IsOdd")]
    [InlineData("Audio.", "b", "Bar")]
    [InlineData("Text.", "m", "Mask")]
    [InlineData("Metrics.Cpu.Hogs.", "u", "Usage")]
    [InlineData("Rand.", "g", "Global")]
    [InlineData("Raymarch3DTraceStatus.", "step", "StepLimit")]
    [InlineData("float amount = 1; // [", "ra", "Range")]
    public void BuiltInCompletionPreservesPrefixOrderingAndMetadataAcrossRequests(string source, string prefix, string expectedName)
    {
        HlsxCompletionResult all = _service.GetCompletions(source, source.Length);
        HlsxCompletionItem[] expected = all.Items.Where(item => item.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.Contains(expected, item => item.Text == expectedName);
        string typed = source + prefix;
        HlsxCompletionResult filtered = new HlsxEditorIntellisenseService().GetCompletions(typed, typed.Length);
        Assert.Equal(expected, filtered.Items.ToArray());
        Assert.Equal(source.Length, filtered.ReplacementStart);
        Assert.Equal(all.Items.ToArray(), _service.GetCompletions(source, source.Length).Items.ToArray());
    }

    [Fact]
    public void MemberCompletionUsesCurrentDocumentForAuthoredTypes()
    {
        const string first = "float4 main() { float2 math; math.";
        const string second = "float4 main() { float4 math; math.";
        HlsxCompletionResult narrow = _service.GetCompletions(first, first.Length);
        HlsxCompletionResult wide = _service.GetCompletions(second, second.Length);
        Assert.Contains(narrow.Items, item => item.Text == "y");
        Assert.DoesNotContain(narrow.Items, item => item.Text == "w");
        Assert.Contains(wide.Items, item => item.Text == "w");
        Assert.Equal(narrow.Items.ToArray(), _service.GetCompletions(first, first.Length).Items.ToArray());
    }

    [Fact]
    public void RootPrefixFilteringPreservesAuthoredPriorityAndBuiltInPrecedence()
    {
        const string source = "float Math; float matCustom; float4 main() { ";
        HlsxCompletionResult all = _service.GetCompletions(source, source.Length);
        const string prefix = "mat";
        string typed = source + prefix;
        HlsxCompletionResult filtered = _service.GetCompletions(typed, typed.Length);
        Assert.Equal(all.Items.Where(item => item.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray(), filtered.Items.ToArray());
        Assert.Equal("matCustom", filtered.Items[0].Text);
        Assert.Equal("hlsx", Assert.Single(filtered.Items.Where(item => item.Text == "Math")).Language);
    }

    [Fact]
    public void ChangingReturnedCompletionItemsDoesNotChangeFutureResults()
    {
        const string source = "Audio.";
        HlsxCompletionResult first = _service.GetCompletions(source, source.Length);
        HlsxCompletionItem[] expected = first.Items.ToArray();
        if(first.Items is HlsxCompletionItem[] items)
            items[0] = new HlsxCompletionItem("changed", "changed", HlsxCompletionKind.Variable, "source");
        Assert.Equal(expected, _service.GetCompletions(source, source.Length).Items.ToArray());
    }
}
