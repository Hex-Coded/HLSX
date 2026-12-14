using System.Globalization;
using System.Text.RegularExpressions;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
namespace Hlsx.Language.Vertex;
public static class HlsxVertexDeclarationParser
{
    static readonly Regex VertexFunctionRegex = new(@"^\s*VertexData\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\(\s*VertexData\s+(?<parameter>[A-Za-z_][A-Za-z0-9_]*)(?:\s*,\s*InstanceData\s+(?<instance>[A-Za-z_][A-Za-z0-9_]*))?\s*\)\s*$", RegexOptions.Compiled);
    static readonly Regex VertexDataTypeRegex = new(@"\bstruct\s+VertexData\b", RegexOptions.Compiled);
    static readonly Regex PixelDataTypeRegex = new(@"\bstruct\s+PixelData\b", RegexOptions.Compiled);
    static readonly Regex InstanceDataTypeRegex = new(@"\bstruct\s+InstanceData\b", RegexOptions.Compiled);
    static readonly Regex GeneratedEntryRegex = new(@"\b" + C.Vertex.GeneratedEntryPoint + @"\s*\(", RegexOptions.Compiled);
    static readonly Regex GeneratedRequirementsRegex = new(@"\b" + C.Vertex.GeneratedRequirementsFunction + @"\s*\(", RegexOptions.Compiled);
    static readonly Regex GeneratedCornerRegex = new(@"\b" + C.Vertex.GeneratedCornerFunction + @"\s*\(", RegexOptions.Compiled);
    public static HlsxVertexDeclaration? Parse(string? source) => Parse(source, null);
    public static HlsxVertexDeclaration? Parse(string? source, List<HlsxDiagnostic>? diagnostics)
    {
        string hlsl = source ?? "";
        if(hlsl.Length == 0)
            return null;
        List<HlsxDiagnostic> sink = diagnostics ?? [];
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(hlsl);
        string codeMask = snapshot.CodeMask;
        HlsxVertexDeclaration? result = null;
        int lineStart = 0;
        while(lineStart <= hlsl.Length)
        {
            int lineEnd = hlsl.IndexOf('\n', lineStart);
            if(lineEnd < 0)
                lineEnd = hlsl.Length;
            int length = lineEnd - lineStart;
            string line = hlsl.Substring(lineStart, length);
            int commentIndex = snapshot.FindFirstLineCommentIndex(lineStart, length);
            int commentOffset = commentIndex >= 0 ? commentIndex - lineStart : -1;
            if(commentOffset >= 0)
            {
                string declarationText = codeMask.Substring(lineStart, commentOffset);
                string comment = line[commentOffset..];
                List<HlsxAnnotationTag> tags = HlsxAnnotationReader.ReadTags(comment);
                HlsxAnnotationTag? vertexTag = null;
                int vertexTagCount = 0;
                for(int i = 0; i < tags.Count; i++)
                {
                    if(!tags[i].Is(C.Annotation.Vertex))
                        continue;
                    vertexTagCount++;
                    vertexTag ??= tags[i];
                }
                if(vertexTagCount > 1 && !string.IsNullOrWhiteSpace(declarationText))
                    sink.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "[Vertex(...)] may be specified only once on a vertex-stage declaration.", hlsl, lineStart + commentOffset, Math.Max(1, line.Length - commentOffset), C.Annotation.Vertex));
                // Mesh [Vertex] functions are validated by the independent mesh declaration analyzer.
                // Do not interpret them as generated Quad/Grid/Ribbon declarations.
                if(vertexTag.HasValue && declarationText.TrimStart().StartsWith("MeshVertexData ", StringComparison.Ordinal))
                {
                    // Intentionally ignored by this generated-geometry parser.
                }
                else if(vertexTag.HasValue && !string.IsNullOrWhiteSpace(declarationText))
                {
                    HlsxVertexDeclaration? parsed = ParseVertexLine(snapshot, line, lineStart, lineEnd, commentOffset, vertexTag.Value, sink);
                    if(parsed != null)
                    {
                        if(result != null)
                            sink.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.DuplicateVertexStage, $"Vertex stage '{parsed.EntryPoint}' conflicts with the earlier vertex stage '{result.EntryPoint}'. One authored vertex stage is permitted.", hlsl, parsed.SourceOrder, parsed.EntryPoint.Length, parsed.EntryPoint));
                        else
                        {
                            result = parsed;
                        }
                    }
                }
                else if(!string.IsNullOrWhiteSpace(declarationText) && comment.Contains("[Vertex", StringComparison.OrdinalIgnoreCase) && !tags.Any(tag => tag.Is(C.Annotation.Vertex)))
                    sink.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "Malformed [Vertex(...)] annotation.", hlsl, lineStart + commentOffset, Math.Max(1, line.Length - commentOffset), C.Annotation.Vertex));
            }
            if(lineEnd >= hlsl.Length)
                break;
            lineStart = lineEnd + 1;
        }
        if(result != null)
            ValidateGeneratedNameOwnership(snapshot, sink);
        return result;
    }
    static HlsxVertexDeclaration? ParseVertexLine(HlsxSourceSnapshot snapshot, string line, int lineStart, int lineEnd, int commentOffset, HlsxAnnotationTag tag, List<HlsxDiagnostic> diagnostics)
    {
        string source = snapshot.Source;
        string codeMask = snapshot.CodeMask;
        string signatureText = codeMask.Substring(lineStart, commentOffset);
        Match match = VertexFunctionRegex.Match(signatureText);
        if(!match.Success)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "[Vertex(...)] must be on the same line as `VertexData Entry(VertexData vertex)` or `VertexData Entry(VertexData vertex, InstanceData instance)`.", source, lineStart, Math.Max(1, commentOffset), C.Annotation.Vertex));
            return null;
        }
        int declarationIndex = lineStart + match.Groups["name"].Index;
        if(!snapshot.IsTopLevelPosition(declarationIndex))
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "A [Vertex(...)] vertex stage must be declared at module scope.", source, declarationIndex, Math.Max(1, match.Length), C.Annotation.Vertex));
            return null;
        }
        string entryPoint = match.Groups["name"].Value;
        string parameterName = match.Groups["parameter"].Value;
        string? instanceParameterName = match.Groups["instance"].Success ? match.Groups["instance"].Value : null;
        if(string.Equals(entryPoint, C.Shader.EntryPoint, StringComparison.Ordinal))
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "The final pixel entry point `main` cannot also be the authored vertex entry point.", source, lineStart + match.Groups["name"].Index, entryPoint.Length, entryPoint));
            return null;
        }
        HlsxVertexTopology topology = HlsxVertexTopology.Quad;
        int columns = 1;
        int rows = 1;
        int ribbonSegments = 0;
        int triangles = 0;
        HlsxVertexPositionSpace positionSpace = HlsxVertexPositionSpace.Pixel;
        int instanceCount = 1;
        float boundsScale = 1f;
        float boundsPadding = 0f;
        bool topologySpecified = false;
        bool columnsSpecified = false;
        bool rowsSpecified = false;
        bool ribbonSegmentsSpecified = false;
        bool trianglesSpecified = false;
        bool instancesSpecified = false;
        HashSet<string> specified = new(StringComparer.OrdinalIgnoreCase);
        bool valid = true;
        if(tag.HasArgs)
        {
            List<string> options = HlsxAnnotationReader.SplitCsvItems(tag.Args);
            for(int i = 0; i < options.Count; i++)
            {
                string option = options[i].Trim();
                int equals = option.IndexOf('=');
                if(equals <= 0 || equals >= option.Length - 1)
                {
                    AddInvalidOption(source, diagnostics, lineStart, line.Length, option, entryPoint);
                    valid = false;
                    continue;
                }
                string key = option[..equals].Trim();
                string value = HlsxAnnotationReader.TrimOptionalQuotes(option[(equals + 1)..]);
                if(!specified.Add(key))
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, $"Vertex option '{key}' may be specified only once.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                    continue;
                }
                if(key.Equals("Topology", StringComparison.OrdinalIgnoreCase))
                {
                    topologySpecified = true;
                    if(!TryParseNamedTopology(value, out topology))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexTopology, $"Unknown vertex topology '{value}'. Supported topologies: Quad, Grid, Ribbon, Triangles.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                if(key.Equals("Columns", StringComparison.OrdinalIgnoreCase))
                {
                    columnsSpecified = true;
                    if(!TryParseGridDimension(value, out columns))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexGridSize, $"Vertex Columns must be an integer from 1 through {HlsxVertexDeclaration.MaximumGridDimension}.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                if(key.Equals("Rows", StringComparison.OrdinalIgnoreCase))
                {
                    rowsSpecified = true;
                    if(!TryParseGridDimension(value, out rows))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexGridSize, $"Vertex Rows must be an integer from 1 through {HlsxVertexDeclaration.MaximumGridDimension}.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                if(key.Equals("Segments", StringComparison.OrdinalIgnoreCase))
                {
                    ribbonSegmentsSpecified = true;
                    if(!TryParseRibbonSegments(value, out ribbonSegments))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexRibbonSegments, $"Vertex Segments must be an integer from 1 through {HlsxVertexDeclaration.MaximumRibbonSegments}.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                if(key.Equals("Triangles", StringComparison.OrdinalIgnoreCase))
                {
                    trianglesSpecified = true;
                    if(!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out triangles) || triangles < 1 || triangles > HlsxVertexDeclaration.MaximumTriangleCount)
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, $"Vertex Triangles must be an integer from 1 through {HlsxVertexDeclaration.MaximumTriangleCount:N0}.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                if(key.Equals("Position", StringComparison.OrdinalIgnoreCase))
                {
                    if(value.Equals("Pixel", StringComparison.OrdinalIgnoreCase))
                        positionSpace = HlsxVertexPositionSpace.Pixel;
                    else if(value.Equals("Clip", StringComparison.OrdinalIgnoreCase))
                        positionSpace = HlsxVertexPositionSpace.Clip;
                    else
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "Vertex Position must be Pixel or Clip.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                if(key.Equals("Instances", StringComparison.OrdinalIgnoreCase))
                {
                    instancesSpecified = true;
                    if(!TryParseInstanceCount(value, out instanceCount))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexInstanceCount, $"Vertex Instances must be an integer from 1 through {HlsxVertexDeclaration.MaximumInstanceCount:N0}.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                if(key.Equals("BoundsScale", StringComparison.OrdinalIgnoreCase))
                {
                    if(!TryParseBoundsScale(value, out boundsScale))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, $"Vertex BoundsScale must be a finite value from 1 through {HlsxVertexDeclaration.MaximumBoundsScale.ToString(CultureInfo.InvariantCulture)}.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                if(key.Equals("BoundsPadding", StringComparison.OrdinalIgnoreCase))
                {
                    if(!TryParseBoundsPadding(value, out boundsPadding))
                    {
                        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, $"Vertex BoundsPadding must be a finite value from 0 through {HlsxVertexDeclaration.MaximumBoundsPadding.ToString(CultureInfo.InvariantCulture)}.", source, lineStart, line.Length, entryPoint));
                        valid = false;
                    }
                    continue;
                }
                AddInvalidOption(source, diagnostics, lineStart, line.Length, option, entryPoint);
                valid = false;
            }
        }
        if(trianglesSpecified && topology != HlsxVertexTopology.Triangles)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "Vertex Triangles is valid only when Topology=Triangles.", source, lineStart, line.Length, entryPoint));
            valid = false;
        }
        if(columnsSpecified != rowsSpecified)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexGridSize, "Vertex Columns and Rows must be provided together.", source, lineStart, line.Length, entryPoint));
            valid = false;
        }
        switch(topology)
        {
            case HlsxVertexTopology.Quad:
                if(columnsSpecified || rowsSpecified)
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexGridSize, "Vertex Columns and Rows are valid only when Topology=Grid.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                }
                if(ribbonSegmentsSpecified)
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexRibbonSegments, "Vertex Segments is valid only when Topology=Ribbon.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                }
                columns = 1;
                rows = 1;
                ribbonSegments = 0;
                break;
            case HlsxVertexTopology.Grid:
                if(ribbonSegmentsSpecified)
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexRibbonSegments, "Vertex Segments cannot be combined with Topology=Grid. Use Columns and Rows.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                }
                if(!topologySpecified)
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexTopology, "Grid dimensions require Topology=Grid.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                }
                if(!columnsSpecified)
                {
                    columns = HlsxVertexDeclaration.DefaultGridColumns;
                    rows = HlsxVertexDeclaration.DefaultGridRows;
                }
                ribbonSegments = 0;
                break;
            case HlsxVertexTopology.Ribbon:
                if(columnsSpecified || rowsSpecified)
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexGridSize, "Vertex Columns and Rows cannot be combined with Topology=Ribbon. Use Segments.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                }
                columns = 1;
                rows = 1;
                if(!ribbonSegmentsSpecified)
                    ribbonSegments = HlsxVertexDeclaration.DefaultRibbonSegments;
                break;
            case HlsxVertexTopology.Triangles:
                if(columnsSpecified || rowsSpecified || ribbonSegmentsSpecified)
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "Triangles topology cannot combine with Columns, Rows, or Segments.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                }
                if(!trianglesSpecified)
                {
                    diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, "Triangles topology requires an explicit Triangles=N count.", source, lineStart, line.Length, entryPoint));
                    valid = false;
                }
                columns = 1;
                rows = 1;
                ribbonSegments = 0;
                break;
            default:
                valid = false;
                break;
        }
        bool hasInstanceParameter = instanceParameterName != null;
        if(hasInstanceParameter && !instancesSpecified)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexInstanceCount, "A vertex function with an appended InstanceData parameter must declare `Instances=N` in its [Vertex(...)] annotation.", source, lineStart, line.Length, entryPoint));
            valid = false;
        }
        else if(instanceCount > 1 && !hasInstanceParameter)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexInstanceCount, "A vertex stage with Instances greater than 1 must append `InstanceData instance` after the existing VertexData parameter.", source, lineStart, line.Length, entryPoint));
            valid = false;
        }
        long cellsPerInstance = topology switch
        {
            HlsxVertexTopology.Quad => 1,
            HlsxVertexTopology.Grid => (long)columns * rows,
            HlsxVertexTopology.Ribbon => ribbonSegments,
            HlsxVertexTopology.Triangles => triangles,
            _ => 0
        };
        long verticesPerInstance = cellsPerInstance * (topology == HlsxVertexTopology.Triangles ? 3 : HlsxVertexDeclaration.VerticesPerCell);
        long totalVertexInvocations = verticesPerInstance * instanceCount;
        if(totalVertexInvocations > HlsxVertexDeclaration.MaximumTotalVertexInvocations)
        {
            diagnostics.Add(HlsxDiagnostic.Error(
                HlsxDiagnosticCodes.VertexInvocationLimitExceeded,
                $"The requested vertex workload is {totalVertexInvocations:N0} invocations ({verticesPerInstance:N0} vertices × {instanceCount:N0} instances), exceeding the V5 limit of {HlsxVertexDeclaration.MaximumTotalVertexInvocations:N0}. Reduce grid resolution, ribbon segments, or instance count.",
                source,
                lineStart,
                line.Length,
                entryPoint));
            valid = false;
        }
        int bodyOpen = snapshot.FindNextNonWhitespace(Math.Min(source.Length, lineEnd));
        if(bodyOpen < 0 || codeMask[bodyOpen] != '{')
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, $"Could not find the function body for vertex stage '{entryPoint}'.", source, lineStart, line.Length, entryPoint));
            return null;
        }
        if(snapshot.FindMatchingBrace(bodyOpen) < 0)
        {
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, $"Vertex stage '{entryPoint}' has an unterminated function body.", source, bodyOpen, 1, entryPoint));
            return null;
        }
        return valid
            ? new HlsxVertexDeclaration(entryPoint, parameterName, topology, columns, rows, lineStart, instanceParameterName, instanceCount, ribbonSegments, boundsScale, boundsPadding, triangles, positionSpace)
            : null;
    }
    static void ValidateGeneratedNameOwnership(HlsxSourceSnapshot snapshot, List<HlsxDiagnostic> diagnostics)
    {
        AddGeneratedNameConflict(snapshot, diagnostics, VertexDataTypeRegex, C.Vertex.AuthorVertexType);
        AddGeneratedNameConflict(snapshot, diagnostics, PixelDataTypeRegex, C.Vertex.AuthorPixelType);
        AddGeneratedNameConflict(snapshot, diagnostics, InstanceDataTypeRegex, C.Vertex.AuthorInstanceType);
        AddGeneratedNameConflict(snapshot, diagnostics, GeneratedEntryRegex, C.Vertex.GeneratedEntryPoint);
        AddGeneratedNameConflict(snapshot, diagnostics, GeneratedRequirementsRegex, C.Vertex.GeneratedRequirementsFunction);
        AddGeneratedNameConflict(snapshot, diagnostics, GeneratedCornerRegex, C.Vertex.GeneratedCornerFunction);
    }
    static void AddGeneratedNameConflict(HlsxSourceSnapshot snapshot, List<HlsxDiagnostic> diagnostics, Regex regex, string name)
    {
        string source = snapshot.Source;
        string codeMask = snapshot.CodeMask;
        MatchCollection matches = regex.Matches(codeMask);
        for(int i = 0; i < matches.Count; i++)
        {
            Match match = matches[i];
            if(!snapshot.IsTopLevelPosition(match.Index) || !snapshot.IsExecutableRange(match.Index, match.Length))
                continue;
            diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.ReservedVertexGeneratedName, $"'{name}' is reserved by the HLSX vertex-stage generator.", source, match.Index, Math.Max(1, match.Length), name));
            return;
        }
    }
    static bool TryParseNamedTopology(string value, out HlsxVertexTopology topology)
    {
        topology = HlsxVertexTopology.Quad;
        if(value.Equals(nameof(HlsxVertexTopology.Quad), StringComparison.OrdinalIgnoreCase))
            return true;
        if(value.Equals(nameof(HlsxVertexTopology.Grid), StringComparison.OrdinalIgnoreCase))
        {
            topology = HlsxVertexTopology.Grid;
            return true;
        }
        if(value.Equals(nameof(HlsxVertexTopology.Ribbon), StringComparison.OrdinalIgnoreCase))
        {
            topology = HlsxVertexTopology.Ribbon;
            return true;
        }
        if(value.Equals(nameof(HlsxVertexTopology.Triangles), StringComparison.OrdinalIgnoreCase))
        {
            topology = HlsxVertexTopology.Triangles;
            return true;
        }
        return false;
    }
    static bool TryParseGridDimension(string value, out int result)
    {
        if(!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            return false;
        return result is >= 1 and <= HlsxVertexDeclaration.MaximumGridDimension;
    }
    static bool TryParseRibbonSegments(string value, out int result)
    {
        if(!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            return false;
        return result is >= 1 and <= HlsxVertexDeclaration.MaximumRibbonSegments;
    }
    static bool TryParseInstanceCount(string value, out int result)
    {
        if(!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
            return false;
        return result is >= 1 and <= HlsxVertexDeclaration.MaximumInstanceCount;
    }
    static bool TryParseBoundsScale(string value, out float result)
    {
        if(!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
            return false;
        return float.IsFinite(result) && result >= 1f && result <= HlsxVertexDeclaration.MaximumBoundsScale;
    }
    static bool TryParseBoundsPadding(string value, out float result)
    {
        if(!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result))
            return false;
        return float.IsFinite(result) && result >= 0f && result <= HlsxVertexDeclaration.MaximumBoundsPadding;
    }
    static void AddInvalidOption(string source, List<HlsxDiagnostic> diagnostics, int start, int length, string option, string entryPoint)
    {
        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidVertexAnnotation, $"Unknown or malformed Vertex option '{option}'. Supported options: Topology, Columns, Rows, Segments, Triangles, Position, Instances, BoundsScale, and BoundsPadding.", source, start, length, entryPoint));
    }
}
