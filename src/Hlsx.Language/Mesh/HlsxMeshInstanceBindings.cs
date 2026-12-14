namespace Hlsx.Language.Mesh;

/// <summary>
/// Host-supplied names of an instance array and its world and normal matrices.
/// The host owns the actual constant-buffer declaration and register choice.
/// The compiler only generates an SV_InstanceID-based mesh vertex entry point.
/// </summary>
public sealed record HlsxMeshInstanceBindings(string Array, string ObjectToWorldMember, string NormalToWorldMember);
