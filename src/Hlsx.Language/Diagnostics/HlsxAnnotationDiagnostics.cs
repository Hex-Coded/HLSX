using System.Text.RegularExpressions;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.Diagnostics;

public static class HlsxAnnotationDiagnostics
{
    public static void Validate(string? hlsl, ICollection<HlsxDiagnostic> diagnostics)
    {
        if(string.IsNullOrWhiteSpace(hlsl) || diagnostics == null)
            return;
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(hlsl);
        ValidateParameterAnnotations(snapshot, diagnostics);
        ValidateResourceAnnotations(snapshot, diagnostics);
    }

    static void ValidateParameterAnnotations(HlsxSourceSnapshot snapshot, ICollection<HlsxDiagnostic> diagnostics)
    {
        string hlsl = snapshot.Source;
        if(!HlslCBufferReader.TryFindCBufferByRegister(snapshot, C.CBuffer.UserRegister, out HlslCBufferBody body))
            return;
        List<HlslCBufferDeclaration> declarations = HlslCBufferReader.ReadDeclarations(body);
        for(int i = 0; i < declarations.Count; i++)
        {
            HlslCBufferDeclaration declaration = declarations[i];
            if(string.IsNullOrWhiteSpace(declaration.Comment))
                continue;
            int commentIndex = FindCommentIndex(hlsl, declaration);
            ValidateAnnotationSyntax(hlsl, declaration.Comment, commentIndex, declaration.Name, diagnostics);
            ValidateRangeAnnotation(hlsl, declaration, diagnostics);
            ValidateStepAnnotation(hlsl, declaration, diagnostics);
            ValidateHideIfAnnotation(hlsl, declaration, diagnostics);
        }
    }

    static void ValidateRangeAnnotation(string hlsl, HlslCBufferDeclaration declaration, ICollection<HlsxDiagnostic> diagnostics)
    {
        string comment = declaration.Comment;
        if(!HlsxAnnotationReader.HasTag(comment, C.Annotation.Range))
            return;
        int start = FindAttributeIndex(hlsl, declaration, C.Annotation.Range);
        if(!HlsxAnnotationReader.TryGetFirstTwoArgs(comment, C.Annotation.Range, out string minRaw, out string maxRaw))
        {
            diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.InvalidRangeAnnotation, $"Invalid [Range] annotation on '{declaration.Name}'. Expected [Range(min,max)].", hlsl, start, C.Annotation.Range.Length + 2, declaration.Name));
            return;
        }
        bool minOk = HlsxAnnotationReader.TryParseFloat(minRaw, out float min);
        bool maxOk = HlsxAnnotationReader.TryParseFloat(maxRaw, out float max);
        if(!minOk || !maxOk || max <= min)
            diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.InvalidRangeAnnotation, $"Invalid [Range] annotation on '{declaration.Name}'. Range values must be numeric and max must be greater than min.", hlsl, start, C.Annotation.Range.Length + 2, declaration.Name));
    }

    static void ValidateStepAnnotation(string hlsl, HlslCBufferDeclaration declaration, ICollection<HlsxDiagnostic> diagnostics)
    {
        string comment = declaration.Comment;
        if(!HlsxAnnotationReader.HasTag(comment, C.Annotation.Step))
            return;
        int start = FindAttributeIndex(hlsl, declaration, C.Annotation.Step);
        if(!HlsxAnnotationReader.TryGetFirstArgs(comment, C.Annotation.Step, out string stepRaw))
        {
            diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.InvalidStepAnnotation, $"Invalid [Step] annotation on '{declaration.Name}'. Expected [Step(value)].", hlsl, start, C.Annotation.Step.Length + 2, declaration.Name));
            return;
        }
        if(!HlsxAnnotationReader.TryParseFloat(stepRaw, out float step) || step <= 0f)
            diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.InvalidStepAnnotation, $"Invalid [Step] annotation on '{declaration.Name}'. Step must be a positive numeric value.", hlsl, start, C.Annotation.Step.Length + 2, declaration.Name));
    }

    static void ValidateHideIfAnnotation(string hlsl, HlslCBufferDeclaration declaration, ICollection<HlsxDiagnostic> diagnostics)
    {
        string comment = declaration.Comment;
        if(!HlsxAnnotationReader.HasTag(comment, C.Annotation.HideIf))
            return;
        int start = FindAttributeIndex(hlsl, declaration, C.Annotation.HideIf);
        List<string> args = HlsxAnnotationReader.GetArgs(comment, C.Annotation.HideIf);
        if(args.Count == 0)
        {
            diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.InvalidHideIfAnnotation, $"Invalid [HideIf] annotation on '{declaration.Name}'. Expected [HideIf(expression)].", hlsl, start, C.Annotation.HideIf.Length + 2, declaration.Name));
            return;
        }
        for(int i = 0; i < args.Count; i++)
        {
            string expression = args[i];
            if(HideIfParser.Parse(expression) != null)
                continue;
            diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.InvalidHideIfAnnotation, $"Invalid [HideIf] annotation on '{declaration.Name}'. Could not parse expression '{expression}'.", hlsl, start, C.Annotation.HideIf.Length + 2, declaration.Name));
        }
    }

    static void ValidateResourceAnnotations(HlsxSourceSnapshot snapshot, ICollection<HlsxDiagnostic> diagnostics)
    {
        string hlsl = snapshot.Source;
        string codeOnly = snapshot.CodeMask;
        MatchCollection matches = HlsxSourcePatterns.BindableTextureCodeDeclRegex.Matches(codeOnly);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsTopLevelPosition(match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length) || !HlsxRegisterSyntax.IsDefaultSpace(match))
                continue;
            string name = match.Groups["name"].Value;
            if(!snapshot.TryGetTrailingLineComment(match.Index + match.Length, out string comment, out int commentStart))
                continue;
            ValidateAnnotationSyntax(hlsl, comment, commentStart, name, diagnostics);
            List<HlsxAnnotationTag> tags = HlsxAnnotationReader.ReadTags(comment);
            for(int t = 0; t < tags.Count; t++)
            {
                HlsxAnnotationTag tag = tags[t];
                if(!tag.Is(C.Annotation.Media) && !tag.Is(C.Annotation.AudioTexture) && !tag.Is(C.Annotation.LiveAudio))
                    continue;
                if(!tag.HasArgs)
                    continue;
                List<string> args = HlsxAnnotationReader.SplitCsvItems(tag.Args);
                if(args.Count > 0 && !string.IsNullOrWhiteSpace(HlsxAnnotationReader.TrimOptionalQuotes(args[0])))
                    continue;
                int start = FindAttributeIndexNear(hlsl, commentStart, tag.Name);
                diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.EmptyResourceLabel, $"Empty [{tag.Name}] label on resource '{name}'. Use [{tag.Name}(\"Display Name\")] or omit the args.", hlsl, start, tag.Name.Length + 2, name));
            }
        }
    }

    static void ValidateAnnotationSyntax(string hlsl, string comment, int commentStartIndex, string targetName, ICollection<HlsxDiagnostic> diagnostics)
    {
        if(string.IsNullOrWhiteSpace(comment))
            return;
        int depth = 0;
        int firstBadIndex = -1;
        for(int i = 0; i < comment.Length; i++)
        {
            if(comment[i] == '[')
            {
                if(depth > 0 && firstBadIndex < 0)
                    firstBadIndex = i;
                depth++;
                continue;
            }
            if(comment[i] != ']')
                continue;
            depth--;
            if(depth < 0)
            {
                firstBadIndex = i;
                break;
            }
        }
        if(depth == 0 && firstBadIndex < 0)
            return;
        int absolute = commentStartIndex >= 0 && firstBadIndex >= 0 ? commentStartIndex + firstBadIndex : commentStartIndex;
        diagnostics.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.InvalidAnnotationSyntax, $"Invalid annotation syntax near '{targetName}'. Check for unmatched '[' or ']'.", hlsl, absolute, 1, targetName));
    }

    static int FindCommentIndex(string source, HlslCBufferDeclaration declaration)
    {
        if(declaration.CommentStart >= 0)
            return declaration.CommentStart;
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(declaration.OriginalLine))
            return -1;
        int lineIndex = source.IndexOf(declaration.OriginalLine, StringComparison.Ordinal);
        if(lineIndex < 0)
            return -1;
        int commentIndexInLine = HlsxSourceText.FindLineCommentIndex(declaration.OriginalLine);
        return commentIndexInLine < 0 ? lineIndex : lineIndex + commentIndexInLine;
    }

    static int FindAttributeIndex(string source, HlslCBufferDeclaration declaration, string attributeName)
    {
        int commentIndex = FindCommentIndex(source, declaration);
        return commentIndex < 0 ? FindAttributeIndexNear(source, 0, attributeName) : FindAttributeIndexNear(source, commentIndex, attributeName);
    }

    static int FindAttributeIndexNear(string source, int startIndex, string attributeName)
    {
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(attributeName))
            return -1;
        if(startIndex < 0 || startIndex >= source.Length)
            startIndex = 0;
        string needle = "[" + attributeName;
        int index = source.IndexOf(needle, startIndex, StringComparison.OrdinalIgnoreCase);
        return index >= 0 ? index : source.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
    }
}
