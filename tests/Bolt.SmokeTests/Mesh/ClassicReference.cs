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
        double alpha = material.Alpha * ((material.Effects & MaterialEffects.VertexAlpha) != 0 ? vertexColor.A / 255.0 : 1);
        return new Color(Byte(lit[0] + spec), Byte(lit[1] + spec), Byte(lit[2] + spec), Byte(alpha));
    }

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
        Color mc = vertexColour ? vertexColor : material.Color;
        double[] matColour = [mc.R / 255.0, mc.G / 255.0, mc.B / 255.0];

        bool fullBright = (material.Effects & MaterialEffects.FullBright) != 0;
        double[] sum = fullBright ? [1, 1, 1] : [scene.Ambient.R / 255.0, scene.Ambient.G / 255.0, scene.Ambient.B / 255.0];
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
            sum[0] += light.Color.R / 255.0 * nl * factor;
            sum[1] += light.Color.G / 255.0 * nl * factor;
            sum[2] += light.Color.B / 255.0 * nl * factor;
            if (material.Shininess > 0)
            {
                double[] h = Normalize([l[0] + v[0], l[1] + v[1], l[2] + v[2]]);
                spec += Math.Min(material.Shininess, 1) * Math.Pow(Math.Max(0, Dot(n, h)), material.Shininess * 128) * factor;
            }
        }
        double[] lit = [Clamp01(matColour[0] * sum[0]), Clamp01(matColour[1] * sum[1]), Clamp01(matColour[2] * sum[2])];
        return (lit, Clamp01(spec));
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
