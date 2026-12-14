using Hlsx.Language.Analysis;
using Hlsx.Language.Diagnostics;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.Mesh;

/// <summary>Recognizes the approved mesh authoring forms without modifying generated-geometry declarations.</summary>
public static class HlsxMeshDeclarationParser
{
    public static HlsxMeshDeclaration? Parse(string? source) => Parse(source, null);

    public static HlsxMeshDeclaration? Parse(string? source, List<HlsxDiagnostic>? diagnostics)
    {
        string hlsl = source ?? "";
        if(hlsl.Length == 0)
            return null;
        List<HlsxDiagnostic> sink = diagnostics ?? [];
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(hlsl);
        string code = snapshot.CodeMask;
        HlsxSourceFunctionDeclaration? pixel = null;
        HlsxSourceFunctionDeclaration? vertex = null;
        for(int open = code.IndexOf('('); open >= 0; open = code.IndexOf('(', open + 1))
        {
            if(!HlsxSourceFunctionFacts.TryReadDeclaration(code, open, out HlsxSourceFunctionDeclaration? candidate) || candidate == null)
                continue;
            if(!snapshot.IsTopLevelPosition(GetNameStart(code, candidate)))
                continue;
            if(IsMeshPixel(candidate))
            {
                if(pixel != null)
                    AddError(hlsl, sink, candidate, "A mesh shader must have exactly one main(MeshPixelData pixel) entry point.");
                else
                    pixel = candidate;
            }
            if(IsAnnotatedMeshVertex(snapshot, candidate))
            {
                if(vertex != null)
                    AddError(hlsl, sink, candidate, "Only one [Vertex] mesh deformation function is permitted.");
                else
                    vertex = candidate;
            }
            open = Math.Max(open, candidate.BodyOpen - 1);
        }

        if(pixel == null)
        {
            if(vertex != null)
                AddError(hlsl, sink, vertex, "A MeshVertexData [Vertex] function requires main(MeshPixelData pixel).");
            return null;
        }

        if(vertex != null && snapshot.TryGetTrailingLineComment(vertex.CloseParen + 1, out string vertexComment, out _) && HlsxAnnotationReader.ReadTags(vertexComment).Any(tag => tag.Is(HlsxConventions.Annotation.Vertex) && tag.HasArgs))
        {
            AddError(hlsl, sink, vertex, "Mesh [Vertex] does not accept generated-geometry options (Topology, Instances, etc.).");
            return null;
        }

        if(vertex != null && (vertex.Parameters.Count < 1 || vertex.Parameters.Count > 2 || vertex.ParameterCount != vertex.Parameters.Count || vertex.Parameters[0].Type != "MeshVertexData" || vertex.ReturnType != "MeshVertexData"))
        {
            AddError(hlsl, sink, vertex, "The mesh vertex signature must be MeshVertexData Entry(MeshVertexData vertex[, CustomAttributes attributes]).");
            return null;
        }

        string? attributesType = null;
        string? attributesParameterName = null;
        IReadOnlyList<HlsxMeshAttribute> attributes = Array.Empty<HlsxMeshAttribute>();
        if(vertex != null && vertex.Parameters.Count == 2)
        {
            attributesType = vertex.Parameters[1].Type;
            attributesParameterName = vertex.Parameters[1].Name;
            if(attributesType == "MeshVertexData" || attributesType == "MeshPixelData" || attributesType == "VertexData" || attributesType == "PixelData")
            {
                AddError(hlsl, sink, vertex, "Custom mesh attributes must use a user-defined struct type.");
                return null;
            }
            if(!HlsxSourceStructReader.IsDeclaredStruct(snapshot, attributesType))
            {
                AddError(hlsl, sink, vertex, $"Custom mesh attribute type '{attributesType}' must be a module-level struct.");
                return null;
            }
            IReadOnlyList<HlsxStructMember> members = HlsxSourceStructReader.GetMembers(snapshot, attributesType);
            if(members.Count == 0)
            {
                AddError(hlsl, sink, vertex, $"Custom mesh attribute struct '{attributesType}' is missing or contains no supported fields.");
                return null;
            }
            List<HlsxMeshAttribute> resolved = new(members.Count);
            for(int i = 0; i < members.Count; i++)
            {
                HlsxStructMember member = members[i];
                if(member.IsProperty)
                {
                    AddError(hlsl, sink, vertex, $"Mesh attribute '{attributesType}.{member.Name}' must be a stored struct field, not a computed property.");
                    return null;
                }
                if(!IsSupportedAttributeType(member.Type))
                {
                    AddError(hlsl, sink, vertex, $"Mesh attribute '{attributesType}.{member.Name}' uses unsupported type '{member.Type}'. Use float/int/uint vectors (one to four components).");
                    return null;
                }
                resolved.Add(new HlsxMeshAttribute(member.Name, member.Type));
            }
            attributes = resolved;
        }

        return new HlsxMeshDeclaration(pixel.Name, pixel.Parameters[0].Name, vertex?.Name, vertex?.Parameters[0].Name, attributesType, attributesParameterName, attributes);
    }

    static bool IsMeshPixel(HlsxSourceFunctionDeclaration candidate) => candidate.Name == "main" && candidate.ReturnType == "float4" && candidate.ParameterCount == 1 && candidate.Parameters.Count == 1 && candidate.Parameters[0].Type == "MeshPixelData";

    static bool IsAnnotatedMeshVertex(HlsxSourceSnapshot snapshot, HlsxSourceFunctionDeclaration candidate)
    {
        if(candidate.ReturnType != "MeshVertexData")
            return false;
        if(!snapshot.TryGetTrailingLineComment(candidate.CloseParen + 1, out string comment, out _))
            return false;
        return HlsxAnnotationReader.ReadTags(comment).Any(tag => tag.Is(HlsxConventions.Annotation.Vertex));
    }

    static int GetNameStart(string code, HlsxSourceFunctionDeclaration candidate)
    {
        int index = candidate.OpenParen - 1;
        while(index >= 0 && char.IsWhiteSpace(code[index]))
            index--;
        return index + 1 - candidate.Name.Length;
    }

    static bool IsSupportedAttributeType(string type)
    {
        foreach(string scalar in new[] { "float", "int", "uint" })
            for(int count = 1; count <= 4; count++)
                if(type == scalar + (count == 1 ? "" : count.ToString()))
                    return true;
        return false;
    }

    static void AddError(string hlsl, List<HlsxDiagnostic> diagnostics, HlsxSourceFunctionDeclaration declaration, string message)
    {
        diagnostics.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidMeshStage, message, hlsl, GetNameStart(hlsl, declaration), declaration.Name.Length, declaration.Name));
    }
}
