namespace Hlsx.Language.Text;

/// <summary>Shared compiler/host contract. Row order is identical for the generated shader and resource builder.</summary>
public sealed class HlsxTextPlan
{
    internal HlsxTextPlan(string source, IReadOnlyList<HlsxTextRequest> requests)
    {
        Source = source;
        Requests = Array.AsReadOnly(requests.ToArray());
    }

    public const string TextureName = "HlsxTextAtlas";
    public const int TextureSlot = 124;
    public const int MaximumRequests = 32;
    public const int MaximumTextLength = 256;

    public string Source { get; }
    public IReadOnlyList<HlsxTextRequest> Requests { get; }
    public bool RequiresTexture => Requests.Count != 0;

    public static HlsxTextPlan Create(string? source) => HlsxTextSourceLowering.Lower(source ?? "");

    public static bool MayUseText(string source) => HlsxTextSourceLowering.MayUseText(source);

    public bool DependsOn(string name) => Requests.Any(request => string.Equals(request.Content.ParameterName, name, StringComparison.Ordinal) || string.Equals(request.FontFamily.ParameterName, name, StringComparison.Ordinal));
}
