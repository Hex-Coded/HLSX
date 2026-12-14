using Hlsx.Language.Editor.Intellisense;
using Xunit;

namespace Hlsx.Language.Tests.Editor.Intellisense;

public sealed class HlsxEditorIntellisenseLexicalContextTests
{
    [Fact]
    public void AttributeCompletion_UsesActualLineCommentsInsteadOfCommentLikeStringContent()
    {
        HlsxEditorIntellisenseService service = new();
        const string stringLiteralSource = "float4 text = \"// [Ran\";";
        int stringCaret = stringLiteralSource.IndexOf("\";", StringComparison.Ordinal);
        HlsxCompletionResult stringResult = service.GetCompletions(stringLiteralSource, stringCaret);

        const string annotationSource = "float value = 1.0; // [Ran";
        HlsxCompletionResult annotationResult = service.GetCompletions(annotationSource, annotationSource.Length);

        Assert.DoesNotContain(stringResult.Items, item => string.Equals(item.Text, "Range", StringComparison.Ordinal));
        Assert.Contains(annotationResult.Items, item => string.Equals(item.Text, "Range", StringComparison.Ordinal));
    }
}
