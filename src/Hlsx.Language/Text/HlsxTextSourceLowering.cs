using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Text;

internal static class HlsxTextSourceLowering
{
    static readonly Regex Calls = new(@"\bText\s*\.\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\(", RegexOptions.CultureInvariant);
    static readonly Regex Identifier = new(@"[A-Za-z_][A-Za-z0-9_]*", RegexOptions.CultureInvariant);
    static readonly Regex StringDeclaration = new(@"\b(?:const\s+)?string\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*(?<end>=|;)", RegexOptions.CultureInvariant);

    internal static bool MayUseText(string source) => source.IndexOf("Text", StringComparison.Ordinal) >= 0 && Calls.IsMatch(source) && Calls.IsMatch(HlsxSourceScanner.MaskNonCode(source));

    internal static HlsxTextPlan Lower(string source)
    {
        if(source.IndexOf("string", StringComparison.Ordinal) < 0 && (source.IndexOf("Text", StringComparison.Ordinal) < 0 || !Calls.IsMatch(source)))
            return new HlsxTextPlan(source, []);
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string mask = snapshot.CodeMask;
        MatchCollection calls = Calls.Matches(mask);
        List<HlsxSourceReplacement> edits = [];
        List<Declaration> declarations = [];
        List<HlsxTextRequest> requests = [];
        HlslCBufferReader.TryFindCBufferByRegister(snapshot, HlsxConventions.CBuffer.UserRegister, out HlslCBufferBody buffer);
        bool hasBuffer = buffer.Body != null;
        int bufferStringCount = 0;
        foreach(Match declaration in StringDeclaration.Matches(mask))
        {
            int start = declaration.Index;
            int semicolon = mask.IndexOf(';', start);
            if(semicolon < 0)
                throw Error("Expected a semicolon after the string declaration.");
            bool material = hasBuffer && start >= buffer.BodyStart && start < buffer.BodyEnd;
            Group end = declaration.Groups["end"];
            string name = declaration.Groups["name"].Value;
            string value = "";
            if(end.Value == "=")
            {
                string initializer = snapshot.CommentMask.Substring(end.Index + 1, semicolon - end.Index - 1).Trim();
                if(!HlsxStringLiteral.TryParse(initializer, out value))
                    throw Error($"String '{name}' requires a quoted literal initializer.");
            }
            else if(!material)
                throw Error($"Local string '{name}' requires a quoted literal initializer.");

            (int scopeStart, int scopeEnd) = material ? (0, source.Length) : FindScope(mask, start);
            if(!material && scopeStart == 0)
                throw Error("Strings must be declared as b0 material parameters or literal-initialized local variables.");
            string comment = material ? snapshot.GetTrailingLineComment(semicolon + 1) : "";
            string defaultFontFamily = material ? ReadDefaultFontFamily(comment) : "";
            HlsxTextLayoutOptions layout = material ? ReadLayout(comment) : HlsxTextLayoutOptions.Default;
            declarations.Add(new Declaration(name, new HlsxTextValue(value, material ? name : null), defaultFontFamily, layout, start, scopeStart, scopeEnd, material));
            edits.Add(new HlsxSourceReplacement(start, semicolon + 1, Blank(source.Substring(start, semicolon + 1 - start))));
            if(material)
                bufferStringCount++;
        }

        // Removing the last physical member must not leave an empty native cbuffer.
        if(bufferStringCount > 0 && HlslCBufferReader.ReadDeclarations(buffer).Count == bufferStringCount)
        {
            int bufferStart = mask.LastIndexOf("cbuffer", buffer.BodyStart, StringComparison.OrdinalIgnoreCase);
            int bufferEnd = buffer.BodyEnd + 1;
            while(bufferEnd < mask.Length && char.IsWhiteSpace(mask[bufferEnd]))
                bufferEnd++;
            if(bufferEnd < mask.Length && mask[bufferEnd] == ';')
                bufferEnd++;
            edits.RemoveAll(edit => edit.Start >= buffer.BodyStart && edit.End <= buffer.BodyEnd);
            edits.Add(new HlsxSourceReplacement(bufferStart, bufferEnd, Blank(source.Substring(bufferStart, bufferEnd - bufferStart))));
        }

        foreach(Match match in calls)
        {
            string name = match.Groups["name"].Value;
            int open = match.Index + match.Length - 1;
            int close = HlsxTextStructure.FindMatchingForward(mask, open, '(', ')');
            if(close < 0)
                throw Error($"Text.{name} has unmatched parentheses.");
            List<ArgumentRange> args = SplitArguments(mask, open, close);
            int count = args.Count;
            bool number = name == "NumberMask";
            bool measure = name == "Measure";
            if(!HlsxTextFunctionRegistry.TryResolve("Text." + name, count, out HlsxTextFunctionSpec spec))
                throw Error($"No Text.{name} overload accepts {count} arguments.");
            bool hasFont = spec.Parameters.Last() == "string fontFamily";

            string inheritedFontFamily = "";
            HlsxTextLayoutOptions inheritedLayout = HlsxTextLayoutOptions.Default;
            HlsxTextValue content = number
                ? count >= 4 ? Resolve(args[3], match.Index, out _, out _) : new HlsxTextValue("0")
                : Resolve(args[measure ? 0 : 1], match.Index, out inheritedFontFamily, out inheritedLayout);
            HlsxTextValue font = hasFont
                ? Resolve(args[count - 1], match.Index, out _, out _)
                : new HlsxTextValue(inheritedFontFamily);
            if(number && !HlsxTextNumberFormat.TryParse(content.DefaultValue, out _))
                throw Error($"Unsupported Text.NumberMask format '{content.DefaultValue}'.");

            HlsxTextRequest request = new(content, font, number) { Layout = inheritedLayout };
            int row = requests.IndexOf(request);
            if(row < 0)
            {
                if(requests.Count == HlsxTextPlan.MaximumRequests)
                    throw Error($"A shader supports at most {HlsxTextPlan.MaximumRequests} distinct text requests.");
                row = requests.Count;
                requests.Add(request);
            }

            edits.Add(new HlsxSourceReplacement(match.Index, open + 1, "HlsxText" + name + "(" + row.ToString(System.Globalization.CultureInfo.InvariantCulture) + "u, "));
            if(number)
            {
                if(count > 3)
                    edits.Add(new HlsxSourceReplacement(args[2].End, close, Blank(source.Substring(args[2].End, close - args[2].End))));
            }
            else
            {
                int textIndex = measure ? 0 : 1;
                edits.Add(new HlsxSourceReplacement(args[textIndex].Start, args[textIndex + 1].Start, Blank(source.Substring(args[textIndex].Start, args[textIndex + 1].Start - args[textIndex].Start))));
                if(hasFont)
                    edits.Add(new HlsxSourceReplacement(args[count - 2].End, close, Blank(source.Substring(args[count - 2].End, close - args[count - 2].End))));
            }
        }

        if(requests.Count == 0 && edits.Count == 0)
            return new HlsxTextPlan(source, []);

        if(requests.Count > 0)
        {
            if(HlsxRegisterSyntax.ContainsDefaultSpaceRegister(source, 't', HlsxTextPlan.TextureSlot))
                throw Error($"Text requires register(t{HlsxTextPlan.TextureSlot}); move the authored resource to another slot.");
            if(Regex.IsMatch(mask, @"\bHlsxText\w*\b"))
                throw Error("The shader declares a reserved generated text identifier.");
        }

        foreach(Match token in declarations.Count == 0 ? Array.Empty<Match>() : Identifier.Matches(mask).Cast<Match>())
        {
            if(!declarations.Any(declaration => declaration.Name == token.Value && (declaration.Material || declaration.Position <= token.Index) && token.Index >= declaration.ScopeStart && token.Index < declaration.ScopeEnd))
                continue;
            if(!edits.Any(edit => edit.Start <= token.Index && edit.End >= token.Index + token.Length))
                throw Error($"String '{token.Value}' is CPU-owned and may only be passed to Text functions.");
        }

        if(!HlsxSourceEditWriter.TryApply(source, edits, out string finalSource))
            throw Error("Text arguments must be literals or declared strings, not nested string expressions.");
        return new HlsxTextPlan(finalSource, requests);

        HlsxTextValue Resolve(ArgumentRange range, int position, out string defaultFontFamily, out HlsxTextLayoutOptions layout)
        {
            defaultFontFamily = "";
            layout = HlsxTextLayoutOptions.Default;
            string expression = snapshot.CommentMask.Substring(range.Start, range.End - range.Start).Trim();
            if(HlsxStringLiteral.TryParse(expression, out string literal))
                return new HlsxTextValue(literal);
            Declaration? found = declarations.Where(declaration => declaration.Name == expression && (declaration.Material || declaration.Position < position) && position >= declaration.ScopeStart && position < declaration.ScopeEnd).OrderByDescending(declaration => declaration.ScopeStart)
                .ThenByDescending(declaration => declaration.Position).FirstOrDefault();
            if(found != null)
            {
                defaultFontFamily = found.DefaultFontFamily;
                layout = found.Layout;
                return found.Value;
            }
            throw Error("Text arguments require a quoted string literal or a declared material/local string.");
        }
    }

    static string ReadDefaultFontFamily(string comment)
    {
        if(!HlsxAnnotationReader.TryGetFirstArgs(comment, HlsxConventions.Annotation.FontFamily, out string raw))
            return "";

        raw = raw.Trim();
        if(HlsxStringLiteral.TryParse(raw, out string family))
            return family.Trim();

        // Preserve unquoted font-family syntax.
        return raw.Contains('"') || raw.Contains(',') ? "" : raw;
    }

    static HlsxTextLayoutOptions ReadLayout(string comment)
    {
        // Keep invalid values out of the worker and bound logical distances to
        // the maximum representable texture extent at the fixed raster scale.
        float maximumEm = (float)HlsxTextAtlasLayout.MaximumDimension / HlsxTextAtlasLayout.RasterSize;
        return new HlsxTextLayoutOptions(
            ReadFloat(HlsxConventions.Annotation.LetterSpacing, 0f, -maximumEm, maximumEm),
            ReadFloat(HlsxConventions.Annotation.LineHeight, 1f, float.Epsilon, maximumEm),
            ReadChoice(HlsxConventions.Annotation.TextAlign, HlsxTextAlignment.Left),
            ReadFloat(HlsxConventions.Annotation.WrapWidth, 0f, 0f, maximumEm),
            ReadChoice(HlsxConventions.Annotation.TextDirection, HlsxTextDirection.Horizontal));

        float ReadFloat(string name, float fallback, float min, float max)
        {
            if(!HlsxAnnotationReader.TryGetFirstArgs(comment, name, out string raw))
                return fallback;
            if(!float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || !float.IsFinite(value) || value < min || value > max)
                throw Error($"[{name}] requires a finite numeric literal between {min.ToString(CultureInfo.InvariantCulture)} and {max.ToString(CultureInfo.InvariantCulture)}.");
            return value;
        }

        X ReadChoice<X>(string name, X fallback) where X : struct, Enum
        {
            if(!HlsxAnnotationReader.TryGetFirstArgs(comment, name, out string raw))
                return fallback;
            string[] choices = Enum.GetNames(typeof(X));
            if(HlsxStringLiteral.TryParse(raw.Trim(), out string literal) && choices.Any(choice => choice.Equals(literal, StringComparison.OrdinalIgnoreCase)) && Enum.TryParse(literal, true, out X value))
                return value;
            throw Error($"[{name}] requires one of: {string.Join(", ", choices)}.");
        }
    }

    static (int Start, int End) FindScope(string mask, int position)
    {
        Stack<int> stack = new();
        for(int i = 0; i < position; i++)
        {
            if(mask[i] == '{')
                stack.Push(i);
            else if(mask[i] == '}' && stack.Count != 0)
                stack.Pop();
        }
        if(stack.Count == 0)
            return (0, mask.Length);
        int start = stack.Peek();
        int end = HlsxTextStructure.FindMatchingForward(mask, start, '{', '}');
        return (start, end < 0 ? mask.Length : end);
    }

    static List<ArgumentRange> SplitArguments(string mask, int open, int close)
    {
        List<ArgumentRange> result = [];
        int start = open + 1;
        int depth = 0;
        for(int i = start; i < close; i++)
        {
            char c = mask[i];
            if(c is '(' or '[' or '{')
                depth++;
            else if(c is ')' or ']' or '}')
                depth--;
            else if(c == ',' && depth == 0)
            {
                result.Add(new ArgumentRange(start, i));
                start = i + 1;
            }
        }
        if(start < close)
            result.Add(new ArgumentRange(start, close));
        return result;
    }

    static string Blank(string value) => new(value.Select(c => c is '\r' or '\n' ? c : ' ').ToArray());
    static InvalidOperationException Error(string message) => new("HLSX text: " + message);
    sealed record Declaration(string Name, HlsxTextValue Value, string DefaultFontFamily, HlsxTextLayoutOptions Layout, int Position, int ScopeStart, int ScopeEnd, bool Material);
    readonly record struct ArgumentRange(int Start, int End);
}
