namespace Bolt.Scene.Loading;

/// <summary>
/// Curved patch faces of a Quake 3 level, as Blitz3D's q3bsprep.cpp makes them: the control grid is refined by
/// repeated averaging (<c>average()</c>, <c>subdivide()</c>, <c>patchFace()</c>), first along each control row, then
/// along every column, in the same order, so colours round as Blitz3D's do. Normals are averaged and not normalised.
/// </summary>
internal static class BspPatch
{
    /// <summary>Refines a control grid of <paramref name="width"/> x <paramref name="height"/> points (rows of
    /// <paramref name="width"/>, odd sizes of 3 or more) at <paramref name="level"/>: each span of two control points
    /// becomes <c>2^level</c> segments, so level 1 (for drawing) gives <c>((w-1)*2+1) x ((h-1)*2+1)</c> points and
    /// level 0 (for collisions) keeps <c>w x h</c> with the middle points moved onto the curve. Works in whatever
    /// coordinates the control points are in.</summary>
    public static BspVertex[] Refine(ReadOnlySpan<BspVertex> control, int width, int height, int level,
        out int outWidth, out int outHeight)
    {
        var step = 1 << level;
        outWidth = (width - 1) * step + 1;
        outHeight = (height - 1) * step + 1;
        var grid = new BspVertex[outWidth * outHeight];

        var t = 0;
        for (var y = 0; y < outHeight; y += step)
            for (var x = 0; x < outWidth; x += step)
                grid[y * outWidth + x] = control[t++];

        for (var y = 0; y < outHeight; y += step)
            for (var x = 0; x < outWidth - 1; x += step * 2)
                Subdivide(grid, level, y * outWidth + x, step);
        for (var x = 0; x < outWidth; x++)
            for (var y = 0; y < outHeight - 1; y += step * 2)
                Subdivide(grid, level, y * outWidth + x, outWidth * step);
        return grid;
    }

    /// <summary>Adds two triangles per cell of a <paramref name="width"/> x <paramref name="height"/> grid whose first
    /// point is <paramref name="firstVertex"/>: <c>(n, n+w, n+1)</c> and <c>(n+w+1, n+1, n+w)</c>.</summary>
    public static void AddTriangles(List<int> triangles, int firstVertex, int width, int height)
    {
        for (var y = 0; y < height - 1; y++)
        {
            var n = y * width + firstVertex;
            for (var x = 0; x < width - 1; x++, n++)
            {
                triangles.Add(n);
                triangles.Add(n + width);
                triangles.Add(n + 1);
                triangles.Add(n + width + 1);
                triangles.Add(n + 1);
                triangles.Add(n + width);
            }
        }
    }

    /// <summary>The three points at <paramref name="index"/>, +<paramref name="step"/>, +2*<paramref name="step"/>:
    /// at level 0 the middle one moves onto the curve; above, the halves are filled in and refined further.</summary>
    static void Subdivide(BspVertex[] grid, int level, int index, int step)
    {
        if (level == 0)
        {
            var t1 = Average(grid[index], grid[index + step]);
            var t2 = Average(grid[index + step], grid[index + step * 2]);
            grid[index + step] = Average(t1, t2);
            return;
        }
        grid[index + step / 2] = Average(grid[index], grid[index + step]);
        grid[index + step + step / 2] = Average(grid[index + step], grid[index + step * 2]);
        grid[index + step] = Average(grid[index + step / 2], grid[index + step + step / 2]);
        Subdivide(grid, level - 1, index, step / 2);
        Subdivide(grid, level - 1, index + step, step / 2);
    }

    /// <summary>Halfway: positions, normals and uvs halved, colour bytes <c>(a + b + 1) / 2</c>.</summary>
    static BspVertex Average(in BspVertex a, in BspVertex b) => new(
        (a.Position + b.Position) * .5f,
        (a.Normal + b.Normal) * .5f,
        (byte)((a.R + b.R + 1) / 2), (byte)((a.G + b.G + 1) / 2), (byte)((a.B + b.B + 1) / 2),
        (a.LightmapUv + b.LightmapUv) * .5f,
        (a.TextureUv + b.TextureUv) * .5f);
}
