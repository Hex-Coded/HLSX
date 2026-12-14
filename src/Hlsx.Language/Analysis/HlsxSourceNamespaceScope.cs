namespace Hlsx.Language.Analysis;

internal readonly record struct HlsxSourceNamespaceScope(string QualifiedName, int BodyOpen, int BodyClose);
