using System.Buffers.Binary;
using System.Text;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// Writes Blitz3D <c>.b3d</c> files as loader_b3d.cpp reads them (test only): chunks of a four-character tag in file
/// order and a little-endian 32-bit size of what follows, nested with <see cref="Begin"/> and <see cref="End"/>;
/// little-endian ints and floats; strings ending in a zero byte.
/// </summary>
public sealed class B3dWriter
{
    readonly List<byte> _bytes = [];
    readonly Stack<int> _open = new();

    /// <summary>Starts a chunk: its tag and a size filled in by <see cref="End"/>.</summary>
    public B3dWriter Begin(string tag)
    {
        if (tag.Length != 4) throw new ArgumentException("a chunk tag has four characters", nameof(tag));
        _bytes.AddRange(Encoding.ASCII.GetBytes(tag));
        _open.Push(_bytes.Count);
        Int(0);
        return this;
    }

    /// <summary>Ends the innermost chunk; <paramref name="sizeOverride"/> writes another size than its contents'
    /// (for broken files).</summary>
    public B3dWriter End(int? sizeOverride = null)
    {
        var at = _open.Pop();
        var size = sizeOverride ?? _bytes.Count - at - 4;
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, size);
        for (var i = 0; i < 4; i++) _bytes[at + i] = b[i];
        return this;
    }

    public B3dWriter Int(params int[] values)
    {
        Span<byte> b = stackalloc byte[4];
        foreach (var v in values)
        {
            BinaryPrimitives.WriteInt32LittleEndian(b, v);
            _bytes.AddRange(b.ToArray());
        }
        return this;
    }

    public B3dWriter Float(params float[] values)
    {
        Span<byte> b = stackalloc byte[4];
        foreach (var v in values)
        {
            BinaryPrimitives.WriteSingleLittleEndian(b, v);
            _bytes.AddRange(b.ToArray());
        }
        return this;
    }

    public B3dWriter Str(string s)
    {
        _bytes.AddRange(Encoding.Latin1.GetBytes(s));
        _bytes.Add(0);
        return this;
    }

    public B3dWriter Raw(params byte[] bytes)
    {
        _bytes.AddRange(bytes);
        return this;
    }

    public byte[] ToArray()
    {
        if (_open.Count != 0) throw new InvalidOperationException("a chunk is still open");
        return [.. _bytes];
    }

    // ---------------------------------------------------------------- chunk helpers

    /// <summary>The file chunk with version 1 (<see cref="End"/> closes it).</summary>
    public B3dWriter File(int version = 1) => Begin("BB3D").Int(version);

    /// <summary>A NODE header: name, position, scale, rotation as w, x, y, z (close with <see cref="End"/>).</summary>
    public B3dWriter Node(string name, (float x, float y, float z) pos, (float x, float y, float z) scale,
        (float w, float x, float y, float z) rot) =>
        Begin("NODE").Str(name).Float(pos.x, pos.y, pos.z, scale.x, scale.y, scale.z, rot.w, rot.x, rot.y, rot.z);

    public B3dWriter Node(string name, (float x, float y, float z) pos) => Node(name, pos, (1, 1, 1), (1, 0, 0, 0));

    /// <summary>A TEXS entry.</summary>
    public B3dWriter Texture(string file, int flags, int blend, (float u, float v) pos, (float u, float v) scale, float rotation) =>
        Str(file).Int(flags, blend).Float(pos.u, pos.v, scale.u, scale.v, rotation);

    /// <summary>A BRUS entry (the texture count is the chunk's).</summary>
    public B3dWriter Brush(string name, (float r, float g, float b, float a) colour, float shininess, int blend, int fx, params int[] textures) =>
        Str(name).Float(colour.r, colour.g, colour.b, colour.a, shininess).Int(blend, fx).Int(textures);

    public B3dWriter Anim(int frames, float fps = 30) => Begin("ANIM").Int(0, frames).Float(fps).End();

    /// <summary>A BONE chunk of (vertex, weight) pairs.</summary>
    public B3dWriter Bone(params (int vertex, float weight)[] weights)
    {
        Begin("BONE");
        foreach (var (v, w) in weights) Int(v).Float(w);
        return End();
    }

    /// <summary>A KEYS chunk of position keys.</summary>
    public B3dWriter PositionKeys(params (int frame, float x, float y, float z)[] keys)
    {
        Begin("KEYS").Int(1);
        foreach (var k in keys) Int(k.frame).Float(k.x, k.y, k.z);
        return End();
    }

    /// <summary>A KEYS chunk of rotation keys (w, x, y, z).</summary>
    public B3dWriter RotationKeys(params (int frame, float w, float x, float y, float z)[] keys)
    {
        Begin("KEYS").Int(4);
        foreach (var k in keys) Int(k.frame).Float(k.w, k.x, k.y, k.z);
        return End();
    }

    /// <summary>A TRIS chunk.</summary>
    public B3dWriter Tris(int brush, params (int a, int b, int c)[] tris)
    {
        Begin("TRIS").Int(brush);
        foreach (var (a, b, c) in tris) Int(a, b, c);
        return End();
    }
}
