using Hlsx.Language.Editor;
using SyntaxTools;
using Xunit;

namespace Hlsx.Language.Tests.Syntax;

public sealed class HlsxTextNestingTests
{
    [Fact]
    public void ShaderTextNestingProvider_UsesDelimitedNesting()
    {
        ShaderTextNestingProvider provider = new();

        Assert.Equal(TextNestingStyle.Delimited, provider.NestingStyle);
    }

    [Fact]
    public void EnterBetweenBraces_ExpandsTheBlockAndKeepsCaretInside()
    {
        ShaderTextNestingProvider provider = new();
        TextNestingEditContext context = new("{}", 1, 1, 0, 4, true);

        Assert.True(provider.TryCreateNewLineEdit(context, out TextNestingEditPlan plan));
        Assert.Equal(1, plan.Start);
        Assert.Equal(0, plan.Length);
        Assert.Equal("\n    \n", plan.InsertedText);
        Assert.Equal(6, plan.Caret);
        Assert.Equal("{\n    \n}", Apply(context.Text, plan));
    }

    [Fact]
    public void EnterAfterOpenBrace_UsesConfiguredIndentation()
    {
        ShaderTextNestingProvider provider = new();
        const string source = "    if(test) {";
        TextNestingEditContext context = new(source, source.Length, source.Length, 0, 4, true);

        Assert.True(provider.TryCreateNewLineEdit(context, out TextNestingEditPlan plan));
        Assert.Equal("\n        ", plan.InsertedText);
        Assert.Equal(source.Length + plan.InsertedText.Length, plan.Caret);
    }

    [Theory]
    [InlineData("float4 value = \"{\";")]
    [InlineData("// {")]
    [InlineData("/* { */")]
    public void NonCodeBraces_DoNotOpenDelimitedNesting(string source)
    {
        ShaderTextNestingProvider provider = new();
        TextNestingEditContext context = new(source, source.Length, source.Length, 0, 4, true);

        Assert.False(provider.TryCreateNewLineEdit(context, out _));
    }

    [Fact]
    public void ClosingBrace_OnIndentationOnlyLine_AlignsWithMatchingOpenBrace()
    {
        ShaderTextNestingProvider provider = new();
        const string source = "if(outer)\n{\n    if(inner)\n    {\n            ";
        TextNestingEditContext context = new(source, source.Length, source.Length, 0, 4, true);

        Assert.True(provider.TryCreateCharacterEdit(context, '}', out TextNestingEditPlan plan));
        Assert.Equal("    }", plan.InsertedText);
        Assert.Equal("if(outer)\n{\n    if(inner)\n    {\n    }", Apply(source, plan));
    }

    static string Apply(string source, TextNestingEditPlan plan) => source.Remove(plan.Start, plan.Length).Insert(plan.Start, plan.InsertedText);
}
