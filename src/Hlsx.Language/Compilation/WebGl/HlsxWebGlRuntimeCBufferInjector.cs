using System.Text;
using Hlsx.Language.AutoParams;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.Compilation.WebGl;

public static class HlsxWebGlRuntimeCBufferInjector
{
    public static string InjectMissingRuntimeCBuffers(string? hlsl, HlsxSourceUsageIndex? usage)
    {
        hlsl ??= "";
        usage ??= HlsxSourceUsageIndex.Empty;
        StringBuilder prefix = new();
        if(usage.ReferencedGlobalIds.Count > 0 && !HlslCBufferReader.TryFindCBufferByRegister(hlsl, C.CBuffer.GlobalRegister, out _))
        {
            BuildGlobalCBufferHlsl(prefix, usage);
            prefix.AppendLine();
        }
        if(usage.ReferencedDrawIds.Count > 0 && !HlslCBufferReader.TryFindCBufferByRegister(hlsl, C.CBuffer.DrawRegister, out _))
        {
            BuildDrawCBufferHlsl(prefix, usage);
            prefix.AppendLine();
        }
        return prefix.Length == 0 ? hlsl : prefix.Append(hlsl).ToString();
    }

    static void BuildGlobalCBufferHlsl(StringBuilder result, HlsxSourceUsageIndex usage)
    {
        List<(string Type, string Name)> fields = [];
        IReadOnlyList<GlobalParamSpec> specs = ShaderGlobalParamRegistry.StorageSpecs;
        for(int i = 0; i < specs.Count; i++)
        {
            GlobalParamSpec spec = specs[i];
            if(usage.ReferencesGlobal(spec.Id))
                fields.Add((spec.HlslType, spec.Name));
        }
        BuildCBuffer(result, C.CBuffer.GlobalName, C.CBuffer.GlobalRegister, fields);
    }

    static void BuildDrawCBufferHlsl(StringBuilder result, HlsxSourceUsageIndex usage)
    {
        List<(string Type, string Name)> fields = [];
        IReadOnlyList<DrawParamSpec> specs = ShaderDrawParamRegistry.StorageSpecs;
        for(int i = 0; i < specs.Count; i++)
        {
            DrawParamSpec spec = specs[i];
            if(usage.ReferencesDraw(spec.Id))
                fields.Add((spec.HlslType, spec.Name));
        }
        BuildCBuffer(result, C.CBuffer.DrawName, C.CBuffer.DrawRegister, fields);
    }

    static void BuildCBuffer(StringBuilder result, string name, int register, IReadOnlyList<(string Type, string Name)> fields)
    {
        result.Append("cbuffer ").Append(name).Append(" : register(b").Append(register).AppendLine(")");
        result.AppendLine("{");
        for(int i = 0; i < fields.Count; i++)
            result.Append("    ").Append(fields[i].Type).Append(' ').Append(fields[i].Name).AppendLine(";");
        result.AppendLine("};");
    }
}
