using Hlsx.Language.AutoParams;
using Hlsx.Language.Text;
using Hlsx.Language.Editor;
using Hlsx.Language.ShaderLanguage;
using Hlsx.Language.StandardLibrary;
using SyntaxTools;

namespace Hlsx.Language.Syntax;

public abstract class ShaderSyntaxClassifierBase : ISyntaxClassifier
{
    static readonly HashSet<string> ControlKeywords = new(StringComparer.Ordinal)
    {
        "break", "case", "continue", "default", "discard", "do", "else", "false", "for", "if", "return", "switch", "true", "while"
    };

    static readonly HashSet<string> HlslKeywords = new(HlsxSyntaxCatalog.Keywords, StringComparer.Ordinal);
    static readonly HashSet<string> HlslTypes = new(HlsxSyntaxCatalog.Types, StringComparer.Ordinal);
    static readonly HashSet<string> SlangKeywords = new(HlsxSyntaxCatalog.SlangKeywords, StringComparer.Ordinal);
    static readonly HashSet<string> SlangTypes = new(HlsxSyntaxCatalog.SlangTypes, StringComparer.Ordinal);
    static readonly HashSet<string> SlangLiterals = new(HlsxSyntaxCatalog.SlangLiterals, StringComparer.Ordinal);
    static readonly HashSet<string> HlslAttributes = new(HlsxSyntaxCatalog.HlslAttributes, StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> HlsxAnnotationTags = new(HlsxSyntaxCatalog.AnnotationTags, StringComparer.OrdinalIgnoreCase);

    static readonly HashSet<string> RegisterTokens = new(StringComparer.Ordinal) { "register", "packoffset" };

    protected ShaderSyntaxClassifierBase(string languageId, bool enableSlangSyntax, bool enableHlsxSyntax)
    {
        LanguageId = languageId;
        EnableSlangSyntax = enableSlangSyntax;
        EnableHlsxSyntax = enableHlsxSyntax;
    }

    public string LanguageId { get; }
    protected bool EnableSlangSyntax { get; }
    protected bool EnableHlsxSyntax { get; }

    public ValueTask<SyntaxSnapshot> ClassifyAsync(SyntaxClassificationRequest request, CancellationToken cancellationToken = default)
    {
        string source = request.NormalizedText;
        List<SyntaxSpan> spans = [];
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        IReadOnlyList<HlsxSourceSegment> segments = snapshot.Segments;
        for(int i = 0; i < segments.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HlsxSourceSegment segment = segments[i];
            switch(segment.Kind)
            {
                case HlsxSourceSegmentKind.LineComment:
                    spans.Add(new SyntaxSpan(segment.Start, segment.Length, HlslScope("comment.line"), 40));
                    if(EnableHlsxSyntax)
                        ClassifyHlsxCommentAnnotations(source, segment.Start, segment.End, spans);
                    break;
                case HlsxSourceSegmentKind.BlockComment:
                    spans.Add(new SyntaxSpan(segment.Start, segment.Length, HlslScope("comment.block"), 40));
                    break;
                case HlsxSourceSegmentKind.StringLiteral:
                    spans.Add(new SyntaxSpan(segment.Start, segment.Length, HlslScope("string"), 40));
                    break;
                case HlsxSourceSegmentKind.CharacterLiteral:
                    spans.Add(new SyntaxSpan(segment.Start, segment.Length, HlslScope("string.character"), 40));
                    break;
                case HlsxSourceSegmentKind.Preprocessor:
                    spans.Add(new SyntaxSpan(segment.Start, segment.Length, HlslScope("preprocessor"), 40));
                    break;
                case HlsxSourceSegmentKind.Code:
                    ClassifyCode(source, segment.Start, segment.End, spans, cancellationToken);
                    break;
            }
        }
        return new ValueTask<SyntaxSnapshot>(new SyntaxSnapshot(LanguageId, request.Revision, spans));
    }

    void ClassifyCode(string source, int start, int end, List<SyntaxSpan> spans, CancellationToken cancellationToken)
    {
        int i = start;
        while(i < end)
        {
            cancellationToken.ThrowIfCancellationRequested();
            char c = source[i];
            if(char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }
            if(char.IsDigit(c) || c == '.' && i + 1 < end && char.IsDigit(source[i + 1]))
            {
                int numberStart = i;
                i = ReadNumericEnd(source, numberStart, end);
                SyntaxScope scope = IsInsideCodeAttribute(source, numberStart, out bool slangAttribute) ? AttributeScope("attribute.number", slangAttribute) : HlslScope("constant.numeric");
                spans.Add(new SyntaxSpan(numberStart, i - numberStart, scope, 20));
                continue;
            }
            if(HlsxIdentifierSyntax.IsStart(c))
            {
                int tokenStart = i++;
                while(i < end && HlsxIdentifierSyntax.IsPart(source[i]))
                    i++;
                string identifier = source[tokenStart..i];
                spans.Add(new SyntaxSpan(tokenStart, i - tokenStart, ClassifyIdentifier(source, tokenStart, i, identifier), 20));
                continue;
            }
            bool slangAttributeBracket = false;
            bool attributeBracket = (c is '[' or ']') && IsInsideOrAtCodeAttribute(source, i, out slangAttributeBracket);
            string role = attributeBracket ? "attribute.bracket" : IsOperatorChar(c) ? "operator" : "punctuation";
            SyntaxScope punctuationScope = attributeBracket ? AttributeScope(role, slangAttributeBracket) : HlslScope(role);
            spans.Add(new SyntaxSpan(i, 1, punctuationScope, 10));
            i++;
        }
    }

    SyntaxScope ClassifyIdentifier(string source, int start, int end, string identifier)
    {
        if(EnableSlangSyntax && SlangTypes.Contains(identifier))
            return SlangScope("type.builtin");
        if(HlslTypes.Contains(identifier))
            return HlslScope("type.builtin");
        if(EnableSlangSyntax && SlangLiterals.Contains(identifier))
            return SlangScope("constant.language");
        if(ControlKeywords.Contains(identifier))
            return HlslScope("keyword.control");
        if(EnableSlangSyntax && SlangKeywords.Contains(identifier))
            return SlangScope("keyword.declaration");
        if(HlslKeywords.Contains(identifier))
            return HlslScope("keyword.declaration");
        if(RegisterTokens.Contains(identifier) || IsRegisterSlot(identifier))
            return HlslScope("register");

        int previous = PreviousNonWhitespace(source, start - 1);
        int next = NextNonWhitespace(source, end);
        if(identifier.StartsWith("SV_", StringComparison.Ordinal) || previous >= 0 && source[previous] == ':')
            return HlslScope("semantic");
        if(previous >= 0 && source[previous] == '.' && IsSwizzle(identifier))
            return HlslScope("property.swizzle");
        if(IsInsideCodeAttribute(source, start, out bool slangAttribute))
        {
            if(IsCodeAttributeTag(source, start, identifier))
            {
                if(HlslAttributes.Contains(identifier))
                    return HlslScope("attribute.tag");
                return AttributeScope("attribute.tag", slangAttribute);
            }
            return AttributeScope("attribute.argument", slangAttribute);
        }

        if(EnableHlsxSyntax && TryClassifyHlsxPath(previous >= 0 && source[previous] == '.' ? BuildDottedPath(source, start, end, identifier) : identifier, out SyntaxScope hlsxScope))
            return hlsxScope;

        string previousIdentifier = ReadPreviousIdentifier(source, start);
        if(IsTypeDeclarationKeyword(previousIdentifier))
            return EnableSlangSyntax && SlangKeywords.Contains(previousIdentifier) ? SlangScope("type.declaration") : HlslScope("type.declaration");
        if(next < source.Length && source[next] == '(')
            return HlslScope("function");
        if(previous >= 0 && source[previous] == '.')
            return HlslScope("property");
        return new SyntaxScope("identifier");
    }

    void ClassifyHlsxCommentAnnotations(string source, int start, int end, List<SyntaxSpan> spans)
    {
        int cursor = start + 2;
        while(cursor < end)
        {
            int open = source.IndexOf('[', cursor, end - cursor);
            if(open < 0)
                break;
            int close = FindAnnotationEnd(source, open + 1, end);
            if(close < 0)
                break;

            int nameStart = open + 1;
            while(nameStart < close && char.IsWhiteSpace(source[nameStart]))
                nameStart++;
            int nameEnd = nameStart;
            while(nameEnd < close && HlsxIdentifierSyntax.IsPart(source[nameEnd]))
                nameEnd++;
            if(nameEnd == nameStart)
            {
                cursor = open + 1;
                continue;
            }

            string tag = source[nameStart..nameEnd];
            if(!HlsxAnnotationTags.Contains(tag))
            {
                cursor = close + 1;
                continue;
            }

            spans.Add(new SyntaxSpan(open, 1, HlsxScope("attribute.bracket"), 80));
            spans.Add(new SyntaxSpan(nameStart, nameEnd - nameStart, HlsxScope("attribute.tag"), 85));
            ClassifyHlsxAnnotationBody(source, nameEnd, close, spans);
            spans.Add(new SyntaxSpan(close, 1, HlsxScope("attribute.bracket"), 80));
            cursor = close + 1;
        }
    }

    static void ClassifyHlsxAnnotationBody(string source, int start, int end, List<SyntaxSpan> spans)
    {
        int cursor = start;
        while(cursor < end)
        {
            char c = source[cursor];
            if(char.IsWhiteSpace(c))
            {
                cursor++;
                continue;
            }
            if(c == '"')
            {
                int stringEnd = FindQuotedEnd(source, cursor, end);
                spans.Add(new SyntaxSpan(cursor, stringEnd - cursor, HlsxScope("attribute.argument"), 84));
                cursor = stringEnd;
                continue;
            }
            if(char.IsDigit(c) || ((c == '+' || c == '-' || c == '.') && cursor + 1 < end && char.IsDigit(source[cursor + 1])))
            {
                int numberStart = cursor;
                cursor = ReadNumericEnd(source, numberStart, end);
                spans.Add(new SyntaxSpan(numberStart, cursor - numberStart, HlsxScope("attribute.number"), 84));
                continue;
            }
            if(c is '(' or ')' or ',')
            {
                spans.Add(new SyntaxSpan(cursor, 1, HlsxScope("attribute.bracket"), 82));
                cursor++;
                continue;
            }
            int argumentStart = cursor++;
            while(cursor < end && !char.IsWhiteSpace(source[cursor]) && source[cursor] is not ('(' or ')' or ',' or '"'))
                cursor++;
            spans.Add(new SyntaxSpan(argumentStart, cursor - argumentStart, HlsxScope("attribute.argument"), 83));
        }
    }

    bool TryClassifyHlsxPath(string path, out SyntaxScope scope)
    {
        if(string.IsNullOrWhiteSpace(path))
        {
            scope = default;
            return false;
        }

        if(HlsxTextFunctionRegistry.TryResolve(path, out _))
        {
            scope = HlsxScope("function.builtin");
            return true;
        }
        if(path == "Text")
        {
            scope = HlsxScope("namespace.builtin");
            return true;
        }
        if(HlsxRuntimeAudioFunctionRegistry.TryResolve(path, out _))
        {
            scope = HlsxScope("function.builtin.audio");
            return true;
        }
        if(HlsxRuntimeMetricFunctionRegistry.TryResolve(path, out _))
        {
            scope = HlsxScope("function.builtin.metrics");
            return true;
        }
        if(ShaderGlobalParamRegistry.TryGetShaderSpec(path, out GlobalParamSpec global))
        {
            scope = path.StartsWith("Audio.", StringComparison.Ordinal) || string.Equals(path, "Audio", StringComparison.Ordinal)
                ? HlsxScope("variable.builtin.audio")
                : global.RuntimeMetricMask != HlsxRuntimeMetricMask.None
                    ? HlsxScope("variable.builtin.metrics")
                    : HlsxScope("variable.builtin");
            return true;
        }
        if(ShaderDrawParamRegistry.TryGetShaderSpec(path, out _))
        {
            scope = HlsxScope("variable.builtin.draw");
            return true;
        }
        if(HlsxStandardLibraryRegistry.TryGetSymbol(path, out HlsxStandardLibrarySymbol? symbol) && symbol != null)
        {
            scope = symbol.Kind == HlsxStandardLibrarySymbolKind.Function
                ? HlsxScope("function.builtin")
                : HlsxScope("support.builtin");
            return true;
        }
        if(HlsxStandardLibraryRegistry.IsKnownNamespace(path))
        {
            scope = HlsxScope("namespace.builtin");
            return true;
        }
        if(HlsxEngineValuePaths.IsEngineValuePathPrefix(path))
        {
            scope = path.StartsWith("Audio", StringComparison.Ordinal)
                ? HlsxScope("variable.builtin.audio")
                : path.StartsWith("Metrics", StringComparison.Ordinal)
                    ? HlsxScope("variable.builtin.metrics")
                    : HlsxScope("variable.builtin");
            return true;
        }
        int firstDot = path.IndexOf('.');
        string root = firstDot < 0 ? path : path[..firstDot];
        if(HlsxStandardLibraryRegistry.IsKnownNamespace(root))
        {
            scope = HlsxScope("support.builtin");
            return true;
        }
        scope = default;
        return false;
    }

    SyntaxScope HlslScope(string genericScope) => new($"{genericScope}.{ShaderSyntaxLanguageIds.Hlsl}");
    SyntaxScope SlangScope(string genericScope) => new($"{genericScope}.{ShaderSyntaxLanguageIds.Slang}");
    static SyntaxScope HlsxScope(string genericScope) => new($"{genericScope}.{ShaderSyntaxLanguageIds.Hlsx}");
    SyntaxScope AttributeScope(string genericScope, bool slangAttribute) => slangAttribute ? SlangScope(genericScope) : HlslScope(genericScope);

    static string BuildDottedPath(string source, int tokenStart, int tokenEnd, string identifier)
    {
        int start = tokenStart;
        while(true)
        {
            int cursor = start - 1;
            while(cursor >= 0 && char.IsWhiteSpace(source[cursor]))
                cursor--;
            if(cursor < 0 || source[cursor] != '.')
                break;
            cursor--;
            while(cursor >= 0 && char.IsWhiteSpace(source[cursor]))
                cursor--;
            int identifierEnd = cursor + 1;
            while(cursor >= 0 && HlsxIdentifierSyntax.IsPart(source[cursor]))
                cursor--;
            if(identifierEnd <= cursor + 1)
                break;
            start = cursor + 1;
        }
        if(start == tokenStart)
            return identifier;
        int count = 0;
        for(int i = start; i < tokenEnd; i++)
            if(!char.IsWhiteSpace(source[i]))
                count++;
        if(count == tokenEnd - start)
            return source[start..tokenEnd];
        char[] chars = new char[count];
        int offset = 0;
        for(int i = start; i < tokenEnd; i++)
            if(!char.IsWhiteSpace(source[i]))
                chars[offset++] = source[i];
        return new string(chars);
    }

    static string ReadPreviousIdentifier(string source, int tokenStart)
    {
        int cursor = tokenStart - 1;
        while(cursor >= 0 && char.IsWhiteSpace(source[cursor]))
            cursor--;
        int end = cursor + 1;
        while(cursor >= 0 && HlsxIdentifierSyntax.IsPart(source[cursor]))
            cursor--;
        return end > cursor + 1 ? source[(cursor + 1)..end] : "";
    }

    static bool IsTypeDeclarationKeyword(string value) => value is "class" or "struct" or "interface" or "enum" or "typealias";

    static bool IsInsideOrAtCodeAttribute(string source, int index, out bool slangAttribute)
    {
        slangAttribute = false;
        if(index < 0 || index >= source.Length)
            return false;
        if(source[index] == '[' && IsCodeAttributeOpenBracket(source, index, out slangAttribute))
            return true;
        if(source[index] == ']')
        {
            int open = source.LastIndexOf('[', index);
            if(open >= 0 && IsCodeAttributeOpenBracket(source, open, out slangAttribute))
                return true;
        }
        return IsInsideCodeAttribute(source, index, out slangAttribute);
    }

    static bool IsInsideCodeAttribute(string source, int index, out bool slangAttribute)
    {
        slangAttribute = false;
        if(index <= 0 || source.Length == 0)
            return false;
        int bracket = source.LastIndexOf('[', Math.Min(source.Length - 1, index - 1));
        int close = source.LastIndexOf(']', Math.Min(source.Length - 1, index - 1));
        return bracket > close && IsCodeAttributeOpenBracket(source, bracket, out slangAttribute);
    }

    static bool IsCodeAttributeOpenBracket(string source, int bracket, out bool slangAttribute)
    {
        slangAttribute = false;
        if(bracket < 0 || bracket >= source.Length || source[bracket] != '[')
            return false;
        if(bracket + 1 < source.Length && source[bracket + 1] == '[')
        {
            slangAttribute = true;
            return true;
        }
        if(bracket > 0 && source[bracket - 1] == '[')
        {
            slangAttribute = true;
            return true;
        }
        int cursor = bracket - 1;
        while(cursor >= 0 && source[cursor] is ' ' or '\t')
            cursor--;
        return cursor < 0 || source[cursor] is '\r' or '\n' or ';' or '{' or '}' or ']';
    }

    static bool IsCodeAttributeTag(string source, int tokenStart, string identifier)
    {
        int cursor = tokenStart - 1;
        while(cursor >= 0 && char.IsWhiteSpace(source[cursor]))
            cursor--;
        while(cursor >= 0 && source[cursor] == '[')
            cursor--;
        int open = cursor + 1;
        if(open >= tokenStart)
            return false;
        for(int i = open; i < tokenStart; i++)
            if(source[i] != '[' && !char.IsWhiteSpace(source[i]))
                return false;
        return identifier.Length > 0;
    }

    static int FindAnnotationEnd(string source, int start, int end)
    {
        bool inString = false;
        bool escaped = false;
        for(int i = start; i < end; i++)
        {
            char c = source[i];
            if(escaped)
            {
                escaped = false;
                continue;
            }
            if(c == '\\' && inString)
            {
                escaped = true;
                continue;
            }
            if(c == '"')
            {
                inString = !inString;
                continue;
            }
            if(c == ']' && !inString)
                return i;
        }
        return -1;
    }

    static int FindQuotedEnd(string source, int start, int end)
    {
        bool escaped = false;
        for(int i = start + 1; i < end; i++)
        {
            char c = source[i];
            if(escaped)
            {
                escaped = false;
                continue;
            }
            if(c == '\\')
            {
                escaped = true;
                continue;
            }
            if(c == '"')
                return i + 1;
        }
        return end;
    }

    static int PreviousNonWhitespace(string text, int index)
    {
        while(index >= 0 && char.IsWhiteSpace(text[index]))
            index--;
        return index;
    }

    static int NextNonWhitespace(string text, int index)
    {
        while(index < text.Length && char.IsWhiteSpace(text[index]))
            index++;
        return index;
    }

    static bool IsRegisterSlot(string identifier)
    {
        if(identifier.Length < 2 || identifier[0] is not ('b' or 't' or 's' or 'u'))
            return false;
        for(int i = 1; i < identifier.Length; i++)
            if(!char.IsDigit(identifier[i]))
                return false;
        return true;
    }

    static bool IsSwizzle(string identifier)
    {
        if(identifier.Length is < 1 or > 4)
            return false;
        for(int i = 0; i < identifier.Length; i++)
            if("xyzwrgbastpq".IndexOf(identifier[i]) < 0)
                return false;
        return true;
    }

    static int ReadNumericEnd(string source, int start, int end)
    {
        int cursor = start + 1;
        while(cursor < end && (char.IsLetterOrDigit(source[cursor]) || source[cursor] is '.' or '_' or '+' or '-'))
        {
            if((source[cursor] == '+' || source[cursor] == '-') && source[cursor - 1] is not ('e' or 'E'))
                break;
            cursor++;
        }
        return cursor;
    }

    static bool IsOperatorChar(char c) => "+-*/%=!<>&|^~?".IndexOf(c) >= 0;
}
