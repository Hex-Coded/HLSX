using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

internal static class HlsxStandardLibraryApplicabilityFormatter
{
    public static string FormatStages(HlsxShaderStageMask stages)
    {
        List<string> names = [];
        if((stages & HlsxShaderStageMask.Vertex) != 0)
            names.Add("Vertex");
        if((stages & HlsxShaderStageMask.Pixel) != 0)
            names.Add("Pixel");
        if((stages & HlsxShaderStageMask.Compute) != 0)
            names.Add("Compute");
        return names.Count == 0 ? "None" : string.Join(", ", names);
    }

    public static string FormatCapabilities(HlsxShaderCapability capabilities)
    {
        List<string> names = [];
        if((capabilities & HlsxShaderCapability.Derivatives) != 0)
            names.Add("Derivatives");
        return string.Join(", ", names);
    }
}
