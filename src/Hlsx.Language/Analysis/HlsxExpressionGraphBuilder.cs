using System.Collections.ObjectModel;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Analysis;

public static class HlsxExpressionGraphBuilder
{
    public static HlsxExpressionGraph Build(string? source, HlsxSourceSpan expressionSpan, HlsxSourceSpan focusSpan, HlsxSourceReferenceIndex? referenceIndex = null)
    {
        source ??= "";
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        referenceIndex ??= HlsxSourceReferenceIndex.Build(snapshot);
        string codeMask = snapshot.CodeMask;
        HlsxSourceSpan statementSpan = FindContainingStatementSpan(codeMask, focusSpan);
        HlsxSourceSpan rootSpan = NormalizeRootSpan(codeMask, statementSpan.IsEmpty ? expressionSpan : statementSpan, focusSpan);
        if(rootSpan.IsEmpty || rootSpan.Start < 0 || rootSpan.End > source.Length)
        {
            HlsxExpressionNode empty = new(HlsxExpressionNodeKind.Unknown, rootSpan, "", "", "", "", HlsxExpressionReferenceKind.None);
            return new HlsxExpressionGraph(rootSpan, empty, false);
        }
        Parser parser = new(source, codeMask, rootSpan, referenceIndex);
        HlsxExpressionNode root = parser.Parse();
        if(parser.IsComplete)
            return new HlsxExpressionGraph(rootSpan, root, true);

        HlsxSourceSpan fallbackSpan = NormalizeRootSpan(codeMask, expressionSpan, focusSpan);
        if(fallbackSpan == rootSpan || fallbackSpan.IsEmpty)
            return new HlsxExpressionGraph(rootSpan, root, false);
        Parser fallback = new(source, codeMask, fallbackSpan, referenceIndex);
        HlsxExpressionNode fallbackRoot = fallback.Parse();
        return new HlsxExpressionGraph(fallbackSpan, fallbackRoot, fallback.IsComplete);
    }

    static HlsxSourceSpan FindContainingStatementSpan(string source, HlsxSourceSpan focusSpan)
    {
        if(source.Length == 0)
            return new HlsxSourceSpan(0, 0);
        int focus = Math.Clamp(focusSpan.Start, 0, Math.Max(0, source.Length - 1));
        int start = focus;
        for(int i = focus - 1; i >= 0; i--)
        {
            if(source[i] is ';' or '{' or '}')
            {
                start = i + 1;
                break;
            }
            start = i;
        }
        int end = focus;
        for(int i = focus; i < source.Length; i++)
        {
            if(source[i] is ';' or '{' or '}')
            {
                end = i;
                break;
            }
            end = i + 1;
        }
        TrimWhitespace(source, ref start, ref end);
        return new HlsxSourceSpan(start, Math.Max(0, end - start));
    }

    static HlsxSourceSpan NormalizeRootSpan(string source, HlsxSourceSpan expressionSpan, HlsxSourceSpan focusSpan)
    {
        int start = Math.Clamp(expressionSpan.Start, 0, source.Length);
        int end = Math.Clamp(expressionSpan.End, start, source.Length);
        TrimWhitespace(source, ref start, ref end);
        if(start >= end)
            return new HlsxSourceSpan(start, 0);

        int assignment = FindLastTopLevelAssignmentBeforeFocus(source, start, end, focusSpan.Start);
        if(assignment >= start)
        {
            start = assignment + 1;
            TrimWhitespace(source, ref start, ref end);
        }
        else if(StartsWithWord(source, start, end, "return"))
        {
            start += "return".Length;
            TrimWhitespace(source, ref start, ref end);
        }

        while(start < end && source[start] == '(')
        {
            int matching = HlsxTextStructure.FindMatchingForward(source, start, end, '(', ')');
            if(matching != end - 1)
                break;
            start++;
            end--;
            TrimWhitespace(source, ref start, ref end);
        }

        return new HlsxSourceSpan(start, Math.Max(0, end - start));
    }

    static int FindLastTopLevelAssignmentBeforeFocus(string source, int start, int end, int focusStart)
    {
        int paren = 0;
        int bracket = 0;
        int last = -1;
        for(int i = start; i < end; i++)
        {
            char c = source[i];
            if(c == '(') { paren++; continue; }
            if(c == ')') { if(paren > 0) paren--; continue; }
            if(c == '[') { bracket++; continue; }
            if(c == ']') { if(bracket > 0) bracket--; continue; }
            if(paren != 0 || bracket != 0 || c != '=' || i >= focusStart)
                continue;
            char prev = i > start ? source[i - 1] : '\0';
            char next = i + 1 < end ? source[i + 1] : '\0';
            if(next is '=' or '>' || prev is '=' or '!' or '<' or '>')
                continue;
            last = i;
        }
        return last;
    }

    static bool StartsWithWord(string source, int start, int end, string word)
    {
        if(start + word.Length > end || string.CompareOrdinal(source, start, word, 0, word.Length) != 0)
            return false;
        int after = start + word.Length;
        return after >= end || !HlsxIdentifierSyntax.IsPart(source[after]);
    }


    static void TrimWhitespace(string source, ref int start, ref int end)
    {
        while(start < end && char.IsWhiteSpace(source[start]))
            start++;
        while(end > start && char.IsWhiteSpace(source[end - 1]))
            end--;
    }


    sealed class Parser
    {
        readonly string source;
        readonly HlsxSourceSpan span;
        readonly HlsxSourceReferenceIndex references;
        readonly List<Token> tokens;
        int index;

        public Parser(string source, string codeMask, HlsxSourceSpan span, HlsxSourceReferenceIndex references)
        {
            this.source = source;
            this.span = span;
            this.references = references;
            tokens = Lex(codeMask, span);
        }

        public bool IsComplete => index >= tokens.Count;

        public HlsxExpressionNode Parse()
        {
            if(tokens.Count == 0)
                return Unknown(span);
            HlsxExpressionNode node = ParseConditional();
            if(index < tokens.Count)
            {
                HlsxSourceSpan remainder = new(node.Span.Start, Math.Max(0, span.End - node.Span.Start));
                return new HlsxExpressionNode(HlsxExpressionNodeKind.Unknown, remainder, node.HlslType, Slice(remainder), "", "", HlsxExpressionReferenceKind.None, new[] { node });
            }
            return node;
        }

        HlsxExpressionNode ParseConditional()
        {
            HlsxExpressionNode condition = ParseBinary(1);
            if(!Match("?"))
                return condition;
            HlsxExpressionNode whenTrue = ParseConditional();
            if(!Match(":"))
                return Unknown(SpanFrom(condition.Span.Start, whenTrue.Span.End), new[] { condition, whenTrue });
            HlsxExpressionNode whenFalse = ParseConditional();
            HlsxSourceSpan resultSpan = SpanFrom(condition.Span.Start, whenFalse.Span.End);
            return new HlsxExpressionNode(HlsxExpressionNodeKind.Conditional, resultSpan, HlsxExpressionTypeFacts.MergeTypes(whenTrue.HlslType, whenFalse.HlslType), Slice(resultSpan), "?:", "", HlsxExpressionReferenceKind.None, new[] { condition, whenTrue, whenFalse });
        }

        HlsxExpressionNode ParseBinary(int minPrecedence)
        {
            HlsxExpressionNode left = ParseUnary();
            while(index < tokens.Count)
            {
                Token token = tokens[index];
                int precedence = GetPrecedence(token.Text);
                if(precedence < minPrecedence)
                    break;
                index++;
                HlsxExpressionNode right = ParseBinary(precedence + 1);
                HlsxSourceSpan resultSpan = SpanFrom(left.Span.Start, right.Span.End);
                string type = HlsxExpressionTypeFacts.InferBinaryType(token.Text, left.HlslType, right.HlslType);
                left = new HlsxExpressionNode(HlsxExpressionNodeKind.Binary, resultSpan, type, Slice(resultSpan), token.Text, "", HlsxExpressionReferenceKind.None, new[] { left, right }, token.Span);
            }
            return left;
        }

        HlsxExpressionNode ParseUnary()
        {
            if(index < tokens.Count && tokens[index].Text is "+" or "-" or "!" or "~")
            {
                Token op = tokens[index++];
                HlsxExpressionNode operand = ParseUnary();
                HlsxSourceSpan resultSpan = SpanFrom(op.Start, operand.Span.End);
                string type = op.Text == "!" ? "bool" : operand.HlslType;
                return new HlsxExpressionNode(HlsxExpressionNodeKind.Unary, resultSpan, type, Slice(resultSpan), op.Text, "", HlsxExpressionReferenceKind.None, new[] { operand }, op.Span);
            }
            return ParsePostfix(ParsePrimary());
        }

        HlsxExpressionNode ParsePrimary()
        {
            if(index >= tokens.Count)
                return Unknown(new HlsxSourceSpan(span.End, 0));
            Token token = tokens[index++];
            if(token.Kind == TokenKind.Number)
                return Literal(token, HlsxExpressionTypeFacts.InferLiteralType(token.Text));
            if(token.Kind == TokenKind.Identifier)
            {
                if(string.Equals(token.Text, "true", StringComparison.Ordinal) || string.Equals(token.Text, "false", StringComparison.Ordinal))
                    return Literal(token, "bool");
                return Reference(token.Text, token.Span);
            }
            if(token.Text == "(")
            {
                HlsxExpressionNode inner = ParseConditional();
                if(index < tokens.Count && tokens[index].Text == ")")
                {
                    Token close = tokens[index++];
                    HlsxSourceSpan groupSpan = SpanFrom(token.Start, close.End);
                    return new HlsxExpressionNode(HlsxExpressionNodeKind.Group, groupSpan, inner.HlslType, Slice(groupSpan), "()", "", HlsxExpressionReferenceKind.None, new[] { inner });
                }
                return Unknown(SpanFrom(token.Start, inner.Span.End), new[] { inner });
            }
            return Unknown(token.Span);
        }

        HlsxExpressionNode ParsePostfix(HlsxExpressionNode node)
        {
            while(index < tokens.Count)
            {
                if(tokens[index].Text == ".")
                {
                    index++;
                    if(index >= tokens.Count || tokens[index].Kind != TokenKind.Identifier)
                        return node;
                    Token member = tokens[index++];
                    node = ApplyMember(node, member);
                    continue;
                }
                if(tokens[index].Text == "(")
                {
                    Token open = tokens[index++];
                    List<HlsxExpressionNode> args = [];
                    if(index < tokens.Count && tokens[index].Text != ")")
                    {
                        while(index < tokens.Count)
                        {
                            args.Add(ParseConditional());
                            if(Match(","))
                                continue;
                            break;
                        }
                    }
                    int end = args.Count > 0 ? args[^1].Span.End : open.End;
                    if(index < tokens.Count && tokens[index].Text == ")")
                        end = tokens[index++].End;
                    HlsxSourceSpan callSpan = SpanFrom(node.Span.Start, end);
                    string callee = node.SymbolName.Length > 0 ? node.SymbolName : node.Text.Trim();
                    string type = HlsxExpressionTypeFacts.InferCallType(callee, args);
                    node = new HlsxExpressionNode(HlsxExpressionNodeKind.Call, callSpan, type, Slice(callSpan), "", callee, HlsxExpressionReferenceKind.None, args);
                    continue;
                }
                if(tokens[index].Text == "[")
                {
                    Token open = tokens[index++];
                    HlsxExpressionNode subscript = ParseConditional();
                    int end = subscript.Span.End;
                    if(index < tokens.Count && tokens[index].Text == "]")
                        end = tokens[index++].End;
                    HlsxSourceSpan indexSpan = SpanFrom(node.Span.Start, end);
                    string type = HlsxExpressionTypeFacts.ElementType(node.HlslType);
                    node = new HlsxExpressionNode(HlsxExpressionNodeKind.Index, indexSpan, type, Slice(indexSpan), "[]", "", HlsxExpressionReferenceKind.None, new[] { node, subscript });
                    continue;
                }
                break;
            }
            return node;
        }

        HlsxExpressionNode ApplyMember(HlsxExpressionNode node, Token member)
        {
            HlsxSourceSpan memberSpan = SpanFrom(node.Span.Start, member.End);
            if(node.Kind == HlsxExpressionNodeKind.Reference && node.SymbolName.Length > 0)
            {
                string candidate = node.SymbolName + "." + member.Text;
                if(HlsxEngineValueCatalog.TryGet(candidate, out HlsxEngineValueSource engine))
                    return new HlsxExpressionNode(HlsxExpressionNodeKind.Reference, memberSpan, engine.HlslType, Slice(memberSpan), "", candidate, HlsxExpressionReferenceKind.EngineValue);
                if(node.ReferenceKind == HlsxExpressionReferenceKind.Unknown && string.IsNullOrWhiteSpace(node.HlslType))
                    return new HlsxExpressionNode(HlsxExpressionNodeKind.Reference, memberSpan, "", Slice(memberSpan), "", candidate, HlsxExpressionReferenceKind.Unknown);
            }
            string memberType = HlsxExpressionTypeFacts.InferMemberType(node.HlslType, member.Text);
            return new HlsxExpressionNode(HlsxExpressionNodeKind.MemberAccess, memberSpan, memberType, Slice(memberSpan), ".", member.Text, HlsxExpressionReferenceKind.None, new[] { node });
        }

        HlsxExpressionNode Reference(string name, HlsxSourceSpan tokenSpan)
        {
            if(HlsxEngineValueCatalog.TryGet(name, out HlsxEngineValueSource engine))
                return new HlsxExpressionNode(HlsxExpressionNodeKind.Reference, tokenSpan, engine.HlslType, Slice(tokenSpan), "", name, HlsxExpressionReferenceKind.EngineValue);
            if(references.TryGetParameter(name, out HlsxParameterReference parameter))
                return new HlsxExpressionNode(HlsxExpressionNodeKind.Reference, tokenSpan, parameter.HlslType, Slice(tokenSpan), "", name, HlsxExpressionReferenceKind.MaterialParameter);
            return new HlsxExpressionNode(HlsxExpressionNodeKind.Reference, tokenSpan, "", Slice(tokenSpan), "", name, HlsxExpressionReferenceKind.Unknown);
        }

        HlsxExpressionNode Literal(Token token, string type) => new(HlsxExpressionNodeKind.Literal, token.Span, type, Slice(token.Span), "", token.Text, HlsxExpressionReferenceKind.None);

        HlsxExpressionNode Unknown(HlsxSourceSpan unknownSpan, IReadOnlyList<HlsxExpressionNode>? children = null) => new(HlsxExpressionNodeKind.Unknown, unknownSpan, "", Slice(unknownSpan), "", "", HlsxExpressionReferenceKind.None, children);

        bool Match(string text)
        {
            if(index >= tokens.Count || !string.Equals(tokens[index].Text, text, StringComparison.Ordinal))
                return false;
            index++;
            return true;
        }

        string Slice(HlsxSourceSpan valueSpan)
        {
            if(valueSpan.Start < 0 || valueSpan.End > source.Length || valueSpan.IsEmpty)
                return "";
            return source.Substring(valueSpan.Start, valueSpan.Length);
        }

        static int GetPrecedence(string op) => op switch
        {
            "||" => 1,
            "&&" => 2,
            "|" => 3,
            "^" => 4,
            "&" => 5,
            "==" or "!=" => 6,
            "<" or "<=" or ">" or ">=" => 7,
            "<<" or ">>" => 8,
            "+" or "-" => 9,
            "*" or "/" or "%" => 10,
            _ => 0
        };

        static List<Token> Lex(string source, HlsxSourceSpan span)
        {
            List<Token> result = [];
            int i = span.Start;
            while(i < span.End)
            {
                char c = source[i];
                if(char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }
                if(HlsxIdentifierSyntax.IsStart(c))
                {
                    int start = i++;
                    while(i < span.End && HlsxIdentifierSyntax.IsPart(source[i]))
                        i++;
                    result.Add(new Token(TokenKind.Identifier, source.Substring(start, i - start), new HlsxSourceSpan(start, i - start)));
                    continue;
                }
                if(char.IsDigit(c) || (c == '.' && i + 1 < span.End && char.IsDigit(source[i + 1])))
                {
                    int start = i;
                    bool sawDot = c == '.';
                    i++;
                    while(i < span.End)
                    {
                        char n = source[i];
                        if(char.IsDigit(n)) { i++; continue; }
                        if(n == '.' && !sawDot) { sawDot = true; i++; continue; }
                        if(n is 'e' or 'E')
                        {
                            i++;
                            if(i < span.End && source[i] is '+' or '-')
                                i++;
                            while(i < span.End && char.IsDigit(source[i]))
                                i++;
                            break;
                        }
                        break;
                    }
                    while(i < span.End && source[i] is 'f' or 'F' or 'h' or 'H' or 'u' or 'U' or 'l' or 'L')
                        i++;
                    result.Add(new Token(TokenKind.Number, source.Substring(start, i - start), new HlsxSourceSpan(start, i - start)));
                    continue;
                }
                string? two = i + 1 < span.End ? ReadPairOperator(c, source[i + 1]) : null;
                if(two != null)
                {
                    result.Add(new Token(TokenKind.Operator, two, new HlsxSourceSpan(i, 2)));
                    i += 2;
                    continue;
                }
                TokenKind kind = c switch
                {
                    '(' => TokenKind.Punctuation,
                    ')' => TokenKind.Punctuation,
                    '[' => TokenKind.Punctuation,
                    ']' => TokenKind.Punctuation,
                    ',' => TokenKind.Punctuation,
                    '.' => TokenKind.Punctuation,
                    '?' => TokenKind.Punctuation,
                    ':' => TokenKind.Punctuation,
                    '+' or '-' or '*' or '/' or '%' or '!' or '~' or '<' or '>' or '&' or '|' or '^' => TokenKind.Operator,
                    _ => TokenKind.Unknown
                };
                result.Add(new Token(kind, c.ToString(), new HlsxSourceSpan(i, 1)));
                i++;
            }
            return result;
        }

        static string? ReadPairOperator(char first, char second) => (first, second) switch
        {
            ('&', '&') => "&&",
            ('|', '|') => "||",
            ('=', '=') => "==",
            ('!', '=') => "!=",
            ('<', '=') => "<=",
            ('>', '=') => ">=",
            ('<', '<') => "<<",
            ('>', '>') => ">>",
            ('+', '+') => "++",
            ('-', '-') => "--",
            _ => null
        };

        static HlsxSourceSpan SpanFrom(int start, int end) => new(start, Math.Max(0, end - start));

        readonly record struct Token(TokenKind Kind, string Text, HlsxSourceSpan Span)
        {
            public int Start => Span.Start;
            public int End => Span.End;
        }

        enum TokenKind
        {
            Unknown,
            Identifier,
            Number,
            Operator,
            Punctuation
        }
    }
}
