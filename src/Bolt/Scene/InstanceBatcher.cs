using System.Numerics;

namespace Bolt.Scene;

/// <summary>
/// Finds, in one camera pass of a render list, the draw items the renderer draws together: the opaque surfaces of
/// the members of one <see cref="InstanceGroup"/>, one batch per group and surface, each drawn with one instanced
/// draw call (<see cref="Frame.DrawMeshInstanced"/>) in the place of its first item. The render list itself is
/// untouched: it keeps one item per member, so culling, auto fade, the drawing order and the transparent sort are
/// what they are for any model.
/// </summary>
/// <remarks>
/// <para><b>What is drawn together.</b> An item joins a batch when its entity is in an instance group, it is a
/// model's surface drawn the ordinary way (<see cref="SurfaceDrawSource"/>), it is opaque
/// (<see cref="DrawItem.Transparent"/> false) and it tests and writes depth (<see cref="DepthMode.TestAndWrite"/>:
/// not an entity with a drawing order), and its alpha is the alpha of the batch's first item. Everything else that
/// decides how a surface is drawn (the surface's brush and the entity brush) is the same for all members by
/// construction; the alpha is each member's own after render tweening and auto fade, and members whose alpha differs
/// from the first one's are drawn by themselves (a faded member is below 1, so blended and not here at all). A batch
/// of one is drawn by itself too, without instancing.</para>
/// <para><b>Why the place of the first item is right.</b> All batched items lie in the pass's run of unordered opaque
/// items, which are drawn with depth test and depth write and no blending: each pixel ends up with the nearest
/// surface whatever the order within that run. Drawing a member earlier than its own place can change a pixel only
/// where two opaque surfaces have exactly the same depth, which is a tie the order of creation decided before.</para>
/// <para><b>Garbage.</b> The batches, their matrix arrays and the lookup are kept from pass to pass and only grow;
/// <see cref="End"/> drops the references to groups and surfaces.</para>
/// </remarks>
internal sealed class InstanceBatcher
{
    sealed class Batch
    {
        public Matrix4x4[] Worlds = new Matrix4x4[16];
        public int Count;
        public int First;      // the index of its first item in the pass
        public float Alpha;    // the alpha of that item; items with another alpha stay out
    }

    readonly Dictionary<(InstanceGroup Group, Surface Surface), int> _lookup = [];
    readonly List<Batch> _batches = [];   // the first _used are this pass's
    int _used;
    int[] _batchOf = [];                  // per item of the pass: its batch, or -1
    InstanceBuffer? _buffer;

    /// <summary>Sorts the items of a pass into batches. False when no two items are drawn together (the pass is then
    /// drawn item by item and the other members need not be asked); <see cref="End"/> is called either way.</summary>
    public bool Begin(IReadOnlyList<DrawItem> items)
    {
        _used = 0;
        _lookup.Clear();
        var count = items.Count;
        if (_batchOf.Length < count) _batchOf = new int[Math.Max(count, _batchOf.Length * 2)];
        var together = false;
        for (var i = 0; i < count; i++)
        {
            var item = items[i];
            _batchOf[i] = -1;
            if (item.Transparent || item.Depth != DepthMode.TestAndWrite || !ReferenceEquals(item.Source, SurfaceDrawSource.Instance)
                || item.Entity is not Model { Group: { } group })
                continue;
            var key = (group, item.Surface);
            Batch batch;
            if (_lookup.TryGetValue(key, out var index))
            {
                batch = _batches[index];
                if (item.Alpha != batch.Alpha) continue;
                together = true;
            }
            else
            {
                index = _used++;
                if (_batches.Count < _used) _batches.Add(new Batch());
                batch = _batches[index];
                (batch.Count, batch.First, batch.Alpha) = (0, i, item.Alpha);
                _lookup.Add(key, index);
            }
            if (batch.Count == batch.Worlds.Length) Array.Resize(ref batch.Worlds, batch.Count * 2);
            batch.Worlds[batch.Count++] = item.Transform;
            _batchOf[i] = index;
        }
        return together;
    }

    /// <summary>How many copies the draw of item <paramref name="index"/> makes: 1 for an item drawn by itself, the
    /// size of its batch for the first item of a batch, 0 for the batch's other items (drawn with the first).</summary>
    public int CopiesAt(int index)
    {
        var b = _batchOf[index];
        if (b < 0) return 1;
        var batch = _batches[b];
        return batch.Count == 1 ? 1 : batch.First == index ? batch.Count : 0;
    }

    /// <summary>The world matrices (render transforms, row vectors) of the batch whose first item is
    /// <paramref name="index"/>, in drawing order.</summary>
    public ReadOnlySpan<Matrix4x4> WorldsAt(int index)
    {
        var batch = _batches[_batchOf[index]];
        return batch.Worlds.AsSpan(0, batch.Count);
    }

    /// <summary>The instance buffer holding <see cref="WorldsAt"/> of <paramref name="index"/>: one buffer, filled
    /// again for each batch just before its draw (the device gives it new storage each time, so no draw waits for
    /// another), made on first use and growing to the largest batch.</summary>
    public InstanceBuffer Upload(int index)
    {
        if (_buffer is not { IsDisposed: false }) _buffer = InstanceBuffer.Create(Mesh.InstanceLayout);
        _buffer.Update(WorldsAt(index));
        return _buffer;
    }

    /// <summary>Ends the pass: the batcher holds no group or surface afterwards.</summary>
    public void End()
    {
        _lookup.Clear();
        _used = 0;
    }

    /// <summary>Frees the instance buffer (made again by the next batch drawn).</summary>
    public void Release()
    {
        _buffer?.Dispose();
        _buffer = null;
    }
}
