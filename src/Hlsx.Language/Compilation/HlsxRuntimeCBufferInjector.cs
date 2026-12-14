using System.Text;
using System.Text.RegularExpressions;
using Hlsx.Language.AutoParams;
using Hlsx.Language.ShaderLanguage;
using C = Hlsx.Language.ShaderLanguage.HlsxConventions;

namespace Hlsx.Language.Compilation;

internal static class HlsxRuntimeCBufferInjector
{
    static readonly Regex CBufferRegisterRegex = new(@"\bcbuffer\s+\w+\s*:\s*register\s*\(\s*(?:b\s*(?<slot>\d+)(?:\s*,\s*space\s*(?<space>\d+))?|space\s*(?<space>\d+)\s*,\s*b\s*(?<slot>\d+))\s*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string InjectMissingRuntimeCBuffers(string hlsl, HlsxSourceUsageIndex? usage)
    {
        hlsl ??= "";
        usage ??= HlsxSourceUsageIndex.Empty;
        StringBuilder prefix = new();
        if(usage.ReferencedGlobalIds.Count > 0 && !HasCBufferRegister(hlsl, C.CBuffer.GlobalRegister))
        {
            _ = prefix.Append(BuildGlobalCBufferHlsl(usage));
            _ = prefix.AppendLine();
        }
        if(usage.ReferencedDrawIds.Count > 0 && !HasCBufferRegister(hlsl, C.CBuffer.DrawRegister))
        {
            _ = prefix.Append(BuildDrawCBufferHlsl(usage));
            _ = prefix.AppendLine();
        }
        return prefix.Length == 0 ? hlsl : prefix.Append(hlsl).ToString();
    }

    static string BuildGlobalCBufferHlsl(HlsxSourceUsageIndex usage)
    {
        List<string> storageNames = [];
        IReadOnlyList<GlobalParamSpec> specs = ShaderGlobalParamRegistry.StorageSpecs;
        for(int i = 0; i < specs.Count; i++)
            if(usage.ReferencesGlobal(specs[i].Id))
                storageNames.Add(specs[i].Name);
        return ShaderGlobalParamRegistry.Layout.ToSparseHlsl(C.CBuffer.GlobalName, C.CBuffer.GlobalRegister, storageNames);
    }

    static string BuildDrawCBufferHlsl(HlsxSourceUsageIndex usage)
    {
        List<string> storageNames = [];
        IReadOnlyList<DrawParamSpec> specs = ShaderDrawParamRegistry.StorageSpecs;
        for(int i = 0; i < specs.Count; i++)
            if(usage.ReferencesDraw(specs[i].Id))
                storageNames.Add(specs[i].Name);
        return ShaderDrawParamRegistry.Layout.ToSparseHlsl(C.CBuffer.DrawName, C.CBuffer.DrawRegister, storageNames);
    }

    static bool HasCBufferRegister(string source, int register)
    {
        HlsxSourceSnapshot snapshot = HlsxSourceScanner.CreateSnapshot(source);
        string codeMask = snapshot.CodeMask;
        foreach(Match match in CBufferRegisterRegex.Matches(codeMask))
        {
            if(!snapshot.IsExecutableRange(match.Index, match.Length) || !int.TryParse(match.Groups["slot"].Value, out int slot) || slot != register)
                continue;
            if(HlsxRegisterSyntax.IsDefaultSpace(match))
                return true;
        }
        return false;
    }
}
