using Hlsx.Language.Diagnostics;
using Hlsx.Language.Materials;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.Analysis;

public static class HlsxSourceParameterReflector
{
    public static List<ShaderParameter> ReflectParameters(string? hlsl) => ReflectParameters(hlsl, null);

    public static List<ShaderParameter> ReflectParameters(string? hlsl, ICollection<HlsxDiagnostic>? diagnostics)
    {
        List<ShaderParameter> parameters = [];
        if(string.IsNullOrWhiteSpace(hlsl))
            return parameters;
        if(!HlslCBufferReader.TryFindCBufferByRegister(hlsl, C.CBuffer.UserRegister, out HlslCBufferBody body))
            return parameters;
        List<HlslCBufferDeclaration> declarations = HlslCBufferReader.ReadDeclarations(body);
        HashSet<string> seen = new(StringComparer.Ordinal);
        int byteOffset = 0;
        for(int i = 0; i < declarations.Count; i++)
        {
            HlslCBufferDeclaration declaration = declarations[i];
            if(string.IsNullOrWhiteSpace(declaration.Name) || string.IsNullOrWhiteSpace(declaration.Type) || !seen.Add(declaration.Name))
                continue;
            string type = HlslValueParser.NormalizeType(declaration.Type);
            if(!IsSupportedParameterType(type))
            {
                diagnostics?.Add(HlsxDiagnostic.Warning(HlsxDiagnosticCodes.UnsupportedParameterType, $"Parameter '{declaration.Name}' uses unsupported source-reflection type '{declaration.Type}' and was skipped.", hlsl, declaration.NameStart, declaration.Name.Length, declaration.Name));
                continue;
            }
            object value = HlslValueParser.GetZeroValue(type);
            if(declaration.HasInitializer && HlslValueParser.TryParseInitializer(type, declaration.Initializer ?? "", out object? parsedValue) && parsedValue != null)
                value = parsedValue;
            else if(type == C.Types.String && declaration.Statement.IndexOf('=') >= 0)
                diagnostics?.Add(HlsxDiagnostic.Error(HlsxDiagnosticCodes.InvalidStringInitializer, $"String parameter '{declaration.Name}' requires a valid quoted string literal.", hlsl, declaration.NameStart, declaration.Name.Length, declaration.Name));
            int size = HlslValueParser.EstimateSizeInBytes(type);
            // Authored strings occupy no constant-buffer storage.
            parameters.Add(new ShaderParameter { Name = declaration.Name, Type = type, Value = value, ByteOffset = size == 0 ? -1 : byteOffset, SizeInBytes = size, Role = ShaderParamRole.User, IsAutomatic = false });
            byteOffset = AdvanceCBufferOffset(byteOffset, size);
        }
        return parameters;
    }

    static bool IsSupportedParameterType(string type)
    {
        type = HlslValueParser.NormalizeType(type);
        return type is C.Types.Float or C.Types.Int or C.Types.UInt or C.Types.Bool or C.Types.Float2 or C.Types.Float3 or C.Types.Float4 or C.Types.Int2 or C.Types.Int3 or C.Types.Int4 or C.Types.String;
    }

    static int AdvanceCBufferOffset(int currentOffset, int size)
    {
        if(size <= 0)
            return currentOffset;
        int rowOffset = currentOffset % 16;
        if(rowOffset + size > 16)
            currentOffset += 16 - rowOffset;
        return currentOffset + size;
    }
}
