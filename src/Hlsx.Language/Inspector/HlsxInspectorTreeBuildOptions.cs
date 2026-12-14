using Hlsx.Language.Materials;

namespace Hlsx.Language.Inspector;
public sealed class HlsxInspectorTreeBuildOptions
{
    public bool IncludeHidden { get; set; }
    public bool IncludeAutomaticParameters { get; set; }
    public bool IncludeParameters { get; set; } = true;
    public bool IncludeResources { get; set; } = true;
    public bool GroupUngroupedItemsWhenAnyGroupsExist { get; set; } = true;
    public string UngroupedGroupName { get; set; } = "Ungrouped";
    /// <summary>
    /// Include injected Global/Draw engine parameters. Off for user-facing
    /// inspectors; the ShaderParameterGroupTree projection turns it on so the
    /// caller's own filter is the only policy.
    /// </summary>
    public bool IncludeEngineParameters { get; set; }
    /// <summary>Optional per-parameter inclusion filter, applied after the built-in filters.</summary>
    public Func<ShaderParameter, bool>? ParameterFilter { get; set; }
    /// <summary>Optional override for a parameter's group path (defaults to parameter.Group).</summary>
    public Func<ShaderParameter, string?>? ParameterGroupPathProvider { get; set; }
}