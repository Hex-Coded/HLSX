using System.Text;
using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

public static class HlsxStandardLibraryApplicabilityText
{
    public static bool HasExplicitApplicability(HlsxStandardLibrarySymbol? symbol) => symbol != null && symbol.Overloads.Any(overload => overload.IsStageRestricted || overload.RequiresCapabilities);

    public static string Describe(HlsxStandardLibraryOverload overload)
    {
        if(overload == null)
            throw new ArgumentNullException(nameof(overload));
        string stages = HlsxStandardLibraryApplicabilityFormatter.FormatStages(overload.AllowedStages);
        string capabilities = HlsxStandardLibraryApplicabilityFormatter.FormatCapabilities(overload.RequiredCapabilities);
        return capabilities.Length == 0 ? "Stages: " + stages : "Stages: " + stages + "; Requires: " + capabilities;
    }

    public static string Append(string text, HlsxStandardLibrarySymbol symbol)
    {
        if(!HasExplicitApplicability(symbol))
            return text ?? "";
        StringBuilder sb = new(text ?? "");
        if(sb.Length > 0)
            _ = sb.AppendLine().AppendLine();
        _ = sb.AppendLine("Stage availability:");
        for(int i = 0; i < symbol.Overloads.Count; i++)
        {
            HlsxStandardLibraryOverload overload = symbol.Overloads[i];
            _ = sb.Append("  ").AppendLine(overload.Signature);
            _ = sb.Append("    Stages: ").AppendLine(HlsxStandardLibraryApplicabilityFormatter.FormatStages(overload.AllowedStages));
            if(overload.RequiredCapabilities != HlsxShaderCapability.None)
                _ = sb.Append("    Requires: ").AppendLine(HlsxStandardLibraryApplicabilityFormatter.FormatCapabilities(overload.RequiredCapabilities));
        }
        return sb.ToString().TrimEnd();
    }
}
