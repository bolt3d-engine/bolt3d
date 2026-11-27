using System.Globalization;
using System.Text;
using Bolt.Scene;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// Writes what the Blitz probes in <c>Oracle/</c> print (<c>xloader-probe.bb</c>, <c>xloader-synth.bb</c>), from Bolt's
/// scene, so the two texts can be compared line by line (<see cref="AssertSameAsBlitz"/>). Numbers are compared as Blitz3D prints them, the ones matching only loosely listed:
/// Blitz prints six significant digits, and last-digit differences of its x87 arithmetic are not chased.
/// </summary>
internal static class XLoaderProbe
{
    static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    static string Tail(string name)
    {
        var cut = Math.Max(name.LastIndexOf('\\'), name.LastIndexOf('/'));
        return cut >= 0 ? name[(cut + 1)..] : name;
    }

    /// <summary>The file name of what Blitz3D's <c>TextureName</c> returns: the path lower-cased (as the Blitz command
    /// does with the scene's name).</summary>
    static string TextureTail(Surface s) => Tail((s.BrushState.GetTexture(0)?.Name ?? "").ToLowerInvariant());

    public static string Vert(Surface s, int v, bool synth)
    {
        var c = s.GetCoords(v);
        var n = s.GetNormal(v);
        var uv = s.GetTexCoords(v);
        var uv1 = s.GetTexCoords(v, 1);
        var colours = $"c {(int)s.GetRed(v)} {(int)s.GetGreen(v)} {(int)s.GetBlue(v)} {F(s.GetAlpha(v))}";
        return synth
            ? $"v{v} {F(c.X)} {F(c.Y)} {F(c.Z)} n {F(n.X)} {F(n.Y)} {F(n.Z)} uv {F(uv.X)} {F(uv.Y)} {F(uv1.X)} {F(uv1.Y)} {colours}"
            : $"v{v} {F(c.X)} {F(c.Y)} {F(c.Z)} n {F(n.X)} {F(n.Y)} {F(n.Z)} uv {F(uv.X)} {F(uv.Y)} uv1 {F(uv1.X)} {F(uv1.Y)} {colours}";
    }

    static void Surfaces(StringBuilder o, Model m, bool detail)
    {
        o.AppendLine($" surfaces {m.Surfaces.Count}");
        for (var i = 0; i < m.Surfaces.Count; i++)
        {
            var s = m.Surfaces[i];
            o.AppendLine($" s{i + 1} {s.VertexCount} {s.TriangleCount} tex[{TextureTail(s)}]");
            if (detail && s.VertexCount > 0)
            {
                o.AppendLine("  " + Vert(s, 0, false));
                o.AppendLine("  " + Vert(s, s.VertexCount / 2, false));
                o.AppendLine("  " + Vert(s, s.VertexCount - 1, false));
            }
            if (detail && s.TriangleCount > 0)
            {
                o.AppendLine($"  t0 {s.TriangleVertex(0, 0)} {s.TriangleVertex(0, 1)} {s.TriangleVertex(0, 2)}");
                var l = s.TriangleCount - 1;
                o.AppendLine($"  tl {s.TriangleVertex(l, 0)} {s.TriangleVertex(l, 1)} {s.TriangleVertex(l, 2)}");
            }
        }
    }

    static string Matrix(Entity e)
    {
        var m = e.WorldMatrix;
        return $"m {F(m.M11)} {F(m.M12)} {F(m.M13)} / {F(m.M21)} {F(m.M22)} {F(m.M23)} / {F(m.M31)} {F(m.M32)} {F(m.M33)}";
    }

    static string Pose(Entity e) =>
        $"pos {F(e.GetX())} {F(e.GetY())} {F(e.GetZ())} rot {F(e.Pitch())} {F(e.Yaw())} {F(e.Roll())}";

    static void Tree(StringBuilder o, Entity e, int depth, bool detail = false)
    {
        var indent = new string(' ', depth);
        o.AppendLine($"{indent}[{e.Name}] Mesh children {e.Children.Count} {Pose(e)}");
        o.AppendLine($"{indent} {Matrix(e)}");
        if (e is Model { Surfaces.Count: > 0 } m) Surfaces(o, m, detail);
        foreach (var c in e.Children) Tree(o, c, depth + 1, detail);
    }

    static void Poses(StringBuilder o, Entity e, int depth)
    {
        var indent = new string(' ', depth);
        o.AppendLine($"{indent}[{e.Name}] {Pose(e)}");
        o.AppendLine($"{indent} {Matrix(e)}");
        foreach (var c in e.Children) Poses(o, c, depth + 1);
    }

    /// <summary><c>3ds-synth.bb</c>'s <c>Run</c>: LoadMesh in detail, LoadAnimMesh in detail, then the tree's poses
    /// after <c>SetAnimTime</c> at frames 0 to 10 (animator.cpp: the time modulo the length, then <c>updateAnim</c>).</summary>
    public static void Synth3ds(StringBuilder o, World world, string path)
    {
        var m = Bolt.Scene.Loading.ModelLoader.Load(world, path)!;
        o.AppendLine("LoadMesh");
        Surfaces(o, m, true);
        o.AppendLine($" size {F(MeshOps.Width(m))} {F(MeshOps.Height(m))} {F(MeshOps.Depth(m))}");
        o.AppendLine($" children {m.Children.Count} name [{m.Name}]");
        m.Free();
        var a = Bolt.Scene.Loading.ModelLoader.LoadAnimated(world, path)!;
        var animation = Bolt.Scene.Loading.LoadedAnimation.Of(a)!;
        o.AppendLine($"LoadAnimMesh animlength {animation.Length}");
        Tree(o, a, 0, true);
        for (var f = 0; f <= 10; f++)
        {
            animation.PoseAt(f % animation.Length);   // fmod( time,_seq_len ), here never negative
            o.AppendLine($"frame {f}");
            Poses(o, a, 0);
        }
        a.Free();
    }

    /// <summary><c>xloader-probe.bb</c>: LoadMesh, then LoadAnimMesh of <paramref name="path"/>.</summary>
    public static string Corpus(World world, string path)
    {
        var o = new StringBuilder();
        var m = Bolt.Scene.Loading.ModelLoader.Load(world, path);
        Assert.NotNull(m);
        o.AppendLine("LoadMesh");
        Surfaces(o, m!, true);
        o.AppendLine($" size {F(MeshOps.Width(m!))} {F(MeshOps.Height(m!))} {F(MeshOps.Depth(m!))}");
        o.AppendLine($" children {m!.Children.Count} name [{m.Name}]");
        m.Free();
        var a = Bolt.Scene.Loading.ModelLoader.LoadAnimated(world, path);
        Assert.NotNull(a);
        o.AppendLine($"LoadAnimMesh animlength {Bolt.Scene.Loading.LoadedAnimation.Of(a!)?.Length ?? -1}");
        Tree(o, a!, 0);
        a!.Free();
        return o.ToString();
    }

    static void Dump(StringBuilder o, Model m)
    {
        o.AppendLine($" surfaces {m.Surfaces.Count}");
        for (var i = 0; i < m.Surfaces.Count; i++)
        {
            var s = m.Surfaces[i];
            o.AppendLine($" s{i + 1} {s.VertexCount} {s.TriangleCount}");
            for (var v = 0; v < s.VertexCount; v++) o.AppendLine("  " + Vert(s, v, true));
            for (var t = 0; t < s.TriangleCount; t++)
                o.AppendLine($"  t{t} {s.TriangleVertex(t, 0)} {s.TriangleVertex(t, 1)} {s.TriangleVertex(t, 2)}");
        }
    }

    /// <summary><c>xloader-synth.bb</c>'s <c>Run</c> for one file.</summary>
    public static void Synth(StringBuilder o, World world, string path, string name)
    {
        var m = Bolt.Scene.Loading.ModelLoader.Load(world, path)!;
        o.AppendLine($"{name} LoadMesh");
        Dump(o, m);
        m.Free();
        var a = Bolt.Scene.Loading.ModelLoader.LoadAnimated(world, path)!;
        o.AppendLine($"{name} LoadAnimMesh len {Bolt.Scene.Loading.LoadedAnimation.Of(a)!.Length} children {a.Children.Count}");
        var c = a.Children[0];
        o.AppendLine($" [{c.Name}] {Pose(c)}");
        o.AppendLine($"  {Matrix(c)}");
        Dump(o, (Model)c);
        a.Free();
    }

    /// <summary>The lines of an oracle file, without its comment lines.</summary>
    public static string[] Expected(string file) =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "Oracle", file))
            .Where(l => !l.StartsWith('#')).ToArray();

    /// <summary>A Blitz3D token against ours: the same text, or our float printed as Blitz3D prints it (exact); else
    /// within 2e-5 relative (absolute below 1): loose; else different.</summary>
    static Match Compare(string blitz, string ours)
    {
        if (blitz == ours) return Match.Exact;
        if (!double.TryParse(blitz, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !float.TryParse(ours, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
            return Match.Different;
        if (BlitzText.Float(f) == blitz) return Match.Exact;
        double y = f;
        if (double.IsNaN(x) || double.IsNaN(y)) return double.IsNaN(x) && double.IsNaN(y) ? Match.Exact : Match.Different;
        return Math.Abs(x - y) <= 2e-5 * Math.Max(1, Math.Max(Math.Abs(x), Math.Abs(y))) ? Match.Loose : Match.Different;
    }

    enum Match { Exact, Loose, Different }

    /// <summary>Line by line, token by token: every token as Blitz3D printed it, except numbers that differ only in
    /// the last printed digits (within 2e-5 relative, absolute below 1: x87 differences, not chased). Those are
    /// listed (file, line, Blitz3D's value, ours) to <paramref name="output"/> and returned.</summary>
    public static List<string> AssertSameAsBlitz(string[] expected, string actual, string file, ITestOutputHelper? output = null)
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
                switch (Compare(e[k], a[k]))
                {
                    case Match.Different: same = false; break;
                    case Match.Loose: loose.Add($"{file} printed line {i + 1} token {k + 1}: Blitz3D {e[k]}, Bolt {BlitzText.Float(float.Parse(a[k], CultureInfo.InvariantCulture))} ({a[k]})"); break;
                }
            }
            Assert.True(same, $"line {i + 1} differs:\n  Blitz: {expected[i]}\n  Bolt:  {lines[i]}");
        }
        Assert.Equal(expected.Length, lines.Length);
        output?.WriteLine($"{file}: {loose.Count} values matched only loosely");
        foreach (var l in loose) output?.WriteLine("  " + l);
        return loose;
    }

    /// <summary>The lines with every run of surface lines (a " sN ..." line and the detail lines under it) put in
    /// order of their texture name and vertex count, and renumbered: for meshes whose surface order real Blitz3D
    /// takes from heap addresses (see the loader).</summary>
    public static string[] SurfacesUnordered(IEnumerable<string> lines)
    {
        var result = new List<string>();
        var block = new List<List<string>>();
        void Flush()
        {
            var n = 1;
            foreach (var b in block.OrderBy(b => b[0][(b[0].IndexOf(' ', 2) + 1)..], StringComparer.Ordinal))
            {
                var head = b[0];
                result.Add($" s{n++}{head[head.IndexOf(' ', 2)..]}");
                result.AddRange(b.Skip(1));
            }
            block.Clear();
        }
        foreach (var line in lines)
        {
            if (line.StartsWith(" s", StringComparison.Ordinal) && line.Length > 2 && char.IsDigit(line[2]))
                block.Add([line]);
            else if (block.Count > 0 && line.StartsWith("  ", StringComparison.Ordinal) && (line.StartsWith("  v", StringComparison.Ordinal) || line.StartsWith("  t", StringComparison.Ordinal)))
                block[^1].Add(line);
            else
            {
                Flush();
                result.Add(line);
            }
        }
        Flush();
        return [.. result];
    }
}
