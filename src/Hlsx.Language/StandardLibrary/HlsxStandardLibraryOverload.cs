using Hlsx.Language.ShaderLanguage;

namespace Hlsx.Language.StandardLibrary;

public sealed class HlsxStandardLibraryOverload
{
    public string Signature { get; }
    public int ParameterCount { get; }
    public HlsxShaderStageMask AllowedStages { get; }
    public HlsxShaderCapability RequiredCapabilities { get; }
    public string Hlsl { get; }
    public bool IsStageRestricted => AllowedStages != HlsxShaderStageMask.AllStages;
    public bool RequiresCapabilities => RequiredCapabilities != HlsxShaderCapability.None;
    public bool HasDedicatedHlsl => !string.IsNullOrWhiteSpace(Hlsl);

    public HlsxStandardLibraryOverload(string signature, HlsxShaderStageMask allowedStages = HlsxShaderStageMask.AllStages, HlsxShaderCapability requiredCapabilities = HlsxShaderCapability.None)
        : this(signature, "", allowedStages, requiredCapabilities)
    {
    }

    public HlsxStandardLibraryOverload(string signature, string hlsl, HlsxShaderStageMask allowedStages = HlsxShaderStageMask.AllStages, HlsxShaderCapability requiredCapabilities = HlsxShaderCapability.None)
    {
        if(string.IsNullOrWhiteSpace(signature))
            throw new ArgumentException("Standard-library overload signature cannot be empty.", nameof(signature));
        if(allowedStages == HlsxShaderStageMask.None)
            throw new ArgumentOutOfRangeException(nameof(allowedStages), "A standard-library overload must be available in at least one shader stage.");
        Signature = signature.Trim();
        AllowedStages = allowedStages;
        RequiredCapabilities = requiredCapabilities;
        Hlsl = hlsl ?? "";
        ParameterCount = CountParameters(Signature);
    }

    static int CountParameters(string signature)
    {
        int open = signature.IndexOf('(');
        if(open < 0)
            return -1;
        int close = HlsxTextStructure.FindMatchingForward(signature, open, '(', ')');
        if(close < 0)
            throw new ArgumentException("Standard-library overload signature has unmatched parentheses.", nameof(signature));
        string parameters = signature[(open + 1)..close].Trim();
        if(parameters.Length == 0 || string.Equals(parameters, "void", StringComparison.Ordinal))
            return 0;
        return HlsxTextStructure.SplitTopLevel(parameters, ',').Count;
    }
}
