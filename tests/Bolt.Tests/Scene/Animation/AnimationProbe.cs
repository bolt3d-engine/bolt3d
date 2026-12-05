using System.Globalization;
using System.Text;
using Bolt.Scene;

namespace Bolt.Tests.Scene.Animation;

/// <summary>
/// The Blitz programs in <c>Oracle/anim-*.bb</c> repeated on Bolt's scene, printing the same lines, and the comparison
/// with what real Blitz3D 1.98 printed (<c>Oracle/anim-*.txt</c>).
/// </summary>
/// <remarks>
/// Comparison, token by token: words compare exactly; a number compares as printed: both rounded to six significant
/// digits must agree (Blitz prints six), a printed 0 demands exactly zero, NaN must be NaN. A number written <c>~v</c>
/// in the expected file is a known x87 last-digit difference (owner's ruling: documented, not chased): it is checked
/// to 2e-5 relative or 2e-6 absolute, whichever is wider. The widest marks measured: 7e-6 relative (0.041256), and
/// 5.2e-7 absolute on a value of 0.024. Every such mark is listed in the N1 report. Off Windows x64 every number
/// is checked that way (see <see cref="ReferenceMaths"/>).
/// </remarks>
internal static class AnimationProbe
{
    static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>The Blitz function <c>Show</c>: animation state, local position and angles, the world matrix rows.</summary>
    public static void Show(StringBuilder o, Entity e, string tag)
    {
        var m = e.WorldMatrix;
        var p = e.GetPosition();
        o.AppendLine($"{tag} t {F(e.AnimTime)} s {e.AnimSeq} a {(e.Animating ? 1 : 0)} l {e.AnimLength} p {F(p.X)} {F(p.Y)} {F(p.Z)} " +
            $"r {F(e.Pitch())} {F(e.Yaw())} {F(e.Roll())} m {F(m.M11)} {F(m.M12)} {F(m.M13)} {F(m.M21)} {F(m.M22)} {F(m.M23)} " +
            $"{F(m.M31)} {F(m.M32)} {F(m.M33)}");
    }

    /// <summary>The Blitz function <c>Make</c>: a pivot with position, rotation and scale keys at frames 0, 30 and 60 in
    /// one sequence of 60 frames.</summary>
    public static Pivot Make(World w)
    {
        var p = w.CreatePivot();
        p.SetAnimKey(0);
        p.SetPosition(10, 0, 0); p.SetRotation(0, 90, 0); p.SetScale(2, 1, 1);
        p.SetAnimKey(30);
        p.SetPosition(10, 5, 10); p.SetRotation(45, 180, 0); p.SetScale(1, 3, 1);
        p.SetAnimKey(60);
        p.AddAnimSeq(60);
        return p;
    }

    public static string[] Expected(string file) =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Scene", "Animation", "Oracle", file))
            .Where(l => !l.StartsWith('#') && l.Length > 0).ToArray();

    public static string OracleFile(string file) => Path.Combine(AppContext.BaseDirectory, "Scene", "Animation", "Oracle", file);

    static bool Same(string expected, string actual)
    {
        var loose = expected.StartsWith('~');
        var e = loose ? expected[1..] : expected;
        if (e == actual) return true;
        if (!double.TryParse(e, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
            return false;
        if (double.IsNaN(x) || double.IsNaN(y)) return double.IsNaN(x) && double.IsNaN(y);
        if (double.IsInfinity(x) || double.IsInfinity(y)) return x == y;
        if (loose || !ReferenceMaths.Exact) return Math.Abs(x - y) <= Math.Max(2e-5 * Math.Abs(x), 2e-6);
        if (x == 0) return y == 0;
        return Sig6(x) == Sig6((float)y);
    }

    static string Sig6(double v) => ((float)v).ToString("E5", CultureInfo.InvariantCulture);

    /// <summary>Line by line, token by token (see the remarks).</summary>
    public static void AssertSameAsBlitz(string[] expected, string actual)
    {
        var lines = actual.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
        if (Environment.GetEnvironmentVariable("BOLT_ANIM_DUMP") is { Length: > 0 } dump)
            File.WriteAllLines(Path.Combine(dump, $"bolt-{expected.Length}.txt"), lines);
        var wrong = new List<string>();
        for (var i = 0; i < Math.Min(expected.Length, lines.Length); i++)
        {
            var e = expected[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var a = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (e.Length != a.Length || !e.Zip(a).All(p => Same(p.First, p.Second)))
                wrong.Add($"line {i + 1}:\n  Blitz: {expected[i]}\n  Bolt:  {lines[i]}");
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} lines differ:\n" + string.Join("\n", wrong.Take(20)));
        Assert.Equal(expected.Length, lines.Length);
    }
}
