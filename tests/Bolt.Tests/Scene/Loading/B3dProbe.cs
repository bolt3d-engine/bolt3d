using System.Globalization;
using System.Text;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// Writes what <c>Oracle/b3d-probe.bb</c> prints, from Bolt's scene, for the files of <c>Oracle/b3d/</c>; and compares
/// two such texts (<see cref="Compare"/>): a number is equal when Bolt's value printed to six significant digits (as
/// Blitz3D prints) reads back as Blitz's printed value; otherwise it may differ in the last digits within 2e-5
/// relative (absolute below 1), and every such value is reported, as the owner's ruling asks.
/// </summary>
internal static class B3dProbe
{
    static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    static string Tail(string name)
    {
        var cut = Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/'));
        return (cut >= 0 ? name[(cut + 1)..] : name).ToLowerInvariant();
    }

    static string TexName(Brush b, int i) =>
        b.GetTexture(i) is { } t && t.Name.Length > 0 ? $"{Tail(t.Name)} {t.Width}" : "";

    static string Vert(Surface s, int v)
    {
        var c = s.GetCoords(v);
        var n = s.GetNormal(v);
        var uv = s.GetTexCoords(v);
        var uv1 = s.GetTexCoords(v, 1);
        return $"v{v} {F(c.X)} {F(c.Y)} {F(c.Z)} n {F(n.X)} {F(n.Y)} {F(n.Z)} uv {F(uv.X)} {F(uv.Y)} {F(uv1.X)} {F(uv1.Y)}"
            + $" c {(int)s.GetRed(v)} {(int)s.GetGreen(v)} {(int)s.GetBlue(v)} {F(s.GetAlpha(v))}";
    }

    static void Surfs(StringBuilder o, Model m, string ind)
    {
        o.AppendLine($"{ind} brush [{TexName(m.BrushState, 0)}] [{TexName(m.BrushState, 1)}]");
        o.AppendLine($"{ind} surfaces {m.Surfaces.Count}");
        for (var i = 0; i < m.Surfaces.Count; i++)
        {
            var s = m.Surfaces[i];
            o.AppendLine($"{ind} s{i + 1} {s.VertexCount} {s.TriangleCount} [{TexName(s.BrushState, 0)}] [{TexName(s.BrushState, 1)}]");
            for (var v = 0; v < s.VertexCount; v++) o.AppendLine($"{ind}  {Vert(s, v)}");
            for (var t = 0; t < s.TriangleCount; t++)
                o.AppendLine($"{ind}  t{t} {s.TriangleVertex(t, 0)} {s.TriangleVertex(t, 1)} {s.TriangleVertex(t, 2)}");
        }
    }

    static string Pose(Entity e) =>
        $"pos {F(e.GetX())} {F(e.GetY())} {F(e.GetZ())} rot {F(e.Pitch())} {F(e.Yaw())} {F(e.Roll())}"
        + $" global {F(e.GetX(true))} {F(e.GetY(true))} {F(e.GetZ(true))}";

    /// <summary>Blitz3D's <c>AnimLength</c> after <c>LoadAnimMesh</c>: -1 without an animator; the root's animator was
    /// played (<c>animate(1,0,0,0)</c>), so it gives the length; another has never played and gives 0.</summary>
    static int AnimLength(Entity e, Entity root) =>
        LoadedAnimation.Of(e) is { } a ? (e == root ? a.Length : 0) : -1;

    static void Tree(StringBuilder o, Entity e, Entity root, string ind)
    {
        o.AppendLine($"{ind}[{e.Name}] {(e is Model ? "Mesh" : "Pivot")} children {e.Children.Count} anim {AnimLength(e, root)}");
        o.AppendLine($"{ind} {Pose(e)}");
        var m = e.WorldMatrix;
        o.AppendLine($"{ind} m {F(m.M11)} {F(m.M12)} {F(m.M13)} / {F(m.M21)} {F(m.M22)} {F(m.M23)} / {F(m.M31)} {F(m.M32)} {F(m.M33)}");
        if (e is Model model) Surfs(o, model, ind);
        foreach (var c in e.Children) Tree(o, c, root, ind + " ");
    }

    static void Run(StringBuilder o, World world, string folder, string file)
    {
        var path = Path.Combine(folder, file);
        var m = ModelLoader.Load(world, path)!;
        Assert.NotNull(m);
        o.AppendLine($"{file} LoadMesh");
        Surfs(o, m, "");
        o.AppendLine($" size {F(MeshOps.Width(m))} {F(MeshOps.Height(m))} {F(MeshOps.Depth(m))}");
        o.AppendLine($" children {m.Children.Count} name [{m.Name}] anim {(LoadedAnimation.Of(m) is { } la ? la.Length : -1)}");
        m.Free();
        var a = ModelLoader.LoadAnimated(world, path)!;
        Assert.NotNull(a);
        o.AppendLine($"{file} LoadAnimMesh");
        Tree(o, a, a, "");
        a.Free();
    }

    /// <summary><c>b3d-probe.bb</c> over the files in <paramref name="folder"/>. The bend animation section uses
    /// <see cref="LoadedAnimation.PoseAt"/> with the time taken modulo the length, as animator.cpp
    /// <c>setAnimTime</c>.</summary>
    public static string All(World world, string folder)
    {
        var o = new StringBuilder();
        Run(o, world, folder, "static.b3d");
        Run(o, world, folder, "tree.b3d");
        Run(o, world, folder, "bend.b3d");
        var a = ModelLoader.LoadAnimated(world, Path.Combine(folder, "bend.b3d"))!;
        o.AppendLine("bend animation");
        var b0 = a.FindByName("bone0")!;
        var b1 = a.FindByName("bone1")!;
        var anim = LoadedAnimation.Of(a)!;
        for (var t = 0; t <= 20; t += 5)
        {
            var time = t % (float)anim.Length;
            if (time < 0) time += anim.Length;
            anim.PoseAt(time);
            o.AppendLine($"t {t} len {anim.Length}");
            o.AppendLine($" bone0 {Pose(b0)}");
            o.AppendLine($" bone1 {Pose(b1)}");
        }
        a.Free();
        var d = ModelLoader.LoadAnimated(world, Path.Combine(folder, "deep1024.b3d"));
        o.AppendLine($"deep1024 {(d is null ? 0 : 1)}");
        if (d?.FindByName("last") is Model last) o.AppendLine($" last 1 {F(last.GetY(true))} {last.Surfaces.Count}");
        d?.Free();
        var big = ModelLoader.Load(world, Path.Combine(folder, "bigsize.b3d"));
        o.AppendLine($"bigsize {(big is null ? 0 : 1)}");
        if (big is not null) o.AppendLine($" surfaces {big.Surfaces.Count}");
        big?.Free();
        return o.ToString();
    }

    /// <summary>The lines of an oracle file, without its comment lines.</summary>
    public static string[] Expected(string file) =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "Oracle", file))
            .Where(l => !l.StartsWith('#')).ToArray();

    /// <summary>Whether Bolt's number printed to six significant digits reads back as Blitz's printed number.</summary>
    static bool SameAsPrinted(double blitz, double bolt)
    {
        var six = double.Parse(bolt.ToString("G6", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return six == blitz || (six == 0 && blitz == 0);
    }

    /// <summary>Line by line, token by token (see the class). Returns the values that needed the tolerance, as
    /// "line: Blitz / Bolt".</summary>
    public static List<string> Compare(string[] expected, string actual)
    {
        var loose = new List<string>();
        var lines = actual.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
        for (var i = 0; i < Math.Min(expected.Length, lines.Length); i++)
        {
            var e = expected[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var a = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var same = e.Length == a.Length;
            for (var k = 0; same && k < e.Length; k++)
            {
                if (e[k] == a[k]) continue;
                if (!double.TryParse(e[k], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                    || !double.TryParse(a[k], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                {
                    same = false;
                    break;
                }
                if (SameAsPrinted(x, y)) continue;
                if (Math.Abs(x - y) <= 2e-5 * Math.Max(1, Math.Max(Math.Abs(x), Math.Abs(y))))
                    loose.Add($"{expected[i].Trim()} | token {k}: Blitz {e[k]} / Bolt {a[k]}");
                else
                    same = false;
            }
            Assert.True(same, $"line {i + 1} differs:\n  Blitz: {expected[i]}\n  Bolt:  {lines[i]}");
        }
        Assert.Equal(expected.Length, lines.Length);
        return loose;
    }
}
