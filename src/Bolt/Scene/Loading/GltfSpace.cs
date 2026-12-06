using System.Numerics;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// The one place where glTF's space becomes the engine's. glTF is right-handed with +Y up and the model's front
/// towards +Z, so +X is the model's left; Blitz3D is left-handed with +Y up, entities facing +Z and +X to the right.
/// X is negated: up stays up, the front still faces +Z (so <c>MoveEntity e,0,0,1</c> walks a character forward) and
/// the model's left stays its left. Negating Z instead would turn every model backwards.
/// </summary>
/// <remarks>
/// <para>With S = diag(-1, 1, 1), the mirror: a point p becomes S p (<see cref="Point"/>, also for normals and
/// translations); a rotation R becomes S R S (<see cref="Rotation"/>); a matrix M becomes S M S
/// (<see cref="Matrix"/>); scales and texture coordinates stay as they are (glTF's v runs down from the top, as
/// Blitz3D's). A mirror turns every triangle over, so two corners are swapped (<see cref="Corners"/>) and the side
/// the file calls the front (counter-clockwise in its right-handed space) is the engine's front (clockwise in its
/// left-handed one).</para>
/// <para>The values come from the glTF library as System.Numerics types, in which a matrix is written for row
/// vectors (the translation in its fourth row): the library turns glTF's column-major numbers into that form when
/// it reads them.</para>
/// </remarks>
internal static class GltfSpace
{
    /// <summary>A position, normal or translation: x negated.</summary>
    public static BVector Point(Vector3 v) => new(Negated(v.X), v.Y, v.Z);

    /// <summary>A rotation. Mirrored, the quaternion (x, y, z, w) is (x, -y, -z, w): the axis is mirrored and the turn
    /// reversed. <see cref="BQuat"/> keeps the conjugate of that (see <see cref="BQuat.ToNumerics"/>), so its parts are
    /// w and (-x, y, z). Not normalized here.</summary>
    public static BQuat Rotation(Quaternion q) => new(q.W, new BVector(Negated(q.X), q.Y, q.Z));

    /// <summary>A matrix M (a node's matrix, an inverse bind matrix) as S M S: what it does to a mirrored point is
    /// the mirror image of what M does to the point. The fourth column is not read.</summary>
    public static BTransform Matrix(Matrix4x4 m) => new(
        new BMatrix(new BVector(m.M11, Negated(m.M12), Negated(m.M13)), new BVector(Negated(m.M21), m.M22, m.M23),
            new BVector(Negated(m.M31), m.M32, m.M33)),
        new BVector(Negated(m.M41), m.M42, m.M43));

    /// <summary>-x, but zero for zero: a plain minus would turn the many zeros of a model into negative zeros, which
    /// a program then prints as <c>-0.0</c>.</summary>
    static float Negated(float x) => 0f - x;

    /// <summary>The corners of a triangle the file gives as (a, b, c), in the order they are added: (a, c, b).</summary>
    public static (int A, int B, int C) Corners(int a, int b, int c) => (a, c, b);
}
