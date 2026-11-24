using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Bolt.Blitz;

/// <summary>The base of every Blitz object. Each Blitz Type is a class emitted per program deriving from this one, with one
/// real field per Blitz field (ProgramStorage). Public only because emitted classes must be able to derive from it; its
/// state is internal (see <see cref="BlitzObjects"/> for the list model).</summary>
public abstract class BlitzObject
{
    /// <summary>The neighbours in the type's ring of nodes (live objects and deleted objects' places); null for a deleted
    /// object, whose <see cref="Place"/> is in the ring.</summary>
    internal BlitzObject? Next, Prev;

    /// <summary>The neighbours in the type's ring of live objects (the same order, places left out); null for a place or a
    /// deleted object.</summary>
    internal BlitzObject? NextLive, PrevLive;

    internal BlitzObjectList List = null!;

    /// <summary>What this node of a ring is: an object, a deleted object's place, or the list's head.</summary>
    internal NodeKind Kind;

    /// <summary>Deleted (basic.cpp: fields == 0): it equals Null, and its fields do not exist.</summary>
    internal bool Deleted;

    /// <summary>A deleted object's place in the ring, where Blitz3D keeps it while a variable holds it.</summary>
    internal BlitzDeletedPlace? Place;

    /// <summary>The object's handle (<see cref="BlitzObjects.Handle"/>), 0 until asked for.</summary>
    internal int HandleNumber;

    /// <summary>The object's stand-in for an address (<see cref="BlitzObjects.Address"/>), 0 until asked for.</summary>
    internal int AddressNumber;

    protected BlitzObject() { }
}

enum NodeKind : byte { Object, Place, Head }

/// <summary>Where a deleted object is in its list's ring. It holds the object only weakly: once nothing else holds the
/// object (in Blitz3D, once its reference count is 0 and it leaves the list) the place can go too.</summary>
sealed class BlitzDeletedPlace : BlitzObject
{
    internal readonly WeakReference<BlitzObject> Target;

    internal BlitzDeletedPlace(BlitzObject target, BlitzObjectList list)
    {
        Target = new WeakReference<BlitzObject>(target);
        Kind = NodeKind.Place;
        List = list;
    }

    internal bool Abandoned => !Target.TryGetTarget(out _);
}

/// <summary>The list of one Blitz Type's objects in one run: the head of its rings (basic.cpp BBObjType's used list). It
/// shares the run's handles with the other types' lists.</summary>
sealed class BlitzObjectList : BlitzObject
{
    internal readonly BlitzObjectHandles Run;
    internal int LiveCount, PlaceCount;

    /// <summary>When the places in the ring exceed this, abandoned ones are swept out.</summary>
    internal int SweepAt = 1024;

    public BlitzObjectList(BlitzObjectHandles run)
    {
        Run = run;
        Next = Prev = NextLive = PrevLive = this;
        List = this;
        Kind = NodeKind.Head;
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
/// neighbours, Insert can move it or place another object next to it, and an object created after deleting the last one
/// inside For Each is still visited. Bolt keeps Blitz3D's ring: Delete leaves a small place node where the object was,
/// which holds the object weakly while the object holds it strongly. As long as anything (a Blitz variable) can reach the
/// deleted object, its place is where Blitz3D would have it; once nothing can, the place is unobservable and is dropped
/// when a walk passes it or a sweep finds it. A second ring links the live objects only, so walking from a live object
/// never passes places. Memory reuse (the free list) is not modelled.
///
/// Invariants (<see cref="Check"/>):
/// 1. The node ring from the head through Next comes back to the head, Prev mirroring Next, every node once; it holds every
///    live object of the list exactly once (LiveCount) and the places (PlaceCount), nothing else.
/// 2. The live ring from the head through NextLive holds the live objects in the node ring's order, PrevLive mirroring.
/// 3. A deleted object has no links, and its place is in the node ring with the object as its target; it holds no other
///    object (its reference fields are cleared, as _bbObjDelete releases them).
/// 4. After each change, abandoned places are at most SweepAt (a sweep runs when places exceed it, and sets it to twice
///    the places left, at least 1024), so they cannot pile up when nothing walks the list.</summary>
static class BlitzObjects
{
    internal const string NoObject = "Object does not exist";

    /// <summary>Tests set this to run <see cref="Check"/> after every change of a list (Debug builds only).</summary>
    internal static bool SelfCheck;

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

    /// <summary>_bbObjNew: the new object (fields already set) goes to the end of its type's list.</summary>
    internal static T New<T>(BlitzObjectList list, T obj) where T : BlitzObject
    {
        obj.List = list;
        Link(obj, list);
        LinkLive(obj, list.PrevLive!);
        list.LiveCount++;
        Tidy(list);
        return obj;
    }

    /// <summary>_bbObjDelete: Null or an already deleted object does nothing. The object's place stays in the ring.</summary>
    internal static void Delete(BlitzObject? obj)
    {
        if (obj is null || obj.Deleted) return;
        Remove(obj);
        Tidy(obj.List);
    }

    static void Remove(BlitzObject obj)
    {
        var list = obj.List;
        var place = new BlitzDeletedPlace(obj, list);
        Link(place, obj.Next!);
        Unlink(obj);
        UnlinkLive(obj);
        obj.Place = place;
        obj.Deleted = true;
        list.LiveCount--;
        list.PlaceCount++;
        if (obj.HandleNumber != 0)
        {
            list.Run.Objects.Remove(obj.HandleNumber);
            obj.HandleNumber = 0;
        }
        ClearFields(obj);
    }

    /// <summary>_bbObjDeleteEach: deletes every live object of the list, in order.</summary>
    internal static void DeleteEach(BlitzObjectList list)
    {
        for (var o = list.NextLive!; o != list;)
        {
            var next = o.NextLive!;
            Remove(o);
            o = next;
        }
        Tidy(list);
    }

    /// <summary>After a change: sweeps when places pile up, and checks the invariants when asked to.</summary>
    static void Tidy(BlitzObjectList list)
    {
        if (list.PlaceCount > list.SweepAt) Sweep(list);
        Changed(list);
    }

    internal static T? First<T>(BlitzObjectList list) where T : BlitzObject => Unsafe.As<T?>(OrNull(list.NextLive!));

    internal static T? Last<T>(BlitzObjectList list) where T : BlitzObject => Unsafe.As<T?>(OrNull(list.PrevLive!));

    /// <summary>After: the next live object, or Null at the end. A deleted object has neighbours too.</summary>
    internal static T? After<T>(T? obj) where T : BlitzObject => Unsafe.As<T?>(Next(Present(obj)));

    internal static T? Before<T>(T? obj) where T : BlitzObject => Unsafe.As<T?>(Previous(Present(obj)));

    /// <summary>The next step of For Each (_bbObjEachNext): the live object after the current one (live or deleted), or
    /// Null at the end.</summary>
    internal static T? EachNext<T>(T? current) where T : BlitzObject => Unsafe.As<T?>(Next(Present(current)));

    static BlitzObject? OrNull(BlitzObject node) => node.Kind == NodeKind.Head ? null : node;

    /// <summary>_bbObjNext: the first live object after the object (live: the live ring; deleted: from its place on).</summary>
    static BlitzObject? Next(BlitzObject obj) => OrNull(obj.Deleted ? LiveAfter(obj.Place!) : obj.NextLive!);

    static BlitzObject? Previous(BlitzObject obj) => OrNull(obj.Deleted ? LiveBefore(obj.Place!) : obj.PrevLive!);

    /// <summary>The first live object (or the head) after a node of the ring; abandoned places passed are dropped.</summary>
    static BlitzObject LiveAfter(BlitzObject node)
    {
        var o = node.Next!;
        while (o.Kind == NodeKind.Place)
        {
            var next = o.Next!;
            if (((BlitzDeletedPlace)o).Abandoned) DropPlace(o);
            o = next;
        }
        return o;
    }

    static BlitzObject LiveBefore(BlitzObject node)
    {
        var o = node.Prev!;
        while (o.Kind == NodeKind.Place)
        {
            var prev = o.Prev!;
            if (((BlitzDeletedPlace)o).Abandoned) DropPlace(o);
            o = prev;
        }
        return o;
    }

    /// <summary>Insert a Before/After b (_bbObjInsBefore/After): a moves next to b; an object inserted next to itself
    /// stays. Deleted objects move and serve as places by their place nodes, as in Blitz3D.</summary>
    internal static void Insert(BlitzObject? a, BlitzObject? b, bool before)
    {
        Present(a);
        Present(b);
        if (a == b) return;
        var moved = a!.Deleted ? a.Place! : a;
        var anchor = b!.Deleted ? b.Place! : b;
        Unlink(moved);
        if (!a.Deleted) UnlinkLive(moved);
        Link(moved, before ? anchor : anchor.Next!);
        if (!a.Deleted)
            LinkLive(moved, b.Deleted ? LiveBefore(moved) : before ? anchor.PrevLive! : anchor);
        Changed(a.List);
    }

    /// <summary>Puts a node into the node ring just before <paramref name="next"/>.</summary>
    static void Link(BlitzObject node, BlitzObject next)
    {
        var prev = next.Prev!;
        node.Next = next;
        node.Prev = prev;
        prev.Next = node;
        next.Prev = node;
    }

    static void Unlink(BlitzObject node)
    {
        node.Prev!.Next = node.Next;
        node.Next!.Prev = node.Prev;
        node.Next = node.Prev = null;
    }

    /// <summary>Puts a live object into the live ring just after <paramref name="prev"/>.</summary>
    static void LinkLive(BlitzObject obj, BlitzObject prev)
    {
        var next = prev.NextLive!;
        obj.PrevLive = prev;
        obj.NextLive = next;
        prev.NextLive = obj;
        next.PrevLive = obj;
    }

    static void UnlinkLive(BlitzObject obj)
    {
        obj.PrevLive!.NextLive = obj.NextLive;
        obj.NextLive!.PrevLive = obj.PrevLive;
        obj.NextLive = obj.PrevLive = null;
    }

    static void DropPlace(BlitzObject place)
    {
        Unlink(place);
        place.List.PlaceCount--;
    }

    /// <summary>Drops every abandoned place, then waits for twice as many places as are left before the next sweep.</summary>
    static void Sweep(BlitzObjectList list)
    {
        for (var o = list.Next!; o != list;)
        {
            var next = o.Next!;
            if (o.Kind == NodeKind.Place && ((BlitzDeletedPlace)o).Abandoned) DropPlace(o);
            o = next;
        }
        list.SweepAt = Math.Max(1024, list.PlaceCount * 2);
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

    /// <summary>_bbObjDelete releases a deleted object's strings, objects and Blitz arrays; so does Bolt, so that a stale
    /// variable keeps nothing else alive.</summary>
    static void ClearFields(BlitzObject obj) => Shape(obj.GetType()).Clear?.Invoke(obj);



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
        var seen = new HashSet<BlitzObject>(ReferenceEqualityComparer.Instance);
        BlitzObject o = list;
        int live = 0, places = 0, abandoned = 0;
        while (true)
        {
            var next = o.Next;
            Require(next is not null, "a node in the ring without Next");
            Require(next!.Prev == o, "Prev does not mirror Next");
            if (next == list) break;
            Require(next.List == list, "a node of another list in the ring");
            Require(seen.Add(next), "a node twice in the ring (a loop)");
            Require(next.Kind != NodeKind.Head, "another head in the ring");
            if (next.Kind == NodeKind.Object)
            {
                Require(!next.Deleted, "a deleted object in the ring");
                live++;
            }
            else
            {
                places++;
                if (((BlitzDeletedPlace)next).Target.TryGetTarget(out var target))
                    Require(target.Deleted && target.Place == next, "a place whose object is elsewhere");
                else abandoned++;
            }
            Require(live + places <= list.LiveCount + list.PlaceCount, "the ring is longer than its counts");
            o = next;
        }
        Require(live == list.LiveCount, "the live count is wrong");
        // The live ring: the live objects of the node ring, in its order.
        var order = new List<BlitzObject>();
        for (var n = list.Next!; n != list; n = n.Next!) if (n.Kind == NodeKind.Object) order.Add(n);
        BlitzObject l = list;
        foreach (var expected in order.Append(list))
        {
            Require(l.NextLive == expected, "the live ring differs from the node ring");
            Require(expected.PrevLive == l, "PrevLive does not mirror NextLive");
            l = expected;
        }
        Require(places == list.PlaceCount, "the place count is wrong");
        Require(abandoned <= list.SweepAt, "abandoned places pile up");
        foreach (var dead in deleted ?? [])
        {
            if (!dead.Deleted || dead.List != list) continue;
            Require(dead.Next is null && dead.Prev is null && dead.NextLive is null && dead.PrevLive is null, "a deleted object keeps links");
            Require(dead.Place is not null && seen.Contains(dead.Place), "a deleted object's place is not in the ring");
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
