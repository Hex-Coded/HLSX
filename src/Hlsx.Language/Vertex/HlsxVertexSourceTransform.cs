using C = Hlsx.Language.ShaderLanguage.HlsxConventions;
using System.Text;
using System.Globalization;

namespace Hlsx.Language.Vertex;
public static class HlsxVertexSourceTransform
{
    public static string PrepareForBackend(string? source, HlsxVertexDeclaration? declaration)
    {
        string hlsl = source ?? "";
        if(declaration == null)
            return hlsl;
        StringBuilder result = new(hlsl.Length + 256);
        _ = result.Append(hlsl);
        if(result.Length > 0 && result[^1] != '\n')
            _ = result.AppendLine();
        _ = result.AppendLine();
        _ = result.Append("float ").Append(C.Vertex.GeneratedRequirementsFunction).AppendLine("()");
        _ = result.AppendLine("{");
        _ = result.Append("    return Size.x + Position.x + _").Append(C.DrawParam.RasterTargetPosition).Append(".x + _").Append(C.DrawParam.RasterTargetSize).AppendLine(".x;");
        _ = result.AppendLine("}");
        return result.ToString();
    }
    /// <summary>
    /// Current HLSL/Slang compiler bridge. Backend code that owns a different native clip convention should call
    /// <see cref="Backends.Hlsl.HlsxHlslVertexSourceTransform"/> directly with that convention.
    /// </summary>
    public static string InjectNativeSupport(string? finalizedSource, HlsxVertexDeclaration? declaration) => Backends.Hlsl.HlsxHlslVertexSourceTransform.InjectNativeSupport(finalizedSource, declaration, Backends.Hlsl.HlsxHlslVertexSourceTransform.ZeroToOneYUpClipConvention);
}
