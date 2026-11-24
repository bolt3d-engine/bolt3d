using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Bolt.Blitz;

/// <summary>The base of every Blitz object. Each Blitz Type is a class emitted per program deriving from this one, with one
/// real field per Blitz field (ProgramStorage). Public only because emitted classes must be able to derive from it; its
/// state is internal (see <see cref="BlitzObjects"/> for the list model).</summary>
public abstract class BlitzObject
{
    /// <summary>The object's node in its list's table: it holds the object while it is live, and is its place once
    /// deleted.</summary>
    internal int Node;

    internal BlitzObjectList List = null!;

    /// <summary>Deleted (basic.cpp: fields == 0): it equals Null, and its fields do not exist.</summary>
    internal bool Deleted;

    /// <summary>The object's handle (<see cref="BlitzObjects.Handle"/>), 0 until asked for.</summary>
    internal int HandleNumber;

    /// <summary>The object's stand-in for an address (<see cref="BlitzObjects.Address"/>), 0 until asked for.</summary>
    internal int AddressNumber;

    protected BlitzObject() { }
}

enum NodeKind : byte { Free, Object, Place, Head }

/// <summary>One node of a list's order, kept in the list's node table (no GC object per node).</summary>
struct BlitzNode
{
    /// <summary>Neighbours in the order of all nodes; in the free list, Next links the free nodes.</summary>
    internal int Next, Prev;

    /// <summary>Neighbours among the live objects only (and the head).</summary>
    internal int NextLive, PrevLive;

    /// <summary>The position in the order: increasing from the head on (order-maintenance labels).</summary>
    internal long Label;

    /// <summary>A place's hints: the live nodes last known after and before it, with their generations then.</summary>
    internal int NextHint, PrevHint, NextHintGeneration, PrevHintGeneration;

    /// <summary>Counts the node's reuses, so that a hint to a reused node is seen to be stale. It wraps after 2^32 reuses
    /// of one node; a hint older than that would be taken as current, and is still only a hint checked by labels.</summary>
    internal int Generation;

    /// <summary>A place's last look by the sweep (or its making), as a count of GCs: until another GC its object cannot
    /// have gone.</summary>
    internal int Checked;

    /// <summary>Neighbours in the ring of all places in use (what the incremental sweep visits).</summary>
    internal int AllNext, AllPrev;

    /// <summary>A place's deleted object, weakly (made at the node's first Delete and reused; freed with the list).</summary>
    internal GCHandle Dead;

    internal NodeKind Kind;
}

/// <summary>The list of one Blitz Type's objects in one run (basic.cpp BBObjType's used list): its nodes in a table, node 0
/// the head. It shares the run's handles with the other types' lists.</summary>
sealed class BlitzObjectList
{
    internal const int Head = 0;

    internal readonly BlitzObjectHandles Run;
    internal BlitzNode[] Nodes = new BlitzNode[16];

    /// <summary>The live object of each object node (null for places, free nodes and the head).</summary>
    internal BlitzObject?[] Owners = new BlitzObject?[16];

    internal int LiveCount, PlaceCount;

    /// <summary>The next node never used, and the first free node (-1: none).</summary>
    internal int Used = 1, Free = -1;

    /// <summary>The sweep's cursor in the ring of places in use (-1: no places).</summary>
    internal int Sweep = -1;

    /// <summary>What clears a deleted object's reference fields (all objects of a list are of one class), once known.</summary>
    internal Action<BlitzObject>? Clear;
    internal bool ClearKnown;

    public BlitzObjectList(BlitzObjectHandles run)
    {
        Run = run;
        ref var head = ref Nodes[Head];
        head.Kind = NodeKind.Head;
        head.Next = head.Prev = head.NextLive = head.PrevLive = Head;
    }

    /// <summary>Frees the weak handles of the list's nodes once the run's list is garbage. Nothing can use them then: the
    /// objects of a finished run are out of Blitz code's reach.</summary>
    ~BlitzObjectList()
    {
        for (var i = 0; i < Used; i++)
            if (Nodes[i].Dead.IsAllocated) Nodes[i].Dead.Free();
    }
}

/// <summary>What one run's objects share: the handles (basic.cpp object_map / handle_map), numbered from 1 in the order
/// Handle is first asked for an object and never reused in a run, kept apart from file and bank handles as in Blitz3D
/// (there those are pointers); and the numbers that stand for objects' addresses.</summary>
sealed class BlitzObjectHandles
{
    internal readonly Dictionary<int, BlitzObject> Objects = [];
    internal int LastHandle, LastAddress;
}

/// <summary>What compiled code calls for Blitz objects (basic.cpp _bbObjNew .. _bbObjFromHandle).
///
/// Blitz3D counts references: a deleted object (fields == 0) stays where it is in its type's list while any variable
/// holds it, so For Each goes on from a deleted current object, After and Before of a deleted object find its live
/// neighbours, Insert can move it or place another object next to it (also between two deleted objects), and an object
/// created after deleting the last one inside For Each is still visited. Bolt keeps the same order: each object has a
/// node in its list, and when the object is deleted the node stays where it is as the object's place, holding the object
/// only through a weak handle. While anything (a Blitz variable) can reach the deleted object, its place is where Blitz3D's
/// reference-counted object would be; once nothing can, the GC collects the object, the place is unobservable, and an
/// incremental sweep (two places per New or Delete) frees the node for the next New. Nodes are structs in one table per
/// list, so places cost the GC nothing but their weak handle, and nothing in the table holds a deleted object: a stale
/// variable keeps alive only its own object. Memory reuse (Blitz3D's free list) is not modelled.
///
/// Two rings: the order of all nodes, and the live nodes alone, so walks from a live object never pass places. Every node
/// has a label increasing along the order (order maintenance: a new node takes the middle of its neighbours' labels; when
/// there is no room, the smallest enclosing aligned label range that is sparse enough is relabelled evenly, amortised
/// O(log n)). A place remembers the live nodes around it (hints, set when its object is deleted, with their generation);
/// a hint is checked by labels, followed through places that were live when hinted, and moved along the live ring when live
/// objects were put next to the place since; only a hint whose node was reused falls back to walking the order.
///
/// Costs: New, Delete, First, Last, a For Each step and After/Before of a live object are O(1) and allocate nothing but the
/// object (the table grows by doubling); After/Before of a deleted object (For Each going on from its deleted current
/// object) is O(1) unless live objects were put next to its place since it was deleted (one step per such object, once);
/// Insert is O(1) plus the amortised relabelling.
///
/// Invariants (<see cref="Check"/>):
/// 1. The order ring from the head through Next comes back to the head, Prev mirroring Next, every node once, labels
///    increasing; its object nodes hold the live objects of the list (LiveCount), its other nodes are the places in use
///    (PlaceCount), which also form the sweep's ring; every other node below Used is in the free list.
/// 2. The live ring from the head through NextLive holds the object nodes in the order ring's order, PrevLive mirroring.
/// 3. A live object's node holds it; a deleted object's node is a place in the order whose handle targets it; a deleted
///    object holds no other object (its reference fields are cleared, as _bbObjDelete releases them).</summary>
static class BlitzObjects
{
    internal const string NoObject = "Object does not exist";
    const int Head = BlitzObjectList.Head;

    /// <summary>Tests set this to run <see cref="Check"/> after every change of a list (Debug builds only; tests that set
    /// it run in the serial "Blitz programs" collection).</summary>
    internal static bool SelfCheck;

    /// <summary>Nodes visited by walks, hint moves, relabelling and the sweep (Debug builds only): tests check that an
    /// operation's steps do not grow with the number of places.</summary>
    internal static long Steps;

    [Conditional("DEBUG")]
    static void Step(long n = 1) => Steps += n;

    /// <summary>The check of every dereference (debug build's jumpf to __bbNullObjEx): the object, or the error for
    /// Null or a deleted object.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static T Live<T>(T? obj) where T : BlitzObject
    {
        if (obj is null || obj.Deleted) Fail();
        return obj!;
    }

    /// <summary>Not null (After, Before, Insert check only the pointer in Blitz3D's debug build).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static T Present<T>(T? obj) where T : BlitzObject
    {
        if (obj is null) Fail();
        return obj!;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Fail() => throw new BlitzRuntimeException(NoObject);

    /// <summary>A walk's result as the Type's class: the live object of an object node, or null for the head.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static T? As<T>(BlitzObjectList list, int node) where T : BlitzObject
    {
        var owner = list.Owners[node];
        Debug.Assert(list.Nodes[node].Kind != NodeKind.Place, "a place where a live object was expected");
        Debug.Assert(node == Head ? owner is null : owner is T { Deleted: false } && owner.Node == node);
        return Unsafe.As<T?>(owner);
    }

    /// <summary>_bbObjNew: the new object (fields already set) goes to the end of its type's list.</summary>
    internal static T New<T>(BlitzObjectList list, T obj) where T : BlitzObject
    {
        var node = Allocate(list);
        list.Owners[node] = obj;
        list.Nodes[node].Kind = NodeKind.Object;
        obj.Node = node;
        obj.List = list;
        Link(list, node, Head);
        LinkLive(list, node, list.Nodes[Head].PrevLive);
        list.LiveCount++;
        SweepSome(list);
        Changed(list);
        return obj;
    }

    /// <summary>A free node, reused (with its weak handle) or new.</summary>
    static int Allocate(BlitzObjectList list)
    {
        if (list.Free >= 0)
        {
            var reused = list.Free;
            list.Free = list.Nodes[reused].Next;
            return reused;
        }
        if (list.Used == list.Nodes.Length)
        {
            Array.Resize(ref list.Nodes, list.Used * 2);
            Array.Resize(ref list.Owners, list.Used * 2);
        }
        return list.Used++;
    }

    /// <summary>_bbObjDelete: Null or an already deleted object does nothing. Its node stays, as its place.</summary>
    internal static void Delete(BlitzObject? obj)
    {
        if (obj is null || obj.Deleted) return;
        Remove(obj);
        SweepSome(obj.List);
        Changed(obj.List);
    }

    static void Remove(BlitzObject obj)
    {
        var list = obj.List;
        var node = obj.Node;
        ref var n = ref list.Nodes[node];
        n.Kind = NodeKind.Place;
        list.Owners[node] = null;
        if (n.Dead.IsAllocated) n.Dead.Target = obj;
        else n.Dead = GCHandle.Alloc(obj, GCHandleType.Weak);
        SetHints(list, node, n.PrevLive, n.NextLive);
        UnlinkLive(list, node);
        n.Checked = GC.CollectionCount(0);
        JoinSweep(list, node);
        obj.Deleted = true;
        list.LiveCount--;
        list.PlaceCount++;
        if (obj.HandleNumber != 0)
        {
            list.Run.Objects.Remove(obj.HandleNumber);
            obj.HandleNumber = 0;
        }
        if (!list.ClearKnown)
        {
            list.Clear = Shape(obj.GetType()).Clear;
            list.ClearKnown = true;
        }
        list.Clear?.Invoke(obj);
    }

    /// <summary>_bbObjDeleteEach: deletes every live object of the list, in order.</summary>
    internal static void DeleteEach(BlitzObjectList list)
    {
        for (var node = list.Nodes[Head].NextLive; node != Head;)
        {
            var next = list.Nodes[node].NextLive;
            Remove(list.Owners[node]!);
            node = next;
        }
        SweepSome(list);
        Changed(list);
    }

    internal static T? First<T>(BlitzObjectList list) where T : BlitzObject => As<T>(list, list.Nodes[Head].NextLive);

    internal static T? Last<T>(BlitzObjectList list) where T : BlitzObject => As<T>(list, list.Nodes[Head].PrevLive);

    /// <summary>After: the next live object, or Null at the end. A deleted object has neighbours too.</summary>
    internal static T? After<T>(T? obj) where T : BlitzObject
    {
        var o = Present(obj); // the Blitz error for Null before anything reads the object
        return As<T>(o.List, Next(o));
    }

    internal static T? Before<T>(T? obj) where T : BlitzObject
    {
        var o = Present(obj);
        return As<T>(o.List, Previous(o));
    }

    /// <summary>The next step of For Each (_bbObjEachNext): the live object after the current one (live or deleted), or
    /// Null at the end.</summary>
    internal static T? EachNext<T>(T? current) where T : BlitzObject
    {
        var o = Present(current); // the loop variable may have been set to Null in the body
        return As<T>(o.List, Next(o));
    }

    /// <summary>_bbObjNext: the live node (or the head) after the object or its place.</summary>
    static int Next(BlitzObject obj)
    {
        Step();
        return obj.Deleted ? LiveAfter(obj.List, obj.Node) : obj.List.Nodes[obj.Node].NextLive;
    }

    static int Previous(BlitzObject obj)
    {
        Step();
        return obj.Deleted ? LiveBefore(obj.List, obj.Node) : obj.List.Nodes[obj.Node].PrevLive;
    }

    static void SetHints(BlitzObjectList list, int place, int before, int after)
    {
        var nodes = list.Nodes;
        ref var p = ref nodes[place];
        p.PrevHint = before;
        p.PrevHintGeneration = nodes[before].Generation;
        p.NextHint = after;
        p.NextHintGeneration = nodes[after].Generation;
    }

    /// <summary>The first live node (or the head) after a place: its hint, checked by labels and moved if needed.</summary>
    static int LiveAfter(BlitzObjectList list, int place)
    {
        var nodes = list.Nodes;
        var c = Hinted(list, place, after: true);
        var label = nodes[place].Label;
        if (c == Head || nodes[c].Label > label)
            while (nodes[c].PrevLive != Head && nodes[nodes[c].PrevLive].Label > label) { Step(); c = nodes[c].PrevLive; }
        else
            while (c != Head && nodes[c].Label < label) { Step(); c = nodes[c].NextLive; }
        nodes[place].NextHint = c;
        nodes[place].NextHintGeneration = nodes[c].Generation;
        return c;
    }

    static int LiveBefore(BlitzObjectList list, int place)
    {
        var nodes = list.Nodes;
        var c = Hinted(list, place, after: false);
        var label = nodes[place].Label;
        if (c == Head || nodes[c].Label < label)
            while (nodes[c].NextLive != Head && nodes[nodes[c].NextLive].Label < label) { Step(); c = nodes[c].NextLive; }
        else
            while (c != Head && nodes[c].Label > label) { Step(); c = nodes[c].PrevLive; }
        nodes[place].PrevHint = c;
        nodes[place].PrevHintGeneration = nodes[c].Generation;
        return c;
    }

    /// <summary>A live node (or the head) near a place: its hint, or, when the hinted node became a place, that place's
    /// hint, and so on (hints were live when set, so the chain goes to nodes deleted later, and ends). A hint whose node
    /// was freed or reused since is no hint: then the order is walked. The places passed are given the result as their
    /// hint.</summary>
    static int Hinted(BlitzObjectList list, int place, bool after)
    {
        var nodes = list.Nodes;
        var found = place;
        var hops = 0;
        while (true)
        {
            Step();
            ref var f = ref nodes[found];
            var (hint, generation) = after ? (f.NextHint, f.NextHintGeneration) : (f.PrevHint, f.PrevHintGeneration);
            if (nodes[hint].Generation != generation || nodes[hint].Kind == NodeKind.Free || ++hops > 4096)
            {
                found = WalkToLive(list, found, after);
                break;
            }
            found = hint;
            if (nodes[found].Kind != NodeKind.Place) break;
        }
        // Path compression for the places passed.
        for (var o = place; nodes[o].Kind == NodeKind.Place && o != found && hops-- > 0;)
        {
            ref var p = ref nodes[o];
            var next = after ? p.NextHint : p.PrevHint;
            if (after) { p.NextHint = found; p.NextHintGeneration = nodes[found].Generation; }
            else { p.PrevHint = found; p.PrevHintGeneration = nodes[found].Generation; }
            o = next;
        }
        return found;
    }

    /// <summary>The live node (or the head) next to a node by walking the order (the fallback when no hint is left).</summary>
    static int WalkToLive(BlitzObjectList list, int node, bool after)
    {
        var nodes = list.Nodes;
        var o = after ? nodes[node].Next : nodes[node].Prev;
        while (nodes[o].Kind == NodeKind.Place) { Step(); o = after ? nodes[o].Next : nodes[o].Prev; }
        // Path compression: every place passed now hints at the result, so a later walk from any of them is one step
        // (else deleting a run of held objects and then their live neighbour would make each later step walk the run).
        var generation = nodes[o].Generation;
        for (var p = after ? nodes[node].Next : nodes[node].Prev; p != o; p = after ? nodes[p].Next : nodes[p].Prev)
        {
            ref var place = ref nodes[p];
            if (after) { place.NextHint = o; place.NextHintGeneration = generation; }
            else { place.PrevHint = o; place.PrevHintGeneration = generation; }
        }
        return o;
    }

    /// <summary>Insert a Before/After b (_bbObjInsBefore/After): a moves next to b; an object inserted next to itself
    /// stays. Deleted objects move, and serve as places, by their nodes, as in Blitz3D.</summary>
    internal static void Insert(BlitzObject? a, BlitzObject? b, bool before)
    {
        Present(a);
        Present(b);
        if (a == b) return;
        var list = a!.List;
        int moved = a.Node, anchor = b!.Node;
        // The live nodes around the spot before or after the anchor, found before anything moves.
        int livePrev, liveNext;
        if (!b.Deleted)
            (livePrev, liveNext) = before ? (list.Nodes[anchor].PrevLive, anchor) : (anchor, list.Nodes[anchor].NextLive);
        else (livePrev, liveNext) = (LiveBefore(list, anchor), LiveAfter(list, anchor));
        if (moved == livePrev) livePrev = list.Nodes[moved].PrevLive;
        if (moved == liveNext) liveNext = list.Nodes[moved].NextLive;
        if (!a.Deleted) UnlinkLive(list, moved);
        Unlink(list, moved);
        Link(list, moved, before ? anchor : list.Nodes[anchor].Next);
        if (!a.Deleted) LinkLive(list, moved, livePrev);
        else SetHints(list, moved, livePrev, liveNext);
        Changed(list);
    }

    /// <summary>Puts a node into the order just before <paramref name="next"/>, with a label between its neighbours'.</summary>
    static void Link(BlitzObjectList list, int node, int next)
    {
        var nodes = list.Nodes;
        var prev = nodes[next].Prev;
        if (High(nodes, next) - Low(nodes, prev) < 2)
        {
            Relabel(list, prev == Head ? next : prev);
            prev = nodes[next].Prev;
        }
        ref var n = ref nodes[node];
        n.Label = LabelBetween(nodes, prev, next);
        n.Next = next;
        n.Prev = prev;
        nodes[prev].Next = node;
        nodes[next].Prev = node;
    }

    // Labels are in [1, Top); the head stands for 0 before the first node and Top after the last.
    const long Top = 1L << 62;
    const long AppendGap = 1L << 32;

    static long Low(BlitzNode[] nodes, int node) => node == Head ? 0 : nodes[node].Label;

    static long High(BlitzNode[] nodes, int node) => node == Head ? Top : nodes[node].Label;

    /// <summary>The middle of the gap, or a fixed step from the end of the order when appending (so that appends do not
    /// halve the gap each time).</summary>
    static long LabelBetween(BlitzNode[] nodes, int prev, int next)
    {
        long low = Low(nodes, prev), high = High(nodes, next);
        if (next == Head && high - low > 2 * AppendGap) return low + AppendGap;
        return low + (high - low) / 2;
    }

    /// <summary>Order maintenance (Bender et al.'s simplified relabelling): the smallest aligned label range of size 2^i
    /// around the node holding at most (4/3)^i nodes is relabelled evenly, which leaves room on both sides of every node
    /// in it. The limit: the whole label space (2^62) may hold at most (4/3)^62, about 55 million nodes (live objects and
    /// places of deleted ones still held or not yet swept) of one list; beyond that this throws a Blitz runtime error.</summary>
    static void Relabel(BlitzObjectList list, int node)
    {
        var nodes = list.Nodes;
        for (var bits = 2; bits <= 62; bits++)
        {
            long size = 1L << bits, low = nodes[node].Label & ~(size - 1), high = low + size;
            var first = node;
            long count = 1;
            while (nodes[first].Prev != Head && nodes[nodes[first].Prev].Label >= low) { first = nodes[first].Prev; count++; }
            var last = node;
            while (nodes[last].Next != Head && nodes[nodes[last].Next].Label < high) { last = nodes[last].Next; count++; }
            Step(count);
            if (low == 0) low = 1;
            // Gaps of at least 4 between the relabelled nodes, and within the density threshold.
            if ((count + 1) * 4 > high - low || count > Math.Pow(4.0 / 3.0, bits)) continue;
            var step = (high - low) / (count + 1);
            var label = low + step / 2;
            for (var o = first; ; o = nodes[o].Next)
            {
                nodes[o].Label = label;
                label += step;
                if (o == last) break;
            }
            return;
        }
        throw new BlitzRuntimeException("Too many objects of one Type (no room left in the list's order)");
    }

    static void Unlink(BlitzObjectList list, int node)
    {
        var nodes = list.Nodes;
        ref var n = ref nodes[node];
        nodes[n.Prev].Next = n.Next;
        nodes[n.Next].Prev = n.Prev;
    }

    /// <summary>Puts a node into the live ring just after <paramref name="prev"/>.</summary>
    static void LinkLive(BlitzObjectList list, int node, int prev)
    {
        var nodes = list.Nodes;
        var next = nodes[prev].NextLive;
        ref var n = ref nodes[node];
        n.PrevLive = prev;
        n.NextLive = next;
        nodes[prev].NextLive = node;
        nodes[next].PrevLive = node;
    }

    static void UnlinkLive(BlitzObjectList list, int node)
    {
        var nodes = list.Nodes;
        ref var n = ref nodes[node];
        nodes[n.PrevLive].NextLive = n.NextLive;
        nodes[n.NextLive].PrevLive = n.PrevLive;
    }

    static void JoinSweep(BlitzObjectList list, int place)
    {
        var nodes = list.Nodes;
        if (list.Sweep < 0)
        {
            list.Sweep = nodes[place].AllNext = nodes[place].AllPrev = place;
            return;
        }
        var cursor = list.Sweep;
        var before = nodes[cursor].AllPrev;
        nodes[place].AllNext = cursor;
        nodes[place].AllPrev = before;
        nodes[before].AllNext = place;
        nodes[cursor].AllPrev = place;
    }

    /// <summary>The incremental sweep: looks at the next two places in use and frees those whose object is gone. A place
    /// is looked at only after a GC since its last look (an object can go only in a GC): the sweep stops at the first
    /// place it has already looked at since the last GC, so between GCs it costs nothing once it has caught up, and each
    /// place is looked at about once per GC.</summary>
    static void SweepSome(BlitzObjectList list)
    {
        if (list.Sweep < 0) return;
        var nodes = list.Nodes;
        var gcs = GC.CollectionCount(0);
        for (var k = 0; k < 2 && list.Sweep >= 0; k++)
        {
            var place = list.Sweep;
            if (nodes[place].Checked == gcs) return;
            Step();
            list.Sweep = nodes[place].AllNext;
            if (nodes[place].Dead.Target is null) Drop(list, place);
            else nodes[place].Checked = gcs;
        }
    }

    /// <summary>Takes an abandoned place out of the order and the sweep's ring, and frees its node for a later New (a new
    /// generation, so that hints to it are seen to be stale; its weak handle is kept for reuse).</summary>
    static void Drop(BlitzObjectList list, int place)
    {
        var nodes = list.Nodes;
        Unlink(list, place);
        ref var p = ref nodes[place];
        if (p.AllNext == place) list.Sweep = -1;
        else
        {
            nodes[p.AllPrev].AllNext = p.AllNext;
            nodes[p.AllNext].AllPrev = p.AllPrev;
            if (list.Sweep == place) list.Sweep = p.AllNext;
        }
        p.Kind = NodeKind.Free;
        p.Generation++;
        p.Next = list.Free;
        list.Free = place;
        list.PlaceCount--;
    }

    /// <summary>_bbObjCompare: two objects are the same when both are Null or deleted, or both are the same live object.</summary>
    internal static bool Same(BlitzObject? a, BlitzObject? b) =>
        (a is null || a.Deleted ? null : a) == (b is null || b.Deleted ? null : b);

    /// <summary>_bbObjToHandle: 0 for Null or a deleted object; an object keeps its first handle.</summary>
    internal static int Handle(BlitzObject? obj)
    {
        if (obj is null || obj.Deleted) return 0;
        if (obj.HandleNumber != 0) return obj.HandleNumber;
        var run = obj.List.Run;
        obj.HandleNumber = ++run.LastHandle;
        run.Objects[obj.HandleNumber] = obj;
        return obj.HandleNumber;
    }

    /// <summary>_bbObjFromHandle: the object with that handle if it is of the list's type, else Null.</summary>
    internal static T? FromHandle<T>(BlitzObjectList list, int handle) where T : BlitzObject =>
        list.Run.Objects.TryGetValue(handle, out var obj) ? obj as T : null;

    /// <summary>Int of an object (CastNode passes Blitz3D's pointer through): 0 for Null, else a number that stands for
    /// the object's address, unique in the run (numbered when first asked for; a deleted object keeps its number, as it
    /// keeps its address).</summary>
    internal static int Address(BlitzObject? obj)
    {
        if (obj is null) return 0;
        if (obj.AddressNumber == 0) obj.AddressNumber = ++obj.List.Run.LastAddress;
        return obj.AddressNumber;
    }

    /// <summary>_bbObjToStr: "[NULL]" for Null or deleted, else the fields in brackets: ints and floats as Str gives
    /// them, strings quoted, objects the same way ("[ROOT]" for the object being printed, "...." eight levels down),
    /// Blitz arrays "???".</summary>
    internal static string ToText(BlitzObject? obj) => ToText(obj, null, 0);

    static string ToText(BlitzObject? obj, BlitzObject? root, int depth)
    {
        if (obj is null || obj.Deleted) return "[NULL]";
        if (obj == root) return "[ROOT]";
        if (depth == 8) return "....";
        root ??= obj;
        var s = new StringBuilder("[");
        var fields = Shape(obj.GetType()).Fields;
        for (var k = 0; k < fields.Length; k++)
        {
            if (k > 0) s.Append(',');
            s.Append(fields[k].GetValue(obj) switch
            {
                int i => BlitzConvert.ToString(i),
                float f => BlitzConvert.ToString(f),
                string t => "\"" + t + "\"",
                BlitzObject o => ToText(o, root, depth + 1),
                null when typeof(BlitzObject).IsAssignableFrom(fields[k].FieldType) => "[NULL]",
                _ => "???",
            });
        }
        return s.Append(']').ToString();
    }

    /// <summary>A Type's Blitz fields in order, and the code that clears its reference fields. Kept per emitted class,
    /// without keeping the class (and its collectible assembly) alive.</summary>
    sealed record ClassShape(FieldInfo[] Fields, Action<BlitzObject>? Clear);

    static readonly ConditionalWeakTable<Type, ClassShape> shapes = new();

    static ClassShape Shape(Type type) => shapes.GetValue(type, MakeShape);

    static ClassShape MakeShape(Type type)
    {
        FieldInfo[] fields = [.. type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken)];
        var references = fields.Where(f => !f.FieldType.IsValueType).ToList();
        if (references.Count == 0) return new ClassShape(fields, null);
        var parameter = Expression.Parameter(typeof(BlitzObject), "obj");
        var typed = Expression.Variable(type, "typed");
        var body = new List<Expression> { Expression.Assign(typed, Expression.Convert(parameter, type)) };
        body.AddRange(references.Select(f => Expression.Assign(Expression.Field(typed, f), Expression.Constant(null, f.FieldType))));
        var clear = Expression.Lambda<Action<BlitzObject>>(Expression.Block([typed], body), parameter).Compile();
        return new ClassShape(fields, clear);
    }





    [Conditional("DEBUG")]
    static void Changed(BlitzObjectList list)
    {
        if (SelfCheck) Check(list);
    }

    /// <summary>Checks the invariants above; <paramref name="deleted"/> names deleted objects to check as well. Throws
    /// InvalidOperationException when one does not hold.</summary>
    internal static void Check(BlitzObjectList list, IEnumerable<BlitzObject>? deleted = null)
    {
        static void Require(bool condition, string what)
        {
            if (!condition) throw new InvalidOperationException("object list invariant: " + what);
        }
        var nodes = list.Nodes;
        var seen = new HashSet<int>();
        var order = new List<int>();
        var node = Head;
        int places = 0;
        long label = 0;
        while (true)
        {
            var next = nodes[node].Next;
            Require(next >= 0 && next < list.Used, "a link outside the table");
            Require(nodes[next].Prev == node, "Prev does not mirror Next");
            if (next == Head) break;
            Require(seen.Add(next), "a node twice in the order (a loop)");
            Require(nodes[next].Label > label && nodes[next].Label < Top, "labels do not increase along the order");
            label = nodes[next].Label;
            var owner = list.Owners[next];
            if (nodes[next].Kind == NodeKind.Object)
            {
                Require(owner is { Deleted: false } && owner.Node == next && owner.List == list, "an object node without its live object");
                order.Add(next);
            }
            else
            {
                Require(nodes[next].Kind == NodeKind.Place && owner is null, "a node in the order that is neither object nor place");
                places++;
                if (nodes[next].Dead.Target is BlitzObject target)
                    Require(target.Deleted && target.Node == next && target.List == list, "a place whose object is elsewhere");
            }
            Require(order.Count + places <= list.LiveCount + list.PlaceCount, "the order is longer than its counts");
            node = next;
        }
        Require(order.Count == list.LiveCount, "the live count is wrong");
        Require(places == list.PlaceCount, "the place count is wrong");
        var live = Head;
        foreach (var expected in order.Append(Head))
        {
            Require(nodes[live].NextLive == expected, "the live ring differs from the order");
            Require(nodes[expected].PrevLive == live, "PrevLive does not mirror NextLive");
            live = expected;
        }
        var swept = 0;
        if (list.Sweep >= 0)
        {
            var p = list.Sweep;
            do
            {
                Require(nodes[p].Kind == NodeKind.Place && seen.Contains(p) && nodes[nodes[p].AllNext].AllPrev == p, "the sweep's ring is not the places in use");
                p = nodes[p].AllNext;
                swept++;
            } while (p != list.Sweep && swept <= places);
        }
        Require(swept == places, "the sweep's ring is not the places in use");
        var free = 0;
        for (var f = list.Free; f >= 0; f = nodes[f].Next)
        {
            Require(nodes[f].Kind == NodeKind.Free && list.Owners[f] is null && !seen.Contains(f), "the free list holds a node in use");
            Require(++free < list.Used, "the free list loops");
        }
        Require(free + seen.Count + 1 == list.Used, "nodes neither in use nor free");
        foreach (var dead in deleted ?? [])
        {
            if (!dead.Deleted || dead.List != list) continue;
            Require(nodes[dead.Node].Kind == NodeKind.Place && seen.Contains(dead.Node) && nodes[dead.Node].Dead.Target == dead,
                "a deleted object's place is not in the order");
        }
    }

    internal static readonly MethodInfo DeleteMethod = Method(nameof(Delete));
    internal static readonly MethodInfo DeleteEachMethod = Method(nameof(DeleteEach));
    internal static readonly MethodInfo InsertMethod = Method(nameof(Insert));
    internal static readonly MethodInfo SameMethod = Method(nameof(Same));
    internal static readonly MethodInfo HandleMethod = Method(nameof(Handle));
    internal static readonly MethodInfo AddressMethod = Method(nameof(Address));
    internal static readonly MethodInfo ToTextMethod = Method(nameof(ToText), typeof(BlitzObject));

    /// <summary>A generic method above for the emitted class: Live, New, First, Last, After, Before, EachNext, FromHandle.</summary>
    internal static MethodInfo Generic(string name, Type type) => Method(name).MakeGenericMethod(type);

    static MethodInfo Method(string name, params Type[] parameters) =>
        (parameters.Length == 0
            ? typeof(BlitzObjects).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
            : typeof(BlitzObjects).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static, parameters))
        ?? throw new InvalidOperationException($"BlitzObjects.{name} not found");
}
