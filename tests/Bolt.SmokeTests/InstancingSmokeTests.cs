using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt.SmokeTests;

/// <summary>
/// Instanced drawing: one geometry drawn as many copies in one draw call, each with its own attributes from an
/// <see cref="InstanceBuffer"/>, into an 80x80 target read back. Opens a window on screen (the shared one of the "Gpu"
/// collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class InstancingSmokeTests(GpuFixture fixture)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private const int Cells = 10, CellPixels = 8, Size = Cells * CellPixels;
    private const float CellNdc = 2f / Cells;

    [StructLayout(LayoutKind.Sequential)]
    private struct Instance
    {
        public Vector2 Offset;
        public Vector4 Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PlainVertex
    {
        public Vector2 Position, Offset;
        public Vector4 Color;
    }

    private static readonly VertexLayout Position = new(new VertexElement("aPosition", VertexFormat.Float2));

    private static readonly VertexLayout PerInstance =
        new(new VertexElement("aOffset", VertexFormat.Float2), new VertexElement("aColor", VertexFormat.Float4)) { FirstLocation = 1 };

    /// <summary>The same three attributes, all per vertex: drawn by the same shader without instancing.</summary>
    private static readonly VertexLayout AllPerVertex = new(new VertexElement("aPosition", VertexFormat.Float2),
        new VertexElement("aOffset", VertexFormat.Float2), new VertexElement("aColor", VertexFormat.Float4));

    private static Shader InstancedShader() => Shader.Create(ShaderPrelude.Vertex + """
        layout(location = 0) in vec2 aPosition;
        layout(location = 1) in vec2 aOffset;
        layout(location = 2) in vec4 aColor;
        out vec4 vColor;
        void main() { vColor = aColor; gl_Position = vec4(aPosition + aOffset, 0.0, 1.0); }
        """, ShaderPrelude.Fragment + "in vec4 vColor; out vec4 fragColor; void main() { fragColor = vColor; }");

    private static Shader PlainShader() => Shader.Create(ShaderPrelude.Vertex + """
        layout(location = 0) in vec2 aPosition;
        void main() { gl_Position = vec4(aPosition, 0.0, 1.0); }
        """, ShaderPrelude.Fragment + "uniform vec4 uColor; out vec4 fragColor; void main() { fragColor = uColor; }");

    /// <summary>One cell's quad at the bottom-left corner of the viewport (normalised device coordinates).</summary>
    private static Geometry CellQuad() => Geometry.Create<Vector2>(Position,
        [new(-1, -1), new(-1 + CellNdc, -1), new(-1 + CellNdc, -1 + CellNdc), new(-1, -1 + CellNdc)], [0u, 1u, 2u, 0u, 2u, 3u]);

    /// <summary>The colour of the copy in column <paramref name="x"/> and row <paramref name="y"/> (row 0 at the bottom).</summary>
    private static Color CellColor(int x, int y) => new((byte)(x * 25 + 5), (byte)(y * 25 + 5), (byte)((x + y) * 10 + 20), 255);

    private static Instance[] Grid()
    {
        var instances = new Instance[Cells * Cells];
        for (int y = 0; y < Cells; y++)
            for (int x = 0; x < Cells; x++)
            {
                var c = CellColor(x, y);
                instances[y * Cells + x] = new Instance
                {
                    Offset = new Vector2(x * CellNdc, y * CellNdc),
                    Color = new Vector4(c.R, c.G, c.B, c.A) / 255f,
                };
            }
        return instances;
    }

    private static void Near(Color expected, Color actual, string where)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2 && Math.Abs(expected.A - actual.A) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}{where}.");
    }

    /// <summary>The pixel at the centre of a cell; row 0 of cells is the bottom of the picture.</summary>
    private static Color CellCentre(Color[] pixels, int x, int y) =>
        pixels[((Cells - 1 - y) * CellPixels + CellPixels / 2) * Size + x * CellPixels + CellPixels / 2];

    [Fact] public void A_hundred_copies_land_at_their_offsets_in_their_colours_in_one_draw_call() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size);
        using var quad = CellQuad();
        using var shader = InstancedShader();
        using var instances = InstanceBuffer.Create(PerInstance, 16);
        instances.Update<Instance>(Grid());   // grows past the capacity
        Assert.Equal(100, instances.Count);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        int before = f.DrawCalls;
        f.Draw(quad, shader, new RenderState(BlendMode.None), instances);
        Assert.Equal(before + 1, f.DrawCalls);

        var px = target.ReadPixels();
        for (int y = 0; y < Cells; y++)
            for (int x = 0; x < Cells; x++)
                Near(CellColor(x, y), CellCentre(px, x, y), $" (cell {x},{y})");
    });

    [Fact] public void Plain_and_instanced_draws_of_one_geometry_do_not_share_their_attribute_setup() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size);
        using var quad = CellQuad();
        using var instanced = InstancedShader();
        using var plain = PlainShader();
        using var instances = InstanceBuffer.Create(PerInstance);
        instances.Update<Instance>(Grid());
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        plain.Set("uColor", Color.White);

        // Drawn plainly first, then instanced: the copies still read their own attributes.
        f.Clear(Color.Black);
        f.Draw(quad, plain, new RenderState(BlendMode.None));
        f.Draw(quad, instanced, new RenderState(BlendMode.None), instances);
        var px = target.ReadPixels();
        Near(CellColor(0, 0), CellCentre(px, 0, 0), " (first copy, after a plain draw)");
        Near(CellColor(9, 9), CellCentre(px, 9, 9), " (last copy, after a plain draw)");

        // The same geometry drawn plainly after the instanced draw: one copy, at its own place.
        f.Clear(Color.Black);
        f.Draw(quad, plain, new RenderState(BlendMode.None));
        px = target.ReadPixels();
        Near(Color.White, CellCentre(px, 0, 0), " (the one plain copy)");
        Near(Color.Black, CellCentre(px, 1, 0), " (where the second instance was)");
        Near(Color.Black, CellCentre(px, 9, 9), " (where the last instance was)");

        // The instanced shader's locations fed per vertex: colours vary across the quad, so no divisor is left on them.
        using var perVertex = Geometry.Create<PlainVertex>(AllPerVertex, [
            new() { Position = new(-1, -1), Color = new(1, 0, 0, 1) }, new() { Position = new(1, -1), Color = new(0, 1, 0, 1) },
            new() { Position = new(1, 1), Color = new(0, 1, 0, 1) }, new() { Position = new(-1, 1), Color = new(1, 0, 0, 1) },
        ], [0u, 1u, 2u, 0u, 2u, 3u]);
        f.Clear(Color.Black);
        f.Draw(perVertex, instanced, new RenderState(BlendMode.None));
        px = target.ReadPixels();
        var left = px[(Size / 2) * Size + 1];
        var right = px[(Size / 2) * Size + Size - 2];
        Assert.True(left.R > 240 && left.G < 15, $"Expected red on the left but read {left}.");
        Assert.True(right.G > 240 && right.R < 15, $"Expected green on the right but read {right}.");
    });

    [Fact] public void Zero_instances_draw_nothing() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size);
        using var quad = CellQuad();
        using var shader = InstancedShader();
        using var instances = InstanceBuffer.Create(PerInstance);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Blue);
        int before = f.DrawCalls;
        f.Draw(quad, shader, new RenderState(BlendMode.None), instances);
        instances.Update<Instance>(Grid());
        instances.Update<Instance>([]);
        f.Draw(quad, shader, new RenderState(BlendMode.None), instances);
        Assert.Equal(before, f.DrawCalls);
        Assert.All(target.ReadPixels(), p => Near(Color.Blue, p, ""));
    });

    [Fact] public void Freeing_an_instance_buffer_and_making_another_draws_from_the_new_one() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size);
        using var quad = CellQuad();
        using var shader = InstancedShader();
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        var first = InstanceBuffer.Create(PerInstance);
        first.Update<Instance>(Grid());
        f.Draw(quad, shader, new RenderState(BlendMode.None), first);
        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => f.Draw(quad, shader, new RenderState(BlendMode.None), first));

        using var second = InstanceBuffer.Create(PerInstance);
        second.Update<Instance>([new Instance { Offset = new(CellNdc * 5, CellNdc * 5), Color = new(0, 0, 1, 1) }]);
        f.Clear(Color.Black);
        f.Draw(quad, shader, new RenderState(BlendMode.None), second);
        var px = target.ReadPixels();
        Near(Color.Blue, CellCentre(px, 5, 5), " (the new buffer's one copy)");
        Near(Color.Black, CellCentre(px, 0, 0), " (where the freed buffer's first copy was)");
    });
}
