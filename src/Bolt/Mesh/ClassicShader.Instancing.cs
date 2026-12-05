namespace Bolt;

internal sealed partial class ClassicShader
{
    /// <summary>
    /// Instanced meshes (<see cref="Frame.DrawMeshInstanced"/>, <see cref="ShaderFeatures.Instanced"/>): on for every
    /// instanced draw. The world matrix of each copy comes as a per-instance <c>mat4</c> attribute at locations 8 to
    /// 11 (<see cref="Mesh.InstanceLayout"/>; the four rows of the row-vector matrix are the four columns the shader
    /// sees, as with <c>uWorld</c>) and replaces <c>uWorld</c> before the transform, so everything after it (lighting
    /// per vertex or per pixel, fog, cube layers, the other pieces) works with the copy's own matrix.
    /// </summary>
    /// <remarks>
    /// The normal matrix is worked out in the vertex shader from the copy's matrix rather than sent as a second
    /// matrix per copy: that would double what is uploaded for every copy every frame and take attribute locations 12
    /// to 15, the last a device is sure to have. A normal needs only the direction of the inverse transpose, and the
    /// inverse transpose of a 3x3 matrix is its cofactor matrix divided by its determinant: three cross products of
    /// the columns, with the sign of the determinant. So a copy scaled unevenly keeps its normals perpendicular to
    /// its surface, and a mirrored copy (negative determinant) keeps them pointing outwards. A matrix that cannot be
    /// inverted (determinant 0: a scale of 0 on an axis) uses the matrix itself, as <see cref="Prepare"/> does for
    /// <c>uNormalMatrix</c>.
    /// </remarks>
    internal static readonly ShaderPiece InstancedPiece = new(ShaderFeatures.Instanced,
        IsOn: context => context.Instanced,
        VertexDeclarations: "layout(location = 8) in mat4 aInstanceWorld;   // locations 8..11: one matrix for each copy",
        VertexPosition: """
            worldMatrix = aInstanceWorld;
            mat3 m = mat3(aInstanceWorld);
            mat3 cofactors = mat3(cross(m[1], m[2]), cross(m[2], m[0]), cross(m[0], m[1]));
            float det = dot(m[0], cofactors[0]);
            normalMatrix = mat4(det > 0.0 ? cofactors : (det < 0.0 ? -cofactors : m));
            """);
}
