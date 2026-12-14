namespace Hlsx.Language.Mesh;

/// <summary>
/// Names of matrices supplied by a rendering host in its own shader source/buffer declarations.
/// HLSX does not reserve a cbuffer register or own their lifetime.
/// The matrices use row-vector multiplication (mul(vector, matrix)).
/// </summary>
public sealed record HlsxMeshTransformBindings(string ObjectToWorld, string WorldToClip, string NormalToWorld)
{
    /// <summary>Optional float3 host origin added ONLY to the reported WorldPosition.
    /// Projection may use camera-relative coordinates without changing authored world-space semantics.</summary>
    public string? WorldPositionOrigin { get; init; }
}
