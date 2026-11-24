namespace Bolt.Blitz.Tests.Runtime;

/// <summary>The object list of <see cref="BlitzObjects"/> at run-time level: its invariants after long random sequences,
/// its agreement with Blitz3D's own list when every deleted object is still held (Blitz3D then keeps them all in the list),
/// and what a stale reference keeps alive.</summary>
[Collection(Conformance.BlitzProgramsCollection.Name)] // SelfCheck and Steps are process-wide
public class BlitzObjectListTests
{
    sealed class Item : BlitzObject
    {
        public int id;
        public string name = "";
        public Item? other;
        public int[] values = new int[2];
    }

    static BlitzObjectList NewList() => new(new BlitzObjectHandles());

    static Item Make(BlitzObjectList list, int id) => BlitzObjects.New(list, new Item { id = id });

    static List<int> Order(BlitzObjectList list)
    {
        var ids = new List<int>();
        for (var o = BlitzObjects.First<Item>(list); o is not null; o = BlitzObjects.After(o)) ids.Add(o.id);
        return ids;
    }

    /// <summary>Blitz3D's list (basic.cpp) when every deleted object stays referenced: deleted objects stay in the ring
    /// where they were, and walks skip them.</summary>
    sealed class Reference
    {
        readonly List<Item> ring = [];
        readonly HashSet<Item> dead = [];

        public void New(Item x) => ring.Add(x);
        public void Delete(Item x) => dead.Add(x);
        public void DeleteEach() { foreach (var x in ring) dead.Add(x); }

        public void Insert(Item a, Item b, bool before)
        {
            if (a == b || !ring.Contains(a) || !ring.Contains(b)) return;
            ring.Remove(a);
            var i = ring.IndexOf(b);
            ring.Insert(before ? i : i + 1, a);
        }

        public Item? Next(Item o)
        {
            for (var j = ring.IndexOf(o) + 1; j < ring.Count; j++) if (!dead.Contains(ring[j])) return ring[j];
            return null;
        }

        public Item? Prev(Item o)
        {
            for (var j = ring.IndexOf(o) - 1; j >= 0; j--) if (!dead.Contains(ring[j])) return ring[j];
            return null;
        }

        public List<int> Order() => ring.Where(x => !dead.Contains(x)).Select(x => x.id).ToList();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Random_sequences_keep_the_invariants_and_agree_with_blitz3ds_list(int seed)
    {
        var random = new Random(seed);
        var list = NewList();
        var reference = new Reference();
        var all = new List<Item>();
        var nextId = 1;
        for (var step = 0; step < 4000; step++)
        {
            var live = all.Where(x => !x.Deleted).ToList();
            var kind = random.Next(10);
            if (kind < 3 || all.Count == 0)
            {
                var x = Make(list, nextId++);
                all.Add(x);
                reference.New(x);
            }
            else if (kind < 5)
            {
                var x = all[random.Next(all.Count)];
                BlitzObjects.Delete(x);
                reference.Delete(x);
            }
            else if (kind == 5 && random.Next(20) == 0)
            {
                BlitzObjects.DeleteEach(list);
                reference.DeleteEach();
            }
            else if (kind < 8)
            {
                // Any object (a deleted one too) moves next to any other.
                var a = all[random.Next(all.Count)];
                var b = all[random.Next(all.Count)];
                var before = random.Next(2) == 0;
                BlitzObjects.Insert(a, b, before);
                reference.Insert(a, b, before);
            }
            BlitzObjects.Check(list, all);
            Assert.Equal(reference.Order(), Order(list));
            var probe = all[random.Next(all.Count)];
            Assert.Same(reference.Next(probe), BlitzObjects.After(probe));
            Assert.Same(reference.Prev(probe), BlitzObjects.Before(probe));
            Assert.Same(reference.Next(probe), BlitzObjects.EachNext(probe));
            if (all.Count > 60) all.RemoveAll(x => x.Deleted && random.Next(2) == 0 && x != probe);
            if (step % 500 == 0) GC.Collect(); // deleted objects no longer held leave the ring as walks pass them
        }
    }

    [Fact]
    public void Insert_next_to_a_deleted_object_keeps_a_ring_without_loops()
    {
        // The review's repro: three objects, the first deleted, the second inserted before it.
        var list = NewList();
        var one = Make(list, 1);
        Make(list, 2);
        Make(list, 3);
        BlitzObjects.Delete(one);
        var two = BlitzObjects.First<Item>(list)!;
        BlitzObjects.Insert(two, one, before: true);
        BlitzObjects.Check(list, [one]);
        Assert.Equal([2, 3], Order(list));
        Assert.Equal(3, BlitzObjects.After(one)!.id);
        BlitzObjects.Insert(two, one, before: false);
        BlitzObjects.Check(list, [one]);
        Assert.Equal([2, 3], Order(list));
        Assert.Equal(2, BlitzObjects.After(one)!.id);
    }

    [Fact]
    public void A_deleted_object_releases_its_fields()
    {
        var list = NewList();
        var a = Make(list, 1);
        a.name = "x";
        a.other = Make(list, 2);
        BlitzObjects.Delete(a);
        Assert.Null(a.other);
        Assert.Null(a.values);
    }

    /// <summary>One stale reference to a deleted object, then 100,000 rounds of a create/delete pattern: the deleted
    /// objects nothing holds are collected, and the ring keeps only a bounded number of places.</summary>
    [Theory]
    [InlineData("append and delete the new one")]
    [InlineData("append and delete the oldest")]
    [InlineData("insert before the current and delete it")]
    [InlineData("insert next to the stale one and delete")]
    public void A_stale_reference_keeps_almost_nothing_alive(string pattern)
    {
        var list = NewList();
        var stale = Make(list, 0);
        var current = Make(list, 1);
        BlitzObjects.Delete(stale);
        var weak = new List<WeakReference>();
        for (var i = 2; i < 100_002; i++)
        {
            Item dying;
            switch (pattern)
            {
                case "append and delete the new one":
                    dying = Make(list, i);
                    break;
                case "append and delete the oldest":
                    Make(list, i);
                    dying = BlitzObjects.First<Item>(list)!;
                    break;
                case "insert before the current and delete it":
                    var fresh = Make(list, i);
                    BlitzObjects.Insert(fresh, current, before: true);
                    dying = current;
                    current = fresh;
                    break;
                default:
                    var made = Make(list, i);
                    BlitzObjects.Insert(made, stale, before: (i & 1) == 0);
                    dying = made;
                    break;
            }
            BlitzObjects.Delete(dying);
            if (i % 1000 == 0) weak.Add(new WeakReference(dying));
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.True(weak.Count(w => w.IsAlive) <= 1, $"{weak.Count(w => w.IsAlive)} deleted objects kept alive");
        BlitzObjects.Check(list, [stale]);
        Assert.True(list.LiveCount <= 2);
        // The incremental sweep looks at two places per change: as many News as places drop every abandoned one.
        for (var n = list.PlaceCount; n > 0; n--) Make(list, -1);
        Assert.True(list.PlaceCount <= 4, $"{list.PlaceCount} places still in use"); // the stale one, and locals a Debug build keeps
        BlitzObjects.Check(list, [stale]);
        Assert.Same(BlitzObjects.After(stale), BlitzObjects.After(stale)); // still walks
        GC.KeepAlive(stale);
    }

    sealed class Light : BlitzObject
    {
        public int id;
    }

    [Fact]
    public void Nodes_of_collected_objects_are_reused_so_churn_allocates_only_the_objects()
    {
        var list = NewList();
        for (var i = 0; i < 1000; i++) BlitzObjects.New(list, new Light { id = i });
        void Cycle(int i)
        {
            BlitzObjects.New(list, new Light { id = i });
            BlitzObjects.Delete(BlitzObjects.First<Light>(list));
        }
        // Warm up: nodes and weak references are made until a GC lets the sweep hand nodes back; after that the pool
        // covers the places made between two collections.
        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i < 200_000; i++) Cycle(i);
            GC.Collect();
        }
        var before = GC.GetAllocatedBytesForCurrentThread();
        const int cycles = 200_000;
        for (var i = 0; i < cycles; i++) Cycle(i);
        var perCycle = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)cycles;
        // A Light is 48 bytes (its base included); a node (about 130 bytes) or a weak reference (24) per cycle would show.
        Assert.True(perCycle < 64, $"{perCycle:F1} bytes allocated per New and Delete");
        BlitzObjects.Check(list);
    }

    /// <summary>The walk steps a list operation takes (Debug builds count them) stay the same whatever the number of
    /// deleted objects still held: For Each deleting its current object, FIFO churn, and inserting next to a deleted
    /// object.</summary>
    [Theory]
    [InlineData(1_000)]
    [InlineData(50_000)]
    public void Steps_per_operation_do_not_grow_with_deleted_objects_held(int held)
    {
        var list = NewList();
        var hold = new List<Item>();
        // Many deleted objects that stay reachable (their places cannot go), all in one run at the start.
        for (var i = 0; i < held; i++)
        {
            var x = Make(list, -i);
            hold.Add(x);
            BlitzObjects.Delete(x);
        }
        for (var i = 0; i < 1000; i++) Make(list, i);
        var stale = hold[held / 2];

        BlitzObjects.Steps = 0;
        // For Each deleting every current object and creating a replacement.
        for (var e = BlitzObjects.First<Item>(list); e is not null;)
        {
            if (e.id >= 1000) break;
            BlitzObjects.Delete(e);
            Make(list, e.id + 1000);
            e = BlitzObjects.EachNext(e);
        }
        // FIFO churn, and inserting next to a held deleted object.
        for (var i = 0; i < 1000; i++)
        {
            Make(list, i);
            BlitzObjects.Delete(BlitzObjects.First<Item>(list));
            var made = Make(list, i);
            BlitzObjects.Insert(made, stale, before: (i & 1) == 0);
            BlitzObjects.Delete(made);
        }
        var perOperation = BlitzObjects.Steps / 6000.0;
        Assert.True(perOperation < 8, $"{perOperation:F1} steps per operation with {held} deleted objects held");
        BlitzObjects.Check(list, hold);
        GC.KeepAlive(hold);
    }
}
