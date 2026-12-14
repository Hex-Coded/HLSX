using System.Collections.Generic;
using System.Linq;
using Hlsx.Language.Collections;
using Hlsx.Language.Documentation;

namespace Hlsx.Language.StandardLibrary;

public sealed class HlsxStandardLibrarySymbol
{
    public string NamespaceName { get; }
    public string Name { get; }
    public string Path { get; }
    public string Symbol { get; }
    public HlsxStandardLibrarySymbolKind Kind { get; }
    public IReadOnlyList<string> Signatures { get; }
    public IReadOnlyList<HlsxStandardLibraryOverload> Overloads { get; }
    public string Signature => Signatures.Count > 0 ? Signatures[0] : "";
    public string DisplaySignature => Signatures.Count <= 1 ? Signature : Signature + "  (+" + (Signatures.Count - 1) + " overloads)";
    readonly IReadOnlyList<string> dependencies;
    public HlsxDocumentation Documentation { get; }
    public string Description => Documentation.Summary;
    public string Hlsl { get; }
    public string[] Dependencies => HlsxCollectionSnapshot.Clone(dependencies);
    internal IReadOnlyList<string> DependencyList => dependencies;
    public string ConstantValueText { get; }

    public HlsxStandardLibrarySymbol(string namespaceName, string name, HlsxStandardLibrarySymbolKind kind, string signature, string description, string hlsl, params string[] dependencies)
        : this(namespaceName, name, kind, [new HlsxStandardLibraryOverload(signature)], new HlsxDocumentation(description), hlsl, dependencies)
    {
    }

    public HlsxStandardLibrarySymbol(string namespaceName, string name, HlsxStandardLibrarySymbolKind kind, IReadOnlyList<string> signatures, HlsxDocumentation documentation, string hlsl, params string[] dependencies)
        : this(namespaceName, name, kind, (signatures ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => new HlsxStandardLibraryOverload(x)).ToArray(), documentation, hlsl, dependencies)
    {
    }

    public HlsxStandardLibrarySymbol(string namespaceName, string name, HlsxStandardLibrarySymbolKind kind, IReadOnlyList<HlsxStandardLibraryOverload> overloads, HlsxDocumentation documentation, string hlsl, params string[] dependencies)
    {
        if(string.IsNullOrWhiteSpace(namespaceName))
            throw new ArgumentException("Standard library namespace cannot be empty.", nameof(namespaceName));

        if(string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Standard library symbol name cannot be empty.", nameof(name));

        NamespaceName = namespaceName.Trim();
        Name = name.Trim();
        Path = NamespaceName + "." + Name;
        Symbol = kind == HlsxStandardLibrarySymbolKind.Type ? Name : "_" + NamespaceName + "_" + Name;
        Kind = kind;
        Overloads = HlsxCollectionSnapshot.Freeze((overloads ?? []).Where(x => x != null).GroupBy(x => x.Signature, StringComparer.Ordinal).Select(x => x.First()));
        Signatures = HlsxCollectionSnapshot.Freeze(Overloads.Select(x => x.Signature));
        Documentation = documentation ?? HlsxDocumentation.Empty;
        Hlsl = hlsl ?? "";
        this.dependencies = HlsxCollectionSnapshot.Freeze((dependencies ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal));
        ConstantValueText = kind == HlsxStandardLibrarySymbolKind.Constant ? ExtractConstantValueText(Hlsl) : "";

        if(Signatures.Count == 0)
            throw new ArgumentException("Standard library symbol must have at least one signature.", nameof(overloads));

        ValidateApplicabilityGroups();
    }

    public override string ToString() => Signature.Length > 0 ? Signature : Path;

    void ValidateApplicabilityGroups()
    {
        foreach(IGrouping<int, HlsxStandardLibraryOverload> group in Overloads.GroupBy(overload => overload.ParameterCount))
        {
            HlsxStandardLibraryOverload first = group.First();
            if(group.Any(overload => overload.AllowedStages != first.AllowedStages || overload.RequiredCapabilities != first.RequiredCapabilities))
                throw new ArgumentException($"Standard-library overloads with the same parameter count must share stage/capability applicability until type-aware stage resolution is available: {Path}({group.Key} parameters).", nameof(Overloads));
        }
    }

    static string ExtractConstantValueText(string hlsl)
    {
        int equals = hlsl.IndexOf('=');

        if(equals < 0)
            return "";

        int end = hlsl.IndexOf(';', equals);

        if(end < 0)
            end = hlsl.Length;

        return hlsl.Substring(equals + 1, end - equals - 1).Trim();
    }
}
