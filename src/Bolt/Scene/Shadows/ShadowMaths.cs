using System.Numerics;

namespace Bolt.Scene.Shadows;

/// <summary>
/// The matrices of shadow maps: cascade splits for directional lights, a directional matrix fitted to a slice of the
/// camera's view, a spot light's matrix and a point light's six. Pure maths, no GPU.
/// </summary>
/// <remarks>
/// <para>Every matrix takes a world point (row vector, <c>p * M</c>, as <see cref="Camera"/>) into OpenGL clip space
/// as <see cref="Camera.GetProjection"/> does, so the caster pass can draw with it as <c>uViewProj</c> into a tile:
/// x and y from -1 to 1 across the tile, z from -1 nearest the light to +1 farthest. Directional matrices are
/// orthographic (w = 1); spot and point matrices are perspective (w = the distance along the face's axis). Light
/// spaces are left-handed like the engine's: a light looks along its +Z axis with +Y up.</para>
/// <para>Degenerate input never gives a NaN matrix: a zero-length or non-finite direction, a light without a usable
/// range or position, or a slice that has no extent gives "no tile" (null or false) instead, and that light draws
/// without shadow.</para>
/// </remarks>
public static class ShadowMaths
{
    /// <summary>How many cascades a directional light has.</summary>
    public const int CascadeCount = 3;

    /// <summary>The weight of the logarithmic split against the even one in <see cref="CascadeSplits(float, float, int)"/>.</summary>
    public const float CascadeLambda = 0.75f;

    /// <summary>A spot or point light's map starts at <see cref="Light.Range"/> times this, or at
    /// <see cref="MaxNear"/> when that is nearer.</summary>
    public const float NearPerRange = 1f / 100;

    /// <summary>The farthest from a spot or point light its map may start, in world units: with a large range (Blitz3D's
    /// default is 1000) casters close to the light are still in the map.</summary>
    public const float MaxNear = 1;

    /// <summary>A spot or point light's map reaches to <see cref="Light.Range"/> times this: a light is not cut off at
    /// its range (it falls off as range / distance), so its shadows reach well beyond it.</summary>
    public const float FarPerRange = 10;

    /// <summary>The widest cone a spot light's map covers, in degrees (full angle); a wider cone is covered to this
    /// angle and lit without shadow outside it.</summary>
    public const float MaxSpotDegrees = 170;

    /// <summary>The narrowest cone a spot light's map covers, in degrees.</summary>
    public const float MinSpotDegrees = 1;

    /// <summary>The fitted radius of a directional map is rounded up to a multiple of this (world units) so float noise
    /// does not change its size as the camera turns.</summary>
    const float RadiusStep = 1f / 16;

    /// <summary>
    /// The view depths at which each of <paramref name="count"/> cascades ends, the first starting at
    /// <paramref name="near"/> and the last ending at <paramref name="shadowDistance"/>: the practical split,
    /// <c>Î» n (f/n)^(i/N) + (1 - Î»)(n + (f - n) i / N)</c> with Î» = <see cref="CascadeLambda"/>. A distance at or before
    /// <paramref name="near"/> gives empty cascades, every end at <paramref name="near"/> (no slice, so no tile).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="near"/> is not a finite number above 0;
    /// <paramref name="shadowDistance"/> is NaN or infinite; <paramref name="count"/> is not 1 to
    /// <see cref="ShadowSet.MaxTilesPerLight"/>.</exception>
    public static float[] CascadeSplits(float near, float shadowDistance, int count)
    {
        if (count is < 1 or > ShadowSet.MaxTilesPerLight)
            throw new ArgumentOutOfRangeException(nameof(count), count, $"A light has 1 to {ShadowSet.MaxTilesPerLight} cascades.");
        var ends = new float[count];
        CascadeSplits(near, shadowDistance, ends);
        return ends;
    }

    /// <summary><see cref="CascadeSplits(float, float, int)"/> into <paramref name="ends"/>, one cascade per element,
    /// without allocating.</summary>
    /// <exception cref="ArgumentOutOfRangeException">As <see cref="CascadeSplits(float, float, int)"/>, with the count
    /// being the length of <paramref name="ends"/>.</exception>
    public static void CascadeSplits(float near, float shadowDistance, Span<float> ends)
    {
        if (!(near > 0) || !float.IsFinite(near))
            throw new ArgumentOutOfRangeException(nameof(near), near, "The near distance must be a finite number above 0.");
        if (!float.IsFinite(shadowDistance))
            throw new ArgumentOutOfRangeException(nameof(shadowDistance), shadowDistance, "The shadow distance must be a finite number.");
        var count = ends.Length;
        if (count is < 1 or > ShadowSet.MaxTilesPerLight)
            throw new ArgumentOutOfRangeException(nameof(ends), count, $"A light has 1 to {ShadowSet.MaxTilesPerLight} cascades.");
        if (shadowDistance <= near)
        {
            ends.Fill(near);
            return;
        }
        double n = near, f = shadowDistance;
        for (var i = 1; i < count; i++)
        {
            var t = (double)i / count;
            ends[i - 1] = (float)(CascadeLambda * n * Math.Pow(f / n, t) + (1 - CascadeLambda) * (n + (f - n) * t));
        }
        ends[count - 1] = shadowDistance;
    }

    /// <summary>
    /// The eight world-space corners of the part of a camera's view between view depths <paramref name="near"/> and
    /// <paramref name="far"/> (distances along the camera's +Z), as <see cref="Camera.GetProjection"/> shapes the view:
    /// at depth d a perspective view is <c>2 d / zoom</c> wide, an orthographic one <c>2 cameraNear / zoom</c> wide
    /// whatever the depth, and as high as the viewport's aspect makes it. Corners 0-3 are at <paramref name="near"/>,
    /// 4-7 at <paramref name="far"/>. <paramref name="radius"/> is the distance from the corners' average to the
    /// farthest corner, measured through the camera matrix's rotation and scale but not its translation: it holds the
    /// world corners of a scaled camera (one under a scaled parent, say) and does not depend on where the camera is
    /// (far from the origin, world-space corners carry float noise); how the camera is turned changes it only by
    /// rounding noise, which <see cref="DirectionalMatrix(Vector3, ReadOnlySpan{Vector3}, float, int, Vector3, Vector3)"/>
    /// rounds away.
    /// False (and the corners and radius unspecified) when there is no such slice: <see cref="CameraProjection.None"/>,
    /// a zoom or viewport side that is not a finite number above 0, an orthographic camera whose
    /// <paramref name="cameraNear"/> is not, depths that are not finite with 0 &lt; near &lt; far, or a camera matrix
    /// that gives a corner that is not finite.
    /// </summary>
    /// <param name="cameraWorld">The camera's world matrix (the inverse of its view matrix).</param>
    /// <param name="projection">The camera's projection.</param>
    /// <param name="zoom">The camera's zoom.</param>
    /// <param name="cameraNear">The camera's own near distance (<see cref="Camera.Near"/>): an orthographic view is as
    /// wide as it makes it; not used for a perspective one.</param>
    /// <param name="viewportWidth">The viewport's width, for the aspect.</param>
    /// <param name="viewportHeight">The viewport's height, for the aspect.</param>
    /// <param name="near">Where the slice starts, in view depth.</param>
    /// <param name="far">Where the slice ends, in view depth.</param>
    /// <param name="corners">Eight corners.</param>
    /// <param name="radius">The slice's bounding radius for <see cref="DirectionalMatrix(Vector3, ReadOnlySpan{Vector3}, float, int, Vector3, Vector3)"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="corners"/> is not 8 long.</exception>
    public static bool FrustumSlice(Matrix4x4 cameraWorld, CameraProjection projection, float zoom, float cameraNear,
        float viewportWidth, float viewportHeight, float near, float far, Span<Vector3> corners, out float radius)
    {
        radius = 0;
        if (corners.Length != 8) throw new ArgumentException("A frustum slice has eight corners.", nameof(corners));
        if (projection == CameraProjection.None) return false;
        if (!Positive(zoom) || !Positive(viewportWidth) || !Positive(viewportHeight)) return false;
        if (!Positive(near) || !Positive(far) || !(far > near)) return false;
        var ortho = projection == CameraProjection.Orthographic;
        if (ortho && !Positive(cameraNear)) return false;
        var aspect = viewportHeight / viewportWidth;
        Span<Vector3> view = stackalloc Vector3[8];
        var sum = Vector3.Zero;
        for (var k = 0; k < 8; k++)
        {
            var depth = k < 4 ? near : far;
            var halfWidth = (ortho ? cameraNear : depth) / zoom;
            var halfHeight = halfWidth * aspect;
            var x = (k & 3) is 0 or 3 ? -halfWidth : halfWidth;   // 0 top left, 1 top right, 2 bottom right, 3 bottom left
            var y = (k & 3) < 2 ? halfHeight : -halfHeight;
            view[k] = new Vector3(x, y, depth);
            sum += view[k];
            var c = Vector3.Transform(view[k], cameraWorld);
            if (!float.IsFinite(c.X) || !float.IsFinite(c.Y) || !float.IsFinite(c.Z)) return false;
            corners[k] = c;
        }
        var centre = sum / 8;
        // in the camera's linear space, without its translation: exact for a scaled camera (uniformly or not), and
        // free of the float noise world-space corners carry far from the origin
        foreach (var v in view) radius = MathF.Max(radius, Vector3.TransformNormal(v - centre, cameraWorld).Length());
        return Positive(radius);
    }

    /// <summary><see cref="DirectionalMatrix(Vector3, ReadOnlySpan{Vector3}, float, int, Vector3, Vector3)"/> with no
    /// caster box: the map holds only what lies within the slice's bounding sphere, so a caster outside it, between the
    /// light and the slice, is left out. The caster pass uses the overload with a box.</summary>
    public static Matrix4x4? DirectionalMatrix(Vector3 lightDirection, ReadOnlySpan<Vector3> slice, float radius, int mapSize) =>
        DirectionalMatrix(lightDirection, slice, radius, mapSize, Vector3.One, -Vector3.One);

    /// <summary>
    /// An orthographic map for a directional light shining along <paramref name="lightDirection"/> that holds a slice of
    /// the camera's view (<see cref="FrustumSlice"/>, which gives the corners and <paramref name="radius"/>), the usual
    /// stable cascade:
    /// <list type="bullet">
    /// <item>The square covers the slice's bounding sphere (centred on the corners' average, the radius as
    /// <see cref="FrustumSlice"/> measures it, rounded up to 1/16), so its size depends only on the slice's shape: turning or moving the camera does
    /// not change it.</item>
    /// <item>The square's centre is snapped to whole texels of a <paramref name="mapSize"/> map in the light's space, so
    /// moving the camera moves the map by whole texels and shadow edges do not swim.</item>
    /// <item>Depth runs from the sphere's far side back towards the light to the sphere's near side, or further, to the
    /// nearest point of the caster box (<paramref name="casterMin"/>..<paramref name="casterMax"/>, world space) when
    /// that is nearer the light: casters outside the camera's view, between the light and the slice, still cast into it.
    /// The box only reaches back; it never moves or widens the square. Pass a box with min above max (or one that is
    /// not finite) for none; a box whose corners, turned into the light's space, are not finite is ignored too.</item>
    /// </list>
    /// The light's space has +Z along the direction and +Y as near the world's +Y as it can be (the world's +Z when the
    /// light shines straight up or down). Null (no tile) when the direction has no length or is not finite, the slice's
    /// corners are not finite, the radius is not a finite number above 0, or the matrix would hold a value that is not
    /// finite (a slice too far out for float).
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="slice"/> is not 8 corners.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mapSize"/> is not a tile size (a power of two
    /// from <see cref="ShadowAtlas.MinTileSize"/> to <see cref="ShadowAtlas.MaxTileSize"/>; round it with
    /// <see cref="ShadowAtlas.TileSize"/>).</exception>
    public static Matrix4x4? DirectionalMatrix(Vector3 lightDirection, ReadOnlySpan<Vector3> slice, float radius,
        int mapSize, Vector3 casterMin, Vector3 casterMax)
    {
        if (slice.Length != 8) throw new ArgumentException("A frustum slice has eight corners.", nameof(slice));
        CheckMapSize(mapSize);
        if (LightRotation(lightDirection) is not { } rotation) return null;
        if (!Positive(radius)) return null;

        var sum = Vector3.Zero;
        foreach (var c in slice)
        {
            if (!float.IsFinite(c.X) || !float.IsFinite(c.Y) || !float.IsFinite(c.Z)) return null;
            sum += c;
        }
        var centre = sum / 8;
        radius = MathF.Ceiling(radius / RadiusStep) * RadiusStep;
        if (!(radius > 0) || !float.IsFinite(radius) || !float.IsFinite(centre.X + centre.Y + centre.Z)) return null;

        // the centre in the light's space, snapped to whole texels across the square
        var lc = Vector3.Transform(centre, rotation);
        var texel = 2 * radius / mapSize;
        var cx = MathF.Round(lc.X / texel) * texel;
        var cy = MathF.Round(lc.Y / texel) * texel;
        if (!float.IsFinite(cx) || !float.IsFinite(cy)) return null;

        var zNear = lc.Z - radius;
        var zFar = lc.Z + radius;
        if (casterMin.X <= casterMax.X && casterMin.Y <= casterMax.Y && casterMin.Z <= casterMax.Z
            && float.IsFinite(casterMin.X + casterMin.Y + casterMin.Z + casterMax.X + casterMax.Y + casterMax.Z))
        {
            var boxNear = zNear;
            for (var k = 0; k < 8 && float.IsFinite(boxNear); k++)
            {
                var corner = new Vector3((k & 1) == 0 ? casterMin.X : casterMax.X, (k & 2) == 0 ? casterMin.Y : casterMax.Y,
                    (k & 4) == 0 ? casterMin.Z : casterMax.Z);
                boxNear = MathF.Min(boxNear, Vector3.Transform(corner, rotation).Z);
            }
            if (float.IsFinite(boxNear) && float.IsFinite(zFar - boxNear)) zNear = boxNear;   // else the box is ignored
        }
        var depth = zFar - zNear;
        if (!(depth > 0) || !float.IsFinite(depth)) return null;

        var projection = new Matrix4x4(
            1 / radius, 0, 0, 0,
            0, 1 / radius, 0, 0,
            0, 0, 2 / depth, 0,
            -cx / radius, -cy / radius, -(zFar + zNear) / depth, 1);
        return Finite(rotation * projection);
    }

    /// <summary>
    /// A spot light's map: a square perspective view from <see cref="Light.Position"/> along
    /// <see cref="Light.Direction"/>, as wide as <see cref="Light.OuterConeDegrees"/> (kept within
    /// <see cref="MinSpotDegrees"/>..<see cref="MaxSpotDegrees"/>), reaching from <see cref="Light.Range"/> times
    /// <see cref="NearPerRange"/> (at most <see cref="MaxNear"/>) to the range times <see cref="FarPerRange"/> (beyond
    /// that a light casts no shadow).
    /// The light's kind is not looked at. Null (no tile) when the range is not a finite number above 0, the position,
    /// direction or cone is not usable (see <see cref="ShadowMaths"/>), or the range or position is so large that the
    /// matrix would not be finite.
    /// </summary>
    public static Matrix4x4? SpotMatrix(Light light)
    {
        ArgumentNullException.ThrowIfNull(light);
        var cone = light.OuterConeDegrees;
        if (float.IsNaN(cone)) return null;
        if (!Reach(light, out var near, out var far)) return null;
        if (LightRotation(light.Direction) is not { } rotation) return null;
        var fov = Math.Clamp(cone, MinSpotDegrees, MaxSpotDegrees) * MathF.PI / 180;
        var scale = 1 / MathF.Tan(fov / 2);
        return Finite(Matrix4x4.CreateTranslation(-light.Position) * rotation * Perspective(scale, near, far));
    }

    /// <summary>
    /// A point light's six maps, 90 degrees square each, from <see cref="Light.Position"/> facing the world axes +X,
    /// -X, +Y, -Y, +Z, -Z in that order (<see cref="Light.Direction"/> is not used), reaching from
    /// <see cref="Light.Range"/> times <see cref="NearPerRange"/> (at most <see cref="MaxNear"/>) to the range times
    /// <see cref="FarPerRange"/>. Every
    /// direction from the light falls inside exactly one face (its dominant axis), apart from the edges the faces share.
    /// No face is mirrored (each light space is a proper rotation), so back faces are culled as for any camera. False
    /// (and <paramref name="faces"/> unspecified) when the range is not a finite number above 0, the position is not
    /// finite, or either is so large that a matrix would not be finite.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="faces"/> is not 6 long.</exception>
    public static bool PointMatrices(Light light, Span<Matrix4x4> faces)
    {
        ArgumentNullException.ThrowIfNull(light);
        if (faces.Length != 6) throw new ArgumentException("A point light has six faces.", nameof(faces));
        if (!Reach(light, out var near, out var far)) return false;
        var translation = Matrix4x4.CreateTranslation(-light.Position);
        var projection = Perspective(1, near, far);
        for (var i = 0; i < 6; i++)
        {
            var axis = i switch
            {
                0 => Vector3.UnitX, 1 => -Vector3.UnitX, 2 => Vector3.UnitY,
                3 => -Vector3.UnitY, 4 => Vector3.UnitZ, _ => -Vector3.UnitZ,
            };
            if (Finite(translation * LightRotation(axis)!.Value * projection) is not { } face) return false;
            faces[i] = face;
        }
        return true;
    }

    /// <summary><paramref name="m"/>, or null when it holds a value that is not finite (a range or position so large
    /// that the products overflow float): such a light gets no tile rather than an infinite matrix.</summary>
    static Matrix4x4? Finite(in Matrix4x4 m) =>
        float.IsFinite(m.M11) && float.IsFinite(m.M12) && float.IsFinite(m.M13) && float.IsFinite(m.M14)
        && float.IsFinite(m.M21) && float.IsFinite(m.M22) && float.IsFinite(m.M23) && float.IsFinite(m.M24)
        && float.IsFinite(m.M31) && float.IsFinite(m.M32) && float.IsFinite(m.M33) && float.IsFinite(m.M34)
        && float.IsFinite(m.M41) && float.IsFinite(m.M42) && float.IsFinite(m.M43) && float.IsFinite(m.M44)
            ? m : null;

    /// <summary>World to a light's space (rotation only): rows of the result map the light's +X, +Y, +Z to world
    /// directions, so <c>p * R</c> gives p's coordinates along them. +Z is <paramref name="direction"/> normalised,
    /// +Y as near the world's +Y as possible (the world's +Z when the direction is nearly vertical), +X = Y x Z
    /// (left-handed). Null for a direction without length or not finite.</summary>
    static Matrix4x4? LightRotation(Vector3 direction)
    {
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || !float.IsFinite(direction.Z)) return null;
        // scale up first so a tiny but real direction still normalises
        var largest = MathF.Max(MathF.Abs(direction.X), MathF.Max(MathF.Abs(direction.Y), MathF.Abs(direction.Z)));
        if (!(largest > 0)) return null;
        var z = Vector3.Normalize(direction / largest);
        var up = MathF.Abs(z.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        var x = Vector3.Normalize(Vector3.Cross(up, z));
        var y = Vector3.Cross(z, x);
        return new Matrix4x4(
            x.X, y.X, z.X, 0,
            x.Y, y.Y, z.Y, 0,
            x.Z, y.Z, z.Z, 0,
            0, 0, 0, 1);
    }

    /// <summary>A square perspective projection into OpenGL clip space, as <see cref="Camera.GetProjection"/>'s.</summary>
    static Matrix4x4 Perspective(float scale, float near, float far) => new(
        scale, 0, 0, 0,
        0, scale, 0, 0,
        0, 0, (far + near) / (far - near), 1,
        0, 0, -2 * far * near / (far - near), 0);

    /// <summary>The depth range of a spot or point light's map: from min(range * <see cref="NearPerRange"/>,
    /// <see cref="MaxNear"/>) to range * <see cref="FarPerRange"/>; false when its range or position is not usable.
    /// The depth numbers of the receiving shader are worked out from these, not from the matrix (see
    /// <see cref="ShadowLight.AddTile"/>).</summary>
    internal static bool Reach(Light light, out float near, out float far)
    {
        far = light.Range * FarPerRange;
        near = MathF.Min(light.Range * NearPerRange, MaxNear);
        var p = light.Position;
        return Positive(far) && near > 0 && far > near
            && float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
    }

    static void CheckMapSize(int mapSize)
    {
        if (mapSize < ShadowAtlas.MinTileSize || mapSize > ShadowAtlas.MaxTileSize || (mapSize & (mapSize - 1)) != 0)
            throw new ArgumentOutOfRangeException(nameof(mapSize), mapSize,
                $"A shadow map's size is a power of two from {ShadowAtlas.MinTileSize} to {ShadowAtlas.MaxTileSize}.");
    }

    static bool Positive(float v) => v > 0 && float.IsFinite(v);
}
