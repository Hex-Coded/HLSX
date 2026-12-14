using System.Globalization;
using System.Text.RegularExpressions;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
using Hlsx.Language.StandardLibrary;

namespace Hlsx.Language.Multipass;

public static class HlsxPassGraphParser
{
    const int MaximumTextureDimension = HlsxPassTextureDeclaration.MaximumDimension;
    static readonly Regex PassTextureDeclarationRegex = new(@"^\s*Texture2D\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*;\s*$", RegexOptions.Compiled);
    static readonly Regex PassFunctionRegex = new(@"^\s*float4\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\(\s*float4\s+[A-Za-z_][A-Za-z0-9_]*\s*:\s*SV_POSITION\s*\)\s*:\s*SV_TARGET\d*\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex TextureRegisterRegex = new(@"\bregister\s*\(\s*t\s*(?<slot>\d+)" + HlsxRegisterSyntax.OptionalSpacePattern + @"\s*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static HlsxPassGraph Parse(string? source) => Parse(source, null);

    public static HlsxPassGraph Parse(string? source, List<HlsxDiagnostic>? diagnostics)
    {
        string hlsl = source ?? "";
        if(hlsl.Length == 0)
            return HlsxPassGraph.Empty;

        List<HlsxDiagnostic> sink = diagnostics ?? [];
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(hlsl);
        string codeMask = snapshot.CodeMask;
        List<PendingTexture> pendingTextures = [];
        List<PendingPass> pendingPasses = [];

        ScanAnnotatedLines(snapshot, sink, pendingTextures, pendingPasses);

        if(pendingTextures.Count == 0 && pendingPasses.Count == 0)
            return HlsxPassGraph.Empty;

        pendingTextures.Sort(static (a, b) => a.SourceOrder.CompareTo(b.SourceOrder));
        pendingPasses.Sort(static (a, b) => a.SourceOrder.CompareTo(b.SourceOrder));

        HashSet<int> usedSlots = CollectExplicitTextureSlots(codeMask);
        usedSlots.Add(C.Multipass.DefaultAudioWaveformSlot);
        usedSlots.Add(C.Multipass.DynamicMetricCollectionSlot);
        usedSlots.Add(C.Multipass.DefaultAudioSpectrumSlot);
        if(Hlsx.Language.Text.HlsxTextPlan.MayUseText(codeMask))
            usedSlots.Add(Hlsx.Language.Text.HlsxTextPlan.TextureSlot);

        List<HlsxPassTextureDeclaration> textures = BuildTextures(hlsl, sink, pendingTextures, usedSlots);
        List<HlsxPassDeclaration> passes = BuildPasses(snapshot, sink, pendingPasses, textures);
        ValidateGraph(hlsl, sink, textures, passes);

        return new HlsxPassGraph(textures, passes);
    }

    static void ScanAnnotatedLines(HlsxSourceSnapshot snapshot, List<HlsxDiagnostic> diagnostics, List<PendingTexture> textures, List<PendingPass> passes)
    {
        string source = snapshot.Source;
        string codeMask = snapshot.CodeMask;
        int lineStart = 0;
        while(lineStart <= source.Length)
        {
            int lineEnd = source.IndexOf('\n', lineStart);
            if(lineEnd < 0)
                lineEnd = source.Length;

            int length = lineEnd - lineStart;
            string line = source.Substring(lineStart, length);
            int commentIndex = snapshot.FindFirstLineCommentIndex(lineStart, length);
            int commentOffset = commentIndex >= 0 ? commentIndex - lineStart : -1;
            if(commentOffset >= 0)
            {
                string comment = line[commentOffset..];
                string declarationPrefix = codeMask.Substring(lineStart, commentOffset);
                if(string.IsNullOrWhiteSpace(declarationPrefix) && LooksLikeCommentedOutMultipassDeclaration(comment))
                {
                    if(lineEnd >= source.Length)
                        break;
                    lineStart = lineEnd + 1;
                    continue;
                }
                List<HlsxAnnotationTag> tags = HlsxAnnotationReader.ReadTags(comment);
                for(int i = 0; i < tags.Count; i++)
                {
                    HlsxAnnotationTag tag = tags[i];
                    if(tag.Is(C.Annotation.PassTexture))
                        ParsePassTextureLine(source, codeMask, line, lineStart, commentOffset, tag, diagnostics, textures);
                    else if(tag.Is(C.Annotation.Pass))
                        ParsePassLine(snapshot, line, lineStart, lineEnd, commentOffset, tag, diagnostics, passes);
                }

                if(comment.Contains("[PassTexture", StringComparison.OrdinalIgnoreCase) && !tags.Any(tag => tag.Is(C.Annotation.PassTexture)))
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, "Malformed [PassTexture] annotation.", source, lineStart + commentOffset, Math.Max(1, line.Length - commentOffset), C.Annotation.PassTexture));

                if(comment.Contains("[Pass", StringComparison.OrdinalIgnoreCase) && !comment.Contains("[PassTexture", StringComparison.OrdinalIgnoreCase) && !tags.Any(tag => tag.Is(C.Annotation.Pass)))
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, "Malformed [Pass(...)] annotation.", source, lineStart + commentOffset, Math.Max(1, line.Length - commentOffset), C.Annotation.Pass));
            }

            if(lineEnd >= source.Length)
                break;
            lineStart = lineEnd + 1;
        }
    }

    static void ParsePassTextureLine(string source, string codeMask, string line, int lineStart, int commentOffset, HlsxAnnotationTag tag, List<HlsxDiagnostic> diagnostics, List<PendingTexture> textures)
    {
        string declarationText = codeMask.Substring(lineStart, commentOffset);
        Match match = PassTextureDeclarationRegex.Match(declarationText);
        if(!match.Success)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, "[PassTexture] must be on the same line as an unregistered Texture2D declaration, for example `Texture2D blur; // [PassTexture]`.", source, lineStart, Math.Max(1, commentOffset), C.Annotation.PassTexture));
            return;
        }

        string name = match.Groups["name"].Value;
        int semicolonRelative = declarationText.LastIndexOf(';');
        if(semicolonRelative < 0)
            return;

        bool persistent = false;
        bool scaleSpecified = false;
        float scale = 1f;
        int? width = null;
        int? height = null;
        HlsxPassTextureFormat format = HlsxPassTextureFormat.RGBA16Float;
        HashSet<string> specifiedOptions = new(StringComparer.OrdinalIgnoreCase);
        bool valid = true;

        if(tag.HasArgs)
        {
            List<string> options = HlsxAnnotationReader.SplitCsvItems(tag.Args);
            for(int i = 0; i < options.Count; i++)
            {
                string option = options[i].Trim();
                if(option.Equals("Persistent", StringComparison.OrdinalIgnoreCase))
                {
                    if(!specifiedOptions.Add("Persistent"))
                    {
                        AddDuplicateTextureOption(source, diagnostics, lineStart, line.Length, "Persistent", name);
                        valid = false;
                    }
                    persistent = true;
                    continue;
                }

                int equals = option.IndexOf('=');
                if(equals <= 0 || equals >= option.Length - 1)
                {
                    AddInvalidTextureOption(source, diagnostics, lineStart, line.Length, option);
                    valid = false;
                    continue;
                }

                string key = option[..equals].Trim();
                string value = HlsxAnnotationReader.TrimOptionalQuotes(option[(equals + 1)..]);

                if(IsKnownTextureOption(key) && !specifiedOptions.Add(key))
                {
                    AddDuplicateTextureOption(source, diagnostics, lineStart, line.Length, key, name);
                    valid = false;
                    continue;
                }

                if(key.Equals("Persistent", StringComparison.OrdinalIgnoreCase))
                {
                    if(!bool.TryParse(value, out persistent))
                    {
                        AddInvalidTextureOption(source, diagnostics, lineStart, line.Length, option);
                        valid = false;
                    }
                    continue;
                }

                if(key.Equals("Scale", StringComparison.OrdinalIgnoreCase))
                {
                    if(!TryParseFloat(value, out scale) || !float.IsFinite(scale) || scale <= 0f || scale > 8f)
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, "PassTexture Scale must be greater than 0 and no greater than 8.", source, lineStart, line.Length, name));
                        valid = false;
                    }
                    scaleSpecified = true;
                    continue;
                }

                if(key.Equals("Width", StringComparison.OrdinalIgnoreCase))
                {
                    if(!TryParseDimension(value, out int parsedWidth))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, $"PassTexture Width must be an integer from 1 through {MaximumTextureDimension}.", source, lineStart, line.Length, name));
                        valid = false;
                    }
                    else
                        width = parsedWidth;
                    continue;
                }

                if(key.Equals("Height", StringComparison.OrdinalIgnoreCase))
                {
                    if(!TryParseDimension(value, out int parsedHeight))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, $"PassTexture Height must be an integer from 1 through {MaximumTextureDimension}.", source, lineStart, line.Length, name));
                        valid = false;
                    }
                    else
                        height = parsedHeight;
                    continue;
                }

                if(key.Equals("Format", StringComparison.OrdinalIgnoreCase))
                {
                    bool namedFormat = Enum.GetNames(typeof(HlsxPassTextureFormat)).Any(name => string.Equals(name, value, StringComparison.OrdinalIgnoreCase));
                    if(!namedFormat || !Enum.TryParse(value, ignoreCase: true, out format))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, $"Unknown pass texture format '{value}'. Supported formats: R32Float, RG32Float, RGBA16Float, RGBA32Float.", source, lineStart, line.Length, name));
                        valid = false;
                    }
                    continue;
                }

                AddInvalidTextureOption(source, diagnostics, lineStart, line.Length, option);
                valid = false;
            }
        }

        if(width.HasValue != height.HasValue)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, "PassTexture Width and Height must be provided together.", source, lineStart, line.Length, name));
            valid = false;
        }

        if(scaleSpecified && width.HasValue)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, "PassTexture Scale cannot be combined with Width and Height.", source, lineStart, line.Length, name));
            valid = false;
        }

        if(valid)
            textures.Add(new PendingTexture(name, persistent, scale, width, height, format, lineStart, lineStart + semicolonRelative));
    }

    static void ParsePassLine(HlsxSourceSnapshot snapshot, string line, int lineStart, int lineEnd, int commentOffset, HlsxAnnotationTag tag, List<HlsxDiagnostic> diagnostics, List<PendingPass> passes)
    {
        string source = snapshot.Source;
        string codeMask = snapshot.CodeMask;
        string signatureText = codeMask.Substring(lineStart, commentOffset);
        Match match = PassFunctionRegex.Match(signatureText);
        if(!match.Success)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, "[Pass(...)] must be on the same line as `float4 Entry(float4 pos : SV_POSITION) : SV_TARGET`.", source, lineStart, Math.Max(1, commentOffset), C.Annotation.Pass));
            return;
        }

        string entryPoint = match.Groups["name"].Value;
        if(string.Equals(entryPoint, C.Shader.EntryPoint, StringComparison.Ordinal))
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, "The final `main` entry point cannot also be annotated as an intermediate pass.", source, lineStart + match.Groups["name"].Index, entryPoint.Length, entryPoint));
            return;
        }

        string output = "";
        bool outputSpecified = false;
        bool valid = true;
        if(!tag.HasArgs)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, "[Pass] requires Output=<passTextureName>.", source, lineStart, line.Length, entryPoint));
            return;
        }

        List<string> options = HlsxAnnotationReader.SplitCsvItems(tag.Args);
        for(int i = 0; i < options.Count; i++)
        {
            string option = options[i].Trim();
            int equals = option.IndexOf('=');
            if(equals <= 0 || equals >= option.Length - 1)
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, $"Invalid Pass option '{option}'. Expected Output=<passTextureName>.", source, lineStart, line.Length, entryPoint));
                valid = false;
                continue;
            }

            string key = option[..equals].Trim();
            string value = HlsxAnnotationReader.TrimOptionalQuotes(option[(equals + 1)..]);
            if(key.Equals("Output", StringComparison.OrdinalIgnoreCase))
            {
                if(outputSpecified)
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, "Pass Output may be specified only once.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                }
                outputSpecified = true;
                output = value;
            }
            else
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, $"Unknown Pass option '{key}'. V1 supports only Output.", source, lineStart, line.Length, entryPoint));
                valid = false;
            }
        }

        if(string.IsNullOrWhiteSpace(output))
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, "[Pass] requires a non-empty Output texture name.", source, lineStart, line.Length, entryPoint));
            valid = false;
        }
        else if(!Regex.IsMatch(output, @"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.None, TimeSpan.FromMilliseconds(50)))
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, $"Pass Output '{output}' is not a valid HLSL identifier.", source, lineStart, line.Length, entryPoint));
            valid = false;
        }

        int bodyOpen = snapshot.FindNextNonWhitespace(Math.Min(source.Length, lineEnd));
        if(bodyOpen < 0 || codeMask[bodyOpen] != '{')
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, $"Could not find the function body for pass '{entryPoint}'.", source, lineStart, line.Length, entryPoint));
            return;
        }

        int bodyClose = snapshot.FindMatchingBrace(bodyOpen);
        if(bodyClose < 0)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassAnnotation, $"Pass '{entryPoint}' has an unterminated function body.", source, bodyOpen, 1, entryPoint));
            return;
        }

        if(valid)
            passes.Add(new PendingPass(entryPoint, output, lineStart, bodyOpen + 1, bodyClose));
    }

    static List<HlsxPassTextureDeclaration> BuildTextures(string source, List<HlsxDiagnostic> diagnostics, List<PendingTexture> pending, HashSet<int> usedSlots)
    {
        List<HlsxPassTextureDeclaration> result = new(pending.Count);
        HashSet<string> names = new(StringComparer.Ordinal);
        int nextSlot = C.Multipass.HighestAssignableTextureSlot;

        for(int i = 0; i < pending.Count; i++)
        {
            PendingTexture item = pending[i];
            if(!names.Add(item.Name))
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.DuplicatePassTextureName, $"Duplicate pass texture name '{item.Name}'.", source, item.SourceOrder, item.Name.Length, item.Name));
                continue;
            }

            while(nextSlot >= 0 && usedSlots.Contains(nextSlot))
                nextSlot--;

            if(nextSlot < 0)
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.PassTextureSlotUnavailable, $"No free DX11 pixel-shader texture slot is available for pass texture '{item.Name}'.", source, item.SourceOrder, item.Name.Length, item.Name));
                continue;
            }

            int slot = nextSlot--;
            usedSlots.Add(slot);
            result.Add(new HlsxPassTextureDeclaration(item.Name, item.Persistent, item.Scale, item.Width, item.Height, item.Format, slot, item.SourceOrder, item.SemicolonIndex));
        }

        return result;
    }

    static List<HlsxPassDeclaration> BuildPasses(HlsxSourceSnapshot snapshot, List<HlsxDiagnostic> diagnostics, List<PendingPass> pending, IReadOnlyList<HlsxPassTextureDeclaration> textures)
    {
        string source = snapshot.Source;
        string codeMask = snapshot.CodeMask;
        List<HlsxPassDeclaration> result = new(pending.Count);
        if(pending.Count == 0)
            return result;

        IReadOnlyList<HlsxStandardLibraryStageFunction> functions = textures.Count == 0 ? [] : HlsxStandardLibraryStageReachability.BuildDependencyGraph(snapshot);
        Dictionary<int, HlsxStandardLibraryStageFunction> byBody = functions.ToDictionary(function => function.BodyOpen);
        Dictionary<HlsxStandardLibraryStageFunction, HashSet<string>> directReads = [];
        HashSet<string> entryPoints = new(StringComparer.Ordinal);
        for(int i = 0; i < pending.Count; i++)
        {
            PendingPass item = pending[i];
            if(!entryPoints.Add(item.EntryPoint))
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.DuplicatePassEntryPoint, $"Duplicate pass entry point '{item.EntryPoint}'.", source, item.SourceOrder, item.EntryPoint.Length, item.EntryPoint));
                continue;
            }

            HashSet<string> reads = CollectTextureReads(codeMask, item.BodyStart, item.BodyEnd, textures);
            if(byBody.TryGetValue(item.BodyStart - 1, out HlsxStandardLibraryStageFunction? root))
            {
                HashSet<HlsxStandardLibraryStageFunction> visited = new() { root };
                Stack<HlsxStandardLibraryStageFunction> work = new(root.Callees);
                while(work.Count > 0)
                {
                    HlsxStandardLibraryStageFunction function = work.Pop();
                    if(!visited.Add(function))
                        continue;
                    if(!directReads.TryGetValue(function, out HashSet<string>? helperReads))
                    {
                        helperReads = CollectTextureReads(codeMask, function.BodyOpen + 1, function.BodyClose, textures);
                        directReads.Add(function, helperReads);
                    }
                    reads.UnionWith(helperReads);
                    foreach(HlsxStandardLibraryStageFunction callee in function.Callees)
                        work.Push(callee);
                }
            }

            // Preserve declaration order regardless of helper traversal.
            result.Add(new HlsxPassDeclaration(item.EntryPoint, item.Output, Array.AsReadOnly(textures.Where(texture => reads.Contains(texture.Name)).Select(texture => texture.Name).ToArray()), item.SourceOrder));
        }
        return result;
    }

    static HashSet<string> CollectTextureReads(string codeMask, int start, int end, IReadOnlyList<HlsxPassTextureDeclaration> textures)
    {
        HashSet<string> reads = new(StringComparer.Ordinal);
        string body = codeMask.Substring(start, Math.Max(0, end - start));
        foreach(HlsxPassTextureDeclaration texture in textures)
            if(ContainsIdentifier(body, texture.Name))
                reads.Add(texture.Name);
        return reads;
    }

    static void ValidateGraph(string source, List<HlsxDiagnostic> diagnostics, IReadOnlyList<HlsxPassTextureDeclaration> textures, IReadOnlyList<HlsxPassDeclaration> passes)
    {
        Dictionary<string, HlsxPassTextureDeclaration> texturesByName = new(StringComparer.Ordinal);
        for(int i = 0; i < textures.Count; i++)
            texturesByName[textures[i].Name] = textures[i];

        Dictionary<string, int> producerByTexture = new(StringComparer.Ordinal);
        for(int i = 0; i < passes.Count; i++)
        {
            HlsxPassDeclaration pass = passes[i];
            if(!texturesByName.ContainsKey(pass.OutputTextureName))
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.UnknownPassOutput, $"Pass '{pass.EntryPoint}' writes unknown pass texture '{pass.OutputTextureName}'.", source, pass.SourceOrder, pass.EntryPoint.Length, pass.EntryPoint));
                continue;
            }

            if(producerByTexture.TryGetValue(pass.OutputTextureName, out int previousProducer))
            {
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.DuplicatePassOutput, $"Pass texture '{pass.OutputTextureName}' is written by both '{passes[previousProducer].EntryPoint}' and '{pass.EntryPoint}'. V1 allows one producer per pass texture.", source, pass.SourceOrder, pass.EntryPoint.Length, pass.EntryPoint));
                continue;
            }

            producerByTexture[pass.OutputTextureName] = i;
        }

        for(int i = 0; i < textures.Count; i++)
        {
            HlsxPassTextureDeclaration texture = textures[i];
            if(!producerByTexture.ContainsKey(texture.Name))
                diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.PassTextureWithoutProducer, $"Pass texture '{texture.Name}' has no [Pass(Output={texture.Name})] producer.", source, texture.SourceOrder, texture.Name.Length, texture.Name));
        }

        for(int passIndex = 0; passIndex < passes.Count; passIndex++)
        {
            HlsxPassDeclaration pass = passes[passIndex];
            for(int readIndex = 0; readIndex < pass.ReadTextureNames.Count; readIndex++)
            {
                string textureName = pass.ReadTextureNames[readIndex];
                if(!texturesByName.TryGetValue(textureName, out HlsxPassTextureDeclaration? texture) || texture.Persistent)
                    continue;

                if(!producerByTexture.TryGetValue(textureName, out int producerIndex))
                    continue;

                if(producerIndex >= passIndex)
                {
                    string detail = producerIndex == passIndex
                        ? $"Transient pass '{pass.EntryPoint}' cannot sample its own output '{textureName}'. Mark the texture Persistent to read its previous-frame value."
                        : $"Pass '{pass.EntryPoint}' reads transient texture '{textureName}' before its producer '{passes[producerIndex].EntryPoint}' executes.";
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassDependency, detail, source, pass.SourceOrder, pass.EntryPoint.Length, pass.EntryPoint));
                }
            }
        }
    }

    static HashSet<int> CollectExplicitTextureSlots(string codeMask)
    {
        HashSet<int> result = [];
        MatchCollection matches = TextureRegisterRegex.Matches(codeMask);
        for(int i = 0; i < matches.Count; i++)
            if(HlsxRegisterSyntax.IsDefaultSpace(matches[i]) && int.TryParse(matches[i].Groups["slot"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot) && slot >= 0)
                result.Add(slot);
        return result;
    }

    static bool LooksLikeCommentedOutMultipassDeclaration(string comment)
    {
        int passTextureIndex = comment.IndexOf("[PassTexture", StringComparison.OrdinalIgnoreCase);
        int passIndex = comment.IndexOf("[Pass", StringComparison.OrdinalIgnoreCase);
        int annotationIndex = passTextureIndex >= 0 ? passTextureIndex : passIndex;
        if(annotationIndex < 0)
            return false;
        string beforeAnnotation = comment[..annotationIndex];
        return beforeAnnotation.Contains("Texture2D", StringComparison.OrdinalIgnoreCase) || beforeAnnotation.Contains("SV_TARGET", StringComparison.OrdinalIgnoreCase);
    }

    static bool ContainsIdentifier(string source, string identifier) => Regex.IsMatch(source, @"(?<![A-Za-z0-9_])" + Regex.Escape(identifier) + @"(?![A-Za-z0-9_])", RegexOptions.None, TimeSpan.FromMilliseconds(50));

    static bool TryParseFloat(string value, out float result) => float.TryParse(value.Trim().TrimEnd('f', 'F'), NumberStyles.Float, CultureInfo.InvariantCulture, out result);

    static bool TryParseDimension(string value, out int result)
    {
        if(!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            return false;
        return result is >= 1 and <= MaximumTextureDimension;
    }

    static bool IsKnownTextureOption(string key) =>
        key.Equals("Persistent", StringComparison.OrdinalIgnoreCase) || key.Equals("Scale", StringComparison.OrdinalIgnoreCase) || key.Equals("Width", StringComparison.OrdinalIgnoreCase) || key.Equals("Height", StringComparison.OrdinalIgnoreCase) || key.Equals("Format", StringComparison.OrdinalIgnoreCase);

    static void AddDuplicateTextureOption(string source, List<HlsxDiagnostic> diagnostics, int start, int length, string option, string textureName) => diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, $"PassTexture option '{option}' may be specified only once.", source, start, length, textureName));

    static void AddInvalidTextureOption(string source, List<HlsxDiagnostic> diagnostics, int start, int length, string option) => diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidPassTextureAnnotation, $"Unknown or malformed PassTexture option '{option}'.", source, start, length, C.Annotation.PassTexture));

    readonly record struct PendingTexture(string Name, bool Persistent, float Scale, int? Width, int? Height, HlsxPassTextureFormat Format, int SourceOrder, int SemicolonIndex);
    readonly record struct PendingPass(string EntryPoint, string Output, int SourceOrder, int BodyStart, int BodyEnd);
}
