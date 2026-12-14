namespace Hlsx.Language.Text;

/// <summary>An authored literal or a CPU-owned material string; never GPU string storage.</summary>
public sealed record HlsxTextValue(string DefaultValue, string? ParameterName = null)
{
    public string Resolve(IReadOnlyDictionary<string, object> values) =>
        ParameterName != null && values.TryGetValue(ParameterName, out object? value) && value is string edited
            ? edited : DefaultValue;
}
