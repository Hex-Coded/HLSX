using System.Globalization;
using System.Text;
using Hlsx.Language.Vertex;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.Vertex.Backends.Hlsl;

/// <summary>
/// Lowers the canonical HLSX vertex model into the HLSL/Slang transport ABI used by native compiler backends.
/// HLSL system-value semantics, interpolator semantics, and native clip-space conventions belong here rather than
/// in the backend-neutral HLSX vertex model.
/// </summary>
public static class HlsxHlslVertexSourceTransform
{
    public static HlsxVertexClipConvention ZeroToOneYUpClipConvention { get; } = new(HlsxVertexClipDepthRange.ZeroToOne, HlsxVertexClipYAxis.Up);

    public static string InjectNativeSupport(string? finalizedSource, HlsxVertexDeclaration? declaration, HlsxVertexClipConvention clipConvention)
    {
        string source = finalizedSource ?? "";
        if(declaration == null)
            return source;
        StringBuilder result = new(source.Length + 4608);
        HlsxVertexPixelRequirements.Result pixelRequirements = HlsxVertexPixelRequirements.Analyze(source);
        AppendPublicTypes(result, pixelRequirements);
        _ = result.AppendLine();
        _ = result.Append(source);
        if(result.Length > 0 && result[^1] != '\n')
            _ = result.AppendLine();
        _ = result.AppendLine();
        AppendNativeWrapper(result, declaration, clipConvention, pixelRequirements);
        return result.ToString();
    }

    static void AppendPublicTypes(StringBuilder result, HlsxVertexPixelRequirements.Result pixelRequirements)
    {
        _ = result.AppendLine("struct VertexData");
        _ = result.AppendLine("{");
        _ = result.AppendLine("    uint Id;");
        _ = result.AppendLine("    float2 UV;");
        _ = result.AppendLine("    float2 Local;");
        _ = result.AppendLine("    float2 Pixel;");
        _ = result.AppendLine("    float Depth;");
        _ = result.AppendLine("    float Perspective;");
        _ = result.AppendLine("    float4 Color;");
        _ = result.AppendLine("    float4 Custom0;");
        _ = result.AppendLine("    float4 Custom1;");
        _ = result.AppendLine("    float4 ClipPosition;");
        _ = result.AppendLine("    float3 WorldPosition;");
        _ = result.AppendLine("    float3 WorldNormal;");
        _ = result.AppendLine("};");
        _ = result.AppendLine();
        _ = result.AppendLine("struct InstanceData");
        _ = result.AppendLine("{");
        _ = result.AppendLine("    uint Id;");
        _ = result.AppendLine("    uint Count;");
        _ = result.AppendLine("    float Index01;");
        _ = result.AppendLine("};");
        _ = result.AppendLine();
        _ = result.AppendLine("struct PixelData");
        _ = result.AppendLine("{");
        _ = result.AppendLine("    float4 Position : SV_POSITION;");
        _ = result.AppendLine("    float2 UV : TEXCOORD0;");
        _ = result.AppendLine("    float2 Local : TEXCOORD1;");
        _ = result.AppendLine("    float2 Pixel : TEXCOORD2;");
        _ = result.AppendLine("    float4 Color : COLOR0;");
        _ = result.AppendLine("    float4 Custom0 : TEXCOORD3;");
        _ = result.AppendLine("    float4 Custom1 : TEXCOORD4;");
        _ = result.AppendLine("    nointerpolation uint InstanceId : TEXCOORD5;");
        _ = result.AppendLine("    nointerpolation uint InstanceCount : TEXCOORD6;");
        _ = result.AppendLine("    nointerpolation float InstanceIndex01 : TEXCOORD7;");
        if(pixelRequirements.WorldPosition)
            _ = result.AppendLine("    float3 WorldPosition : TEXCOORD8;");
        if(pixelRequirements.WorldNormal)
            _ = result.AppendLine("    float3 WorldNormal : TEXCOORD9;");
        _ = result.AppendLine("};");
    }

    static void AppendNativeWrapper(StringBuilder result, HlsxVertexDeclaration declaration, HlsxVertexClipConvention clipConvention, HlsxVertexPixelRequirements.Result pixelRequirements)
    {
        HlsxVertexGeometryPlan geometry = HlsxVertexGeometryPlan.FromDeclaration(declaration);
        string columns = geometry.CellColumns.ToString(CultureInfo.InvariantCulture) + "u";
        string rows = geometry.CellRows.ToString(CultureInfo.InvariantCulture) + "u";
        string instanceCount = declaration.InstanceCount.ToString(CultureInfo.InvariantCulture) + "u";
        string instanceDivisor = Math.Max(1, declaration.InstanceCount - 1).ToString(CultureInfo.InvariantCulture) + ".0";
        if(!declaration.UsesTriangles)
        {
            _ = result.Append("float2 ").Append(C.Vertex.GeneratedCornerFunction).AppendLine("(uint vertexInCell)");
            _ = result.AppendLine("{");
            for(int i = 0; i < HlsxVertexGeometryPlan.VerticesPerCell; i++)
            {
                (int X, int Y) resolvedCorner = HlsxVertexGeometryPlan.ResolveCellCorner(i);
                string cornerValue = $"float2({resolvedCorner.X}.0, {resolvedCorner.Y}.0)";
                if(i < HlsxVertexGeometryPlan.VerticesPerCell - 1)
                    _ = result.Append("    if(vertexInCell == ").Append(i.ToString(CultureInfo.InvariantCulture)).Append("u) return ").Append(cornerValue).AppendLine(";");
                else
                    _ = result.Append("    return ").Append(cornerValue).AppendLine(";");
            }
            _ = result.AppendLine("}");
            _ = result.AppendLine();
        }
        _ = result.Append("PixelData ").Append(C.Vertex.GeneratedEntryPoint).AppendLine("(uint vertexId : SV_VertexID, uint instanceId : SV_InstanceID)");
        _ = result.AppendLine("{");
        if(declaration.UsesTriangles)
        {
            _ = result.AppendLine("    uint vertexInTriangle = vertexId % 3u;");
            _ = result.AppendLine("    float2 uv = vertexInTriangle == 0u ? float2(0.0, 0.0) : (vertexInTriangle == 1u ? float2(0.0, 1.0) : float2(1.0, 0.0));");
        }
        else
        {
            _ = result.Append("    uint vertexInCell = vertexId % ").Append(HlsxVertexGeometryPlan.VerticesPerCell.ToString(CultureInfo.InvariantCulture)).AppendLine("u;");
            _ = result.Append("    uint cellIndex = vertexId / ").Append(HlsxVertexGeometryPlan.VerticesPerCell.ToString(CultureInfo.InvariantCulture)).AppendLine("u;");
            _ = result.Append("    uint cellX = cellIndex % ").Append(columns).AppendLine(";");
            _ = result.Append("    uint cellY = cellIndex / ").Append(columns).AppendLine(";");
            _ = result.Append("    float2 corner = ").Append(C.Vertex.GeneratedCornerFunction).AppendLine("(vertexInCell);");
            _ = result.Append("    float2 gridSize = float2(").Append(columns).Append(", ").Append(rows).AppendLine(");");
            _ = result.AppendLine("    float2 uv = (float2(cellX, cellY) + corner) / gridSize;");
        }
        _ = result.AppendLine();
        _ = result.AppendLine("    VertexData vertex;");
        _ = result.AppendLine("    vertex.Id = vertexId;");
        _ = result.AppendLine("    vertex.UV = uv;");
        _ = result.AppendLine("    vertex.Local = uv * 2.0 - 1.0;");
        _ = result.AppendLine("    vertex.Pixel = uv * _Size;");
        _ = result.AppendLine("    vertex.Depth = 0.0;");
        _ = result.AppendLine("    vertex.Perspective = 1.0;");
        _ = result.AppendLine("    vertex.Color = 1.0;");
        _ = result.AppendLine("    vertex.Custom0 = 0.0;");
        _ = result.AppendLine("    vertex.Custom1 = 0.0;");
        _ = result.AppendLine("    vertex.ClipPosition = float4(0.0, 0.0, 0.0, 0.0);");
        _ = result.AppendLine("    vertex.WorldPosition = float3(0.0, 0.0, 0.0);");
        _ = result.AppendLine("    vertex.WorldNormal = float3(0.0, 0.0, 0.0);");
        _ = result.AppendLine();
        _ = result.AppendLine("    InstanceData instance;");
        _ = result.AppendLine("    instance.Id = instanceId;");
        _ = result.Append("    instance.Count = ").Append(instanceCount).AppendLine(";");
        _ = result.Append("    instance.Index01 = ").Append(instanceCount).Append(" > 1u ? (float)instanceId / ").Append(instanceDivisor).AppendLine(" : 0.0;");
        _ = result.AppendLine();
        if(declaration.HasInstanceParameter)
            _ = result.Append("    vertex = ").Append(declaration.EntryPoint).AppendLine("(vertex, instance);");
        else
            _ = result.Append("    vertex = ").Append(declaration.EntryPoint).AppendLine("(vertex);");
        _ = result.AppendLine();
        if(!declaration.UsesClipPosition)
        {
            _ = result.Append("    float2 safeRasterTargetSize = max(_").Append(C.DrawParam.RasterTargetSize).AppendLine(", float2(1.0, 1.0));");
            _ = result.AppendLine("    float2 hostPixel = _Position + vertex.Pixel;");
            _ = result.Append("    float2 rasterPixel = hostPixel - _").Append(C.DrawParam.RasterTargetPosition).AppendLine(";");
            AppendClipPositionMapping(result, clipConvention);
            _ = result.AppendLine("    float perspective = max(abs(vertex.Perspective), 0.0001);");
            AppendClipDepthMapping(result, clipConvention);
        }
        _ = result.AppendLine();
        _ = result.AppendLine("    PixelData output;");
        if(declaration.UsesClipPosition)
        {
            string y = clipConvention.YAxis switch
            {
                HlsxVertexClipYAxis.Up => "vertex.ClipPosition.y",
                HlsxVertexClipYAxis.Down => "-vertex.ClipPosition.y",
                _ => throw new ArgumentOutOfRangeException(nameof(clipConvention))
            };
            string z = clipConvention.DepthRange switch
            {
                HlsxVertexClipDepthRange.ZeroToOne => "vertex.ClipPosition.z",
                HlsxVertexClipDepthRange.NegativeOneToOne => "2.0 * vertex.ClipPosition.z - vertex.ClipPosition.w",
                _ => throw new ArgumentOutOfRangeException(nameof(clipConvention))
            };
            _ = result.Append("    output.Position = float4(vertex.ClipPosition.x, ").Append(y).Append(", ").Append(z).AppendLine(", vertex.ClipPosition.w);");
        }
        else
            _ = result.AppendLine("    output.Position = float4(ndc, clipDepth * perspective, perspective);");
        _ = result.AppendLine("    output.UV = vertex.UV;");
        _ = result.AppendLine("    output.Local = vertex.Local;");
        _ = result.AppendLine("    output.Pixel = vertex.Pixel;");
        _ = result.AppendLine("    output.Color = vertex.Color;");
        _ = result.AppendLine("    output.Custom0 = vertex.Custom0;");
        _ = result.AppendLine("    output.Custom1 = vertex.Custom1;");
        if(pixelRequirements.WorldPosition)
            _ = result.AppendLine("    output.WorldPosition = vertex.WorldPosition;");
        if(pixelRequirements.WorldNormal)
            _ = result.AppendLine("    output.WorldNormal = vertex.WorldNormal;");
        _ = result.AppendLine("    output.InstanceId = instance.Id;");
        _ = result.AppendLine("    output.InstanceCount = instance.Count;");
        _ = result.AppendLine("    output.InstanceIndex01 = instance.Index01;");
        _ = result.AppendLine("    return output;");
        _ = result.AppendLine("}");
    }

    static void AppendClipPositionMapping(StringBuilder result, HlsxVertexClipConvention clipConvention)
    {
        string yExpression = clipConvention.YAxis switch
        {
            HlsxVertexClipYAxis.Up => "1.0 - rasterPixel.y / safeRasterTargetSize.y * 2.0",
            HlsxVertexClipYAxis.Down => "rasterPixel.y / safeRasterTargetSize.y * 2.0 - 1.0",
            _ => throw new ArgumentOutOfRangeException(nameof(clipConvention))
        };
        _ = result.Append("    float2 ndc = float2(rasterPixel.x / safeRasterTargetSize.x * 2.0 - 1.0, ").Append(yExpression).AppendLine(");");
    }

    static void AppendClipDepthMapping(StringBuilder result, HlsxVertexClipConvention clipConvention)
    {
        string depthExpression = clipConvention.DepthRange switch
        {
            HlsxVertexClipDepthRange.ZeroToOne => "saturate(0.5 + vertex.Depth)",
            HlsxVertexClipDepthRange.NegativeOneToOne => "clamp(vertex.Depth * 2.0, -1.0, 1.0)",
            _ => throw new ArgumentOutOfRangeException(nameof(clipConvention))
        };
        _ = result.Append("    float clipDepth = ").Append(depthExpression).AppendLine(";");
    }
}
