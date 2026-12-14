using System.Globalization;
using SyntaxTools.Intellisense;

namespace Hlsx.Language.Editor.Intellisense;

/// <summary>Adapts HLSX source symbols to the common completion and lazy namespace-tree contracts.
/// All language analysis remains with HlsxEditorIntellisenseService; no UI or runtime values are retained.</summary>
public sealed class HlsxTextCompletionSource : ITextCompletionSource, ITextCompletionTreeSource
{
    readonly HlsxEditorIntellisenseService service;
    readonly object gate = new();
    readonly record struct NamespacePath(string QualifiedName, string InsertionPath);
    Dictionary<string, NamespacePath> namespacePaths = new(StringComparer.Ordinal);
    string snapshotText = "";
    int snapshotCaret;
    int replacementStart;
    int qualifierStart;
    long generation;

    public HlsxTextCompletionSource(HlsxEditorIntellisenseService? service = null) => this.service = service ?? new HlsxEditorIntellisenseService();

    public ValueTask<IReadOnlyList<TextCompletionItem>> CompleteAsync(string text, int caret, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        text ??= "";
        caret = Math.Clamp(caret, 0, text.Length);
        long version = Interlocked.Increment(ref generation);
        HlsxCompletionResult result = service.GetCompletions(text, caret);
        Dictionary<string, NamespacePath> paths = new(StringComparer.Ordinal);
        (string qualifier, int browseStart) = ReadQualifier(text, result.ReplacementStart);
        List<TextCompletionItem> items = new(result.Items.Count);
        for(int i = 0; i < result.Items.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HlsxCompletionItem item = result.Items[i];
            string id = version.ToString(CultureInfo.InvariantCulture) + ":" + i.ToString(CultureInfo.InvariantCulture);
            bool expandable = item.Kind == HlsxCompletionKind.Namespace;
            if(expandable)
                paths[id] = new NamespacePath(qualifier.Length == 0 ? item.Text : qualifier + "." + item.Text, item.InsertText);
            items.Add(CreateItem(id, item, item.InsertText, expandable, result.ReplacementStart, caret));
        }
        cancellationToken.ThrowIfCancellationRequested();
        lock(gate)
        {
            if(version != generation)
                return new ValueTask<IReadOnlyList<TextCompletionItem>>([]);
            namespacePaths = paths;
            snapshotText = text;
            snapshotCaret = caret;
            replacementStart = result.ReplacementStart;
            qualifierStart = browseStart;
        }
        return new ValueTask<IReadOnlyList<TextCompletionItem>>(items);
    }

    public ValueTask<IReadOnlyList<TextCompletionItem>> GetChildrenAsync(TextCompletionItem parent, CancellationToken cancellationToken)
    {
        if(parent is null)
            throw new ArgumentNullException(nameof(parent));
        cancellationToken.ThrowIfCancellationRequested();
        NamespacePath path;
        string source;
        int caret;
        int start;
        int browseStart;
        long version;
        lock(gate)
        {
            if(!namespacePaths.TryGetValue(parent.Id, out NamespacePath existing))
                return new ValueTask<IReadOnlyList<TextCompletionItem>>([]);
            path = existing;
            source = snapshotText;
            caret = snapshotCaret;
            start = replacementStart;
            browseStart = qualifierStart;
            version = generation;
        }
        // Keep the original document's declarations in scope while asking the language engine
        // about a synthetic qualified member expression at the same caret location.
        string probe = source[..browseStart] + path.QualifiedName + "." + source[caret..];
        int probeCaret = browseStart + path.QualifiedName.Length + 1;
        HlsxCompletionResult result = service.GetCompletions(probe, probeCaret);
        List<TextCompletionItem> children = new(result.Items.Count);
        Dictionary<string, NamespacePath> nextPaths = new(StringComparer.Ordinal);
        for(int i = 0; i < result.Items.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HlsxCompletionItem item = result.Items[i];
            string id = parent.Id + "/" + i.ToString(CultureInfo.InvariantCulture);
            string fullPath = path.QualifiedName + "." + item.Text;
            string insertion = path.InsertionPath + "." + item.InsertText;
            bool expandable = item.Kind == HlsxCompletionKind.Namespace;
            if(expandable)
                nextPaths[id] = new NamespacePath(fullPath, insertion);
            children.Add(CreateItem(id, item, insertion, expandable, start, caret));
        }
        cancellationToken.ThrowIfCancellationRequested();
        lock(gate)
        {
            if(version != generation)
                return new ValueTask<IReadOnlyList<TextCompletionItem>>([]);
            foreach(var pair in nextPaths)
                namespacePaths[pair.Key] = pair.Value;
        }
        return new ValueTask<IReadOnlyList<TextCompletionItem>>(children);
    }

    static TextCompletionItem CreateItem(string id, HlsxCompletionItem item, string insertion, bool expandable, int start, int caret)
    {
        int marker = insertion.IndexOf("|cursor|", StringComparison.Ordinal);
        string insertText = marker < 0 ? insertion : insertion.Replace("|cursor|", "");
        return new TextCompletionItem(id, item.Text, insertText, item.Kind.ToString(), item.Signature, item.Documentation, expandable)
        {
            ReplacementStart = start,
            ReplacementLength = Math.Max(0, caret - start),
            InsertCaretOffset = marker
        };
    }

    static (string Qualifier, int Start) ReadQualifier(string text, int replacementStart)
    {
        int end = replacementStart - 1;
        if(end < 0 || text[end] != '.')
            return ("", replacementStart);
        int start = end;
        while(start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_' || text[start - 1] == '.'))
            start--;
        string qualifier = text[start..end];
        if(qualifier.Length == 0 || qualifier[0] == '.' || qualifier[^1] == '.' || qualifier.Contains(".."))
            return ("", replacementStart);
        return (qualifier, start);
    }
}
