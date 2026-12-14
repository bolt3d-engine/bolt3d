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

        protected internal override bool ClearFields() { name = null!; other = null; values = null!; return true; }
        protected internal override object?[] FieldValues() => [id, name, other, values];
    }

    /// <summary>A class that clears and lists its own fields, as printed code does.</summary>
    sealed class Hand : BlitzObject
    {
        public int n = 3; public string s = "x"; public Hand? next;
        protected internal override bool ClearFields() { s = null!; next = null; return true; }
        protected internal override object?[] FieldValues() => [n, s, next];
    }

    [Fact] public void Delete_uses_the_class_own_clearing()
    {
        var list = NewList();
        var a = BlitzObjects.New(list, new Hand());
        a.next = BlitzObjects.New(list, new Hand());
        BlitzObjects.Delete(a);
        Assert.Null(a.next);
        Assert.Null(a.s);
    }

    [Fact] public void Str_of_an_object_uses_the_class_own_values() =>
        Assert.Equal("[3,\"x\",[NULL]]", BlitzObjects.ToText(BlitzObjects.New(NewList(), new Hand())));

    /// <summary>A class that overrides neither, as no printed or emitted class is.</summary>
    sealed class Bare : BlitzObject { public int n = 3; public string s = "x"; }

    [Fact] public void Without_overrides_or_hooks_an_object_has_no_fields_to_show_or_clear()
    {
        var (clear, values) = (BlitzObjects.ClearerFor, BlitzObjects.ValuesByShape);
        BlitzObjects.ClearerFor = null;
        BlitzObjects.ValuesByShape = null;
        try
        {
            var bare = BlitzObjects.New(NewList(), new Bare());
            Assert.Equal("[]", BlitzObjects.ToText(bare));
            BlitzObjects.Delete(bare);
            Assert.Equal("x", bare.s);
        }
        finally { (BlitzObjects.ClearerFor, BlitzObjects.ValuesByShape) = (clear, values); }
    }

    [Fact] public void A_list_asks_how_to_clear_once_and_clears_every_deleted_object()
    {
        var (clear, values) = (BlitzObjects.ClearerFor, BlitzObjects.ValuesByShape);
        var asked = 0;
        BlitzObjects.ClearerFor = type => { asked++; return type == typeof(Bare) ? o => ((Bare)o).s = null! : null; };
        try
        {
            var bares = NewList();
            var b1 = BlitzObjects.New(bares, new Bare());
            var b2 = BlitzObjects.New(bares, new Bare());
            BlitzObjects.Delete(b1);
            BlitzObjects.Delete(b2);
            Assert.Null(b1.s);
            Assert.Null(b2.s);
            Assert.Equal(1, asked);

            var hands = NewList();
            var h1 = BlitzObjects.New(hands, new Hand());
            var h2 = BlitzObjects.New(hands, new Hand());
            BlitzObjects.Delete(h1);
            BlitzObjects.Delete(h2);
            Assert.Null(h1.s);
            Assert.Null(h2.s);
            Assert.Equal(1, asked); // a class with its own clearing never needs the hook
        }
        finally { (BlitzObjects.ClearerFor, BlitzObjects.ValuesByShape) = (clear, values); }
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
    [DebugOnlyTheory]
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

    /// <summary>The review's pattern for the fallback walk: held objects deleted from back to front all hint at the live
    /// object after them; that object is deleted, collected and its node reused, so every hint is stale. The first walk
    /// re-points the places it passes, so the walks from all of them cost about one step each.</summary>
    [DebugOnlyTheory]
    [InlineData(1_000)]
    [InlineData(20_000)]
    public void A_fallback_walk_repoints_the_places_it_passes(int held)
    {
        var list = NewList();
        Make(list, -1);
        var hold = new List<Item>();
        for (var i = 0; i < held; i++) hold.Add(Make(list, i));
        MakeAndForgetLast(list);
        for (var i = held - 1; i >= 0; i--) BlitzObjects.Delete(hold[i]);
        DeleteLast(list);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        for (var i = 0; i < held; i++) Make(list, 100_000 + i); // the sweep drops the last one's place; New reuses its node
        BlitzObjects.Steps = 0;
        foreach (var p in hold) Assert.Equal(-1, BlitzObjects.Before(p)!.id);
        foreach (var p in hold) Assert.Equal(100_000, BlitzObjects.After(p)!.id);
        var perOperation = BlitzObjects.Steps / (2.0 * held);
        Assert.True(perOperation < 8, $"{perOperation:F1} steps per operation with {held} places in a run");
        BlitzObjects.Check(list, hold);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void MakeAndForgetLast(BlitzObjectList list) => Make(list, -2);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void DeleteLast(BlitzObjectList list) => BlitzObjects.Delete(BlitzObjects.Last<Item>(list));

    [Fact]
    public void Null_is_the_blitz_error_before_anything_is_read()
    {
        Assert.Equal(BlitzObjects.NoObject, Assert.Throws<BlitzRuntimeException>(() => BlitzObjects.After<Item>(null)).Message);
        Assert.Equal(BlitzObjects.NoObject, Assert.Throws<BlitzRuntimeException>(() => BlitzObjects.Before<Item>(null)).Message);
        Assert.Equal(BlitzObjects.NoObject, Assert.Throws<BlitzRuntimeException>(() => BlitzObjects.EachNext<Item>(null)).Message);
        Assert.Equal(BlitzObjects.NoObject, Assert.Throws<BlitzRuntimeException>(() => BlitzObjects.Live<Item>(null)).Message);
        var list = NewList();
        var a = Make(list, 1);
        Assert.Throws<BlitzRuntimeException>(() => BlitzObjects.Insert(null, a, before: true));
        Assert.Throws<BlitzRuntimeException>(() => BlitzObjects.Insert(a, null, before: false));
        BlitzObjects.Delete(null);
        Assert.Equal(0, BlitzObjects.Handle(null));
        Assert.True(BlitzObjects.Same(null, null));
    }

    /// <summary>Inserting again and again into one gap (at the front, in the middle, at the end) exhausts the labels there
    /// and forces relabelling many times; the order stays right.</summary>
    [Theory]
    [InlineData("front")]
    [InlineData("middle")]
    [InlineData("end")]
    public void Repeated_inserts_into_one_gap_relabel_and_keep_the_order(string where)
    {
        var list = NewList();
        var a = Make(list, 1);
        var b = Make(list, 2);
        var expected = new List<int> { 1, 2 };
        for (var i = 0; i < 400; i++)
        {
            var x = Make(list, 10 + i);
            switch (where)
            {
                case "front":
                    BlitzObjects.Insert(x, BlitzObjects.First<Item>(list), before: true);
                    expected.Insert(0, x.id);
                    break;
                case "middle":
                    BlitzObjects.Insert(x, a, before: false);
                    expected.Insert(1, x.id);
                    break;
                default:
                    BlitzObjects.Insert(x, b, before: true);
                    expected.Insert(expected.Count - 1, x.id);
                    break;
            }
            BlitzObjects.Check(list);
            if (i % 50 == 0) Assert.Equal(expected, Order(list));
        }
        Assert.Equal(expected, Order(list));
    }
}

/// <summary>A theory that runs only in Debug builds (it reads <see cref="BlitzObjects.Steps"/>, counted in Debug only).</summary>
public sealed class DebugOnlyTheoryAttribute : TheoryAttribute
{
    public DebugOnlyTheoryAttribute()
    {
#if !DEBUG
        Skip = "counts walk steps, which only Debug builds count";
#endif
    }
}
