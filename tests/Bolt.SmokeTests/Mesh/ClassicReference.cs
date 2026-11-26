using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Blitz3D's lighting for one vertex, evaluated in plain C# (doubles) from gxscene.cpp, gxlight.cpp and Direct3D 7
/// fixed-function lighting, independently of the classic shader, to give the colours the smoke tests expect.
/// Three points were looked up on real Blitz3D 1.98 (see task E3's report): range/distance is not clamped at 1 near the
/// light; a point or spot light exactly at the vertex gives no light; the clamp to 0..1 comes after the material colour.
/// </summary>
internal static class ClassicReference
{
    /// <summary>
    /// The colour of one vertex before texturing, with specular added and alpha set, as 8-bit values. Position and normal
    /// are in object space; <paramref name="world"/> places them. Lights beyond <c>min(scene.MaxLights, 32)</c> are ignored.
    /// </summary>
    public static Color Shade(Vector3 position, Vector3 normal, Color vertexColor, Matrix4x4 world, Material material,
        SceneSettings scene, Vector3 cameraPosition)
    {
        var (lit, spec) = Light(position, normal, vertexColor, world, material, scene, cameraPosition);
        double alpha = Alpha(material, vertexColor);
        return new Color(Byte(lit[0] + spec), Byte(lit[1] + spec), Byte(lit[2] + spec), Byte(alpha));
    }

    /// <summary>The alpha of a vertex before texturing: Direct3D 7 takes the diffuse alpha from the vertex when vertex
    /// colours are on (gxscene.cpp sets COLORVERTEX for FX 2 only), else from the material. Vertex alpha (FX 32) only
    /// forces blending. Confirmed on Blitz3D 1.98 (see TexturingSmokeTests).</summary>
    public static double Alpha(Material material, Color vertexColor) =>
        (material.Effects & MaterialEffects.VertexColor) != 0 ? vertexColor.A / 255.0 : material.Alpha;

    /// <summary>The lit colour (0..1 per channel, clamped) and the white specular term (0..1) of one vertex.</summary>
    public static (double[] Lit, double Specular) Light(Vector3 position, Vector3 normal, Color vertexColor,
        Matrix4x4 world, Material material, SceneSettings scene, Vector3 cameraPosition)
    {
        // World position: row vector times the world matrix.
        double[] p =
        [
            position.X * world.M11 + position.Y * world.M21 + position.Z * world.M31 + world.M41,
            position.X * world.M12 + position.Y * world.M22 + position.Z * world.M32 + world.M42,
            position.X * world.M13 + position.Y * world.M23 + position.Z * world.M33 + world.M43,
        ];
        double[] n = Normalize(WorldNormal(normal, world));

        bool vertexColour = (material.Effects & MaterialEffects.VertexColor) != 0;
        double[] matColour = vertexColour
            ? [vertexColor.R / 255.0, vertexColor.G / 255.0, vertexColor.B / 255.0]
            : [material.Rgb.X, material.Rgb.Y, material.Rgb.Z];

        bool fullBright = (material.Effects & MaterialEffects.FullBright) != 0;
        var ambient = scene.AmbientRgb;
        double[] sum = fullBright ? [1, 1, 1] : [ambient.X, ambient.Y, ambient.Z];
        double spec = 0;
        int count = fullBright ? 0 : Math.Min(Math.Min(scene.MaxLights, 32), scene.Lights.Count);
        double[] v = Normalize([cameraPosition.X - p[0], cameraPosition.Y - p[1], cameraPosition.Z - p[2]]);

        for (int i = 0; i < count; i++)
        {
            var light = scene.Lights[i];
            double[] dir = light.Direction.LengthSquared() > 0
                ? Normalize([light.Direction.X, light.Direction.Y, light.Direction.Z])
                : [0, 0, 1];
            double[] l;
            double factor = 1;
            if (light.Kind == LightKind.Directional)
            {
                l = [-dir[0], -dir[1], -dir[2]];
            }
            else
            {
                double[] toLight = [light.Position.X - p[0], light.Position.Y - p[1], light.Position.Z - p[2]];
                double d = Math.Sqrt(Dot(toLight, toLight));
                if (d <= 0) continue;   // real Blitz3D: a light exactly at the vertex gives nothing
                l = [toLight[0] / d, toLight[1] / d, toLight[2] / d];
                factor = light.Range / d;   // Direct3D attenuation 1 / (d / range), not clamped
                if (light.Kind == LightKind.Spot)
                {
                    double inner = Math.Clamp((double)light.InnerConeDegrees, 0, 180);
                    double outer = Math.Clamp((double)light.OuterConeDegrees, inner, 180);
                    double cosInner = Math.Cos(inner / 2 * Math.PI / 180), cosOuter = Math.Cos(outer / 2 * Math.PI / 180);
                    double rho = -Dot(l, dir);
                    factor *= rho > cosInner ? 1 : rho <= cosOuter ? 0 : (rho - cosOuter) / (cosInner - cosOuter);
                }
            }
            double nl = Dot(n, l);
            if (nl <= 0) continue;
            sum[0] += light.Rgb.X * nl * factor;
            sum[1] += light.Rgb.Y * nl * factor;
            sum[2] += light.Rgb.Z * nl * factor;
            if (material.Shininess > 0)
            {
                double[] h = Normalize([l[0] + v[0], l[1] + v[1], l[2] + v[2]]);
                spec += Math.Min(material.Shininess, 1) * Math.Pow(Math.Max(0, Dot(n, h)), material.Shininess * 128) * factor;
            }
        }
        double[] lit = [Clamp01(matColour[0] * sum[0]), Clamp01(matColour[1] * sum[1]), Clamp01(matColour[2] * sum[2])];
        return (lit, Clamp01(spec));
    }

    // ---- Animation: bones and frames, applied before the world transform and the lighting ----

    /// <summary>
    /// A skinned vertex in object space: position <c>sum of w_k * (p times bone_k)</c> (row vector, the whole matrix),
    /// normal <c>sum of w_k * (n times the bone's 3x3)</c>, not normalised (<see cref="Light"/> normalises after the world
    /// transform). Weights as given; when they add up to 0 the vertex is not skinned and comes back as it was.
    /// </summary>
    public static (Vector3 Position, Vector3 Normal) Skin(Vector3 position, Vector3 normal, BoneWeights weights,
        ReadOnlySpan<Matrix4x4> bones)
    {
        (int Bone, double Weight)[] terms = [(weights.B0, weights.W0), (weights.B1, weights.W1), (weights.B2, weights.W2), (weights.B3, weights.W3)];
        if (terms.Sum(t => t.Weight) == 0) return (position, normal);
        double px = 0, py = 0, pz = 0, nx = 0, ny = 0, nz = 0;
        foreach (var (bone, w) in terms)
        {
            if (w == 0) continue;
            var m = bones[bone];
            px += w * (position.X * m.M11 + position.Y * m.M21 + position.Z * m.M31 + m.M41);
            py += w * (position.X * m.M12 + position.Y * m.M22 + position.Z * m.M32 + m.M42);
            pz += w * (position.X * m.M13 + position.Y * m.M23 + position.Z * m.M33 + m.M43);
            nx += w * (normal.X * m.M11 + normal.Y * m.M21 + normal.Z * m.M31);
            ny += w * (normal.X * m.M12 + normal.Y * m.M22 + normal.Z * m.M32);
            nz += w * (normal.X * m.M13 + normal.Y * m.M23 + normal.Z * m.M33);
        }
        return (new Vector3((float)px, (float)py, (float)pz), new Vector3((float)nx, (float)ny, (float)nz));
    }

    /// <summary>A vertex between two frames: position and normal each <c>a + (b - a) * t</c>; the normal is normalised later.</summary>
    public static (Vector3 Position, Vector3 Normal) Morph(Vector3 position, Vector3 normal, MorphTarget second, double t)
    {
        static float Mix(float a, float b, double t) => (float)(a + (b - a) * t);
        return (new Vector3(Mix(position.X, second.Position.X, t), Mix(position.Y, second.Position.Y, t), Mix(position.Z, second.Position.Z, t)),
            new Vector3(Mix(normal.X, second.Normal.X, t), Mix(normal.Y, second.Normal.Y, t), Mix(normal.Z, second.Normal.Z, t)));
    }

    // ---- Texturing and fog (gxscene.cpp's Direct3D 7 texture stages, texture.cpp, bbblitz3d.cpp) ----

    /// <summary>
    /// The texture coordinate a layer samples. Sphere maps: gxscene.cpp's sphere_mat on the camera-space normal,
    /// (0.5 * x + 0.5, -0.5 * y + 0.5). Otherwise the layer's coordinate set through texture.cpp's matrix, built from the
    /// values bbblitz3d.cpp stores: scale 1/Scale, angle -Rotation (radians), position -Offset; as a row vector
    /// (u, v, 1) times rows (c*sx, -s*sy), (s*sx, c*sy), (tx, ty).
    /// </summary>
    public static (double U, double V) Coordinates(TextureLayer layer, Vector2 uv0, Vector2 uv1, Vector3 cameraNormal)
    {
        if (layer.SphereMap) return (0.5 * cameraNormal.X + 0.5, -0.5 * cameraNormal.Y + 0.5);
        var t = layer.CoordSet == 1 ? uv1 : uv0;
        double angle = -(double)layer.RotationDegrees * Math.PI / 180, c = Math.Cos(angle), s = Math.Sin(angle);
        double sx = 1.0 / layer.Scale.X, sy = 1.0 / layer.Scale.Y, tx = -layer.Offset.X, ty = -layer.Offset.Y;
        return (t.X * c * sx + t.Y * s * sx + tx, t.X * -s * sy + t.Y * c * sy + ty);
    }

    /// <summary>The texel a nearest-filtered, repeating texture of the given size shows at (u, v); pixels top row first.</summary>
    public static Color Texel(Color[] pixels, int width, int height, double u, double v)
    {
        int x = (int)Math.Floor((u - Math.Floor(u)) * width), y = (int)Math.Floor((v - Math.Floor(v)) * height);
        return pixels[Math.Min(y, height - 1) * width + Math.Min(x, width - 1)];
    }

    /// <summary>
    /// One texture stage: <paramref name="current"/> (r, g, b, a in 0..1) combined with the texel. Colour operations:
    /// BLENDTEXTUREALPHA, MODULATE, ADD, DOTPRODUCT3 (4 * sum of (a - 0.5)(b - 0.5), in every channel), MODULATE2X,
    /// each clamped to 0..1. Alpha: MODULATE with a layer that has alpha, SELECTARG2 (unchanged) without.
    /// </summary>
    public static double[] Layer(double[] current, LayerBlend blend, bool hasAlpha, Color texel)
    {
        double[] t = [texel.R / 255.0, texel.G / 255.0, texel.B / 255.0];
        double ta = texel.A / 255.0;
        var r = new double[4];
        double dot = 4 * ((current[0] - 0.5) * (t[0] - 0.5) + (current[1] - 0.5) * (t[1] - 0.5) + (current[2] - 0.5) * (t[2] - 0.5));
        for (int i = 0; i < 3; i++)
        {
            r[i] = Clamp01(blend switch
            {
                LayerBlend.Alpha => t[i] * ta + current[i] * (1 - ta),
                LayerBlend.Multiply => current[i] * t[i],
                LayerBlend.Add => current[i] + t[i],
                LayerBlend.Dot3 => dot,
                LayerBlend.Multiply2x => 2 * current[i] * t[i],
                _ => current[i],
            });
        }
        r[3] = hasAlpha ? current[3] * ta : current[3];
        return r;
    }

    /// <summary>
    /// The pixel written: specular added to the textured colour and clamped, then Direct3D's linear fog by camera-space
    /// depth, <c>f = (far - depth) / (far - near)</c> clamped to 0..1, <c>f * colour + (1 - f) * fog colour</c>.
    /// </summary>
    public static Color Finish(double[] rgba, double specular, Camera? fog = null, double depth = 0)
    {
        double f = 1;
        if (fog is { Fog: FogMode.Linear }) f = Clamp01((fog.FogFar - depth) / (fog.FogFar - fog.FogNear));
        Color fc = fog?.FogColor ?? Color.Black;
        double Channel(int i, byte fogChannel) => f * Clamp01(rgba[i] + specular) + (1 - f) * fogChannel / 255.0;
        return new Color(Byte(Channel(0, fc.R)), Byte(Channel(1, fc.G)), Byte(Channel(2, fc.B)), Byte(rgba[3]));
    }

    /// <summary>
    /// brush.cpp turns the alpha test on only when layer 0's texture is masked; gxscene.cpp sets the reference to
    /// 128 * alpha (0 with vertex alpha) and the test to "greater", on the pixel's final alpha.
    /// </summary>
    public static bool PassesAlphaTest(Material material, double finalAlpha)
    {
        if (material.Layers[0]?.Masked != true) return true;
        double reference = (material.Effects & MaterialEffects.VertexAlpha) != 0 ? 0 : 128.0 / 255 * material.Alpha;
        return finalAlpha > reference;
    }

    /// <summary>The lit colour of a vertex as r, g, b, a (0..1) for <see cref="Layer"/>, and its specular term.</summary>
    public static (double[] Rgba, double Specular) Start(Vector3 position, Vector3 normal, Color vertexColor, Matrix4x4 world,
        Material material, SceneSettings scene, Vector3 cameraPosition)
    {
        var (lit, spec) = Light(position, normal, vertexColor, world, material, scene, cameraPosition);
        double alpha = Alpha(material, vertexColor);
        return ([lit[0], lit[1], lit[2], alpha], spec);
    }

    // ---- Cube layers (gxscene.cpp setTexState, CANVAS_TEX_CUBE) ----

    /// <summary>
    /// The world-space direction a cube layer looks up at a point. gxscene.cpp sets Direct3D 7's texture coordinate
    /// generation and then the texture matrix <c>inv_viewmatrix</c> (the transposed 3x3 of the view, no translation), so
    /// each camera-space vector is turned back into world space: mode 1 <c>D3DTSS_TCI_CAMERASPACEREFLECTIONVECTOR</c>
    /// (local viewer, the Direct3D default: <c>2 (E.N) N - E</c> with E the unit vector from the point to the eye), mode 2
    /// <c>CAMERASPACENORMAL</c> (the normal), mode 3 <c>CAMERASPACEPOSITION</c> (the point relative to the camera: the
    /// direction from the eye through the point, not bent). <paramref name="normal"/> need not be unit length.
    /// </summary>
    public static Vector3 CubeDirection(CubeMode mode, Vector3 point, Vector3 normal, Vector3 cameraPosition)
    {
        double[] p = [point.X - cameraPosition.X, point.Y - cameraPosition.Y, point.Z - cameraPosition.Z];
        double[] n = Normalize([normal.X, normal.Y, normal.Z]);
        double[] d = mode switch
        {
            CubeMode.Normal => n,
            CubeMode.Refraction => p,
            _ => Reflection(Normalize([-p[0], -p[1], -p[2]]), n),
        };
        return new Vector3((float)d[0], (float)d[1], (float)d[2]);

        static double[] Reflection(double[] e, double[] n)
        {
            double en = Dot(e, n);
            return [2 * en * n[0] - e[0], 2 * en * n[1] - e[1], 2 * en * n[2] - e[2]];
        }
    }

    /// <summary>
    /// The face a direction falls on and where on its picture, from the orientation table of Blitz3D's SetCubeFace faces
    /// (each the picture a 90-degree camera at the centre sees): face, picture right and picture up, each -1..1, and how
    /// far the direction is from the nearest face edge (0 on an edge, 1 at a face centre). Left -X (right +Z), Forward +Z
    /// (right +X), Right +X (right -Z), Backward -Z (right -X), all with up +Y; Up +Y (up -Z, right +X), Down -Y (up +Z,
    /// right +X).
    /// </summary>
    public static (CubeFace Face, double Right, double Up, double Margin) CubeFaceAt(Vector3 direction)
    {
        double x = direction.X, y = direction.Y, z = direction.Z, ax = Math.Abs(x), ay = Math.Abs(y), az = Math.Abs(z);
        CubeFace face;
        double right, up, major;
        if (ax >= ay && ax >= az)
        {
            major = ax;
            (face, right, up) = x > 0 ? (CubeFace.Right, -z, y) : (CubeFace.Left, z, y);
        }
        else if (ay >= az)
        {
            major = ay;
            (face, right, up) = y > 0 ? (CubeFace.Up, x, -z) : (CubeFace.Down, x, z);
        }
        else
        {
            major = az;
            (face, right, up) = z > 0 ? (CubeFace.Forward, x, y) : (CubeFace.Backward, -x, y);
        }
        right /= major;
        up /= major;
        return (face, right, up, 1 - Math.Max(Math.Abs(right), Math.Abs(up)));
    }

    /// <summary>The texel of an n x n face picture (top row first) at picture coordinates right, up (each -1..1).</summary>
    public static Color CubeTexel(Color[] face, int n, double right, double up)
    {
        int x = Math.Clamp((int)Math.Floor((right + 1) / 2 * n), 0, n - 1), y = Math.Clamp((int)Math.Floor((1 - up) / 2 * n), 0, n - 1);
        return face[y * n + x];
    }

    /// <summary>Converts a 0..1 value to a byte the way the GPU writes an 8-bit target: clamped, then rounded.</summary>
    public static byte Byte(double x) => (byte)Math.Round(Clamp01(x) * 255);

    /// <summary>The normal transformed by the inverse transpose of the world matrix's 3x3 part (cofactors, unnormalised).</summary>
    private static double[] WorldNormal(Vector3 nrm, Matrix4x4 w)
    {
        // Rows of the 3x3 part; for row vectors the normal goes through inverse(W)^T, which is cofactor(W) / det.
        double a = w.M11, b = w.M12, c = w.M13, d = w.M21, e = w.M22, f = w.M23, g = w.M31, h = w.M32, k = w.M33;
        double[,] cof =
        {
            { e * k - f * h, -(d * k - f * g), d * h - e * g },
            { -(b * k - c * h), a * k - c * g, -(a * h - b * g) },
            { b * f - c * e, -(a * f - c * d), a * e - b * d },
        };
        double det = a * cof[0, 0] + b * cof[0, 1] + c * cof[0, 2];
        double s = det < 0 ? -1 : 1;   // dividing by det only scales, but its sign flips the direction
        double[] x = [nrm.X, nrm.Y, nrm.Z];
        // n' (row) = n * inverse(W)^T, and inverse(W)^T = cof / det, so n'_j = sum_i n_i * cof[i, j] / det.
        return
        [
            s * (x[0] * cof[0, 0] + x[1] * cof[1, 0] + x[2] * cof[2, 0]),
            s * (x[0] * cof[0, 1] + x[1] * cof[1, 1] + x[2] * cof[2, 1]),
            s * (x[0] * cof[0, 2] + x[1] * cof[1, 2] + x[2] * cof[2, 2]),
        ];
    }

    private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

    private static double[] Normalize(double[] a)
    {
        double len = Math.Sqrt(Dot(a, a));
        return len > 0 ? [a[0] / len, a[1] / len, a[2] / len] : [0, 0, 0];
    }

    private static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
}
