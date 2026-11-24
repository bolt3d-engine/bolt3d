using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Bolt.Blitz;

/// <summary>The base of every Blitz object. Each Blitz Type is a class emitted per program deriving from this one, with one
/// real field per Blitz field (ProgramStorage). The links put the object in its type's list (<see cref="BlitzObjectList"/>).
/// Public only because emitted classes must be able to derive from it; its state is internal.</summary>
public abstract class BlitzObject
{
    // The type's list is a ring through its head (the BlitzObjectList itself).
    internal BlitzObject Next = null!, Prev = null!;
    internal BlitzObjectList List = null!;

    /// <summary>Deleted (basic.cpp: fields == 0): it equals Null, and its fields do not exist.</summary>
    internal bool Deleted;

    /// <summary>In its list's ring. A deleted object stays linked until no walk can still be on it (see
    /// <see cref="BlitzObjects"/>); once unlinked it keeps its Next and Prev, so a walk from it still finds its way.</summary>
    internal bool Linked;

    /// <summary>The object's handle (<see cref="BlitzObjects.Handle"/>), 0 until asked for.</summary>
    internal int HandleNumber;

    protected BlitzObject() { }
}

/// <summary>The list of one Blitz Type's objects in one run: the head of a ring of objects (basic.cpp BBObjType's used
/// list). It shares the run's object handles with the other types' lists.</summary>
sealed class BlitzObjectList : BlitzObject
{
    internal readonly BlitzObjectHandles Handles;

    /// <summary>Live objects, and deleted objects still linked.</summary>
    internal int LiveCount, DeletedLinked;

    public BlitzObjectList(BlitzObjectHandles handles)
    {
        Handles = handles;
        Next = Prev = this;
        List = this;
        Linked = true;
    }
}

/// <summary>The handles of one run's objects (basic.cpp object_map / handle_map): numbered from 1 in the order Handle is
/// first asked for an object, never reused in a run. Kept apart from the runtime's file and bank handles, as in Blitz3D,
/// where those are pointers: Object on a file handle is Null, and numbering does not depend on files opened.</summary>
sealed class BlitzObjectHandles
{
    internal readonly Dictionary<int, BlitzObject> Objects = [];
    internal int Last;
}

/// <summary>What compiled code calls for Blitz objects (basic.cpp _bbObjNew .. _bbObjFromHandle).
///
/// Blitz3D counts references: a deleted object (fields == 0) stays in its type's list while a variable still holds it, so
/// For Each continues from a deleted current object, and an object created after deleting the last one is still visited.
/// .NET cannot count references cheaply, so a deleted object stays linked (marked deleted) until a walk passes over it
/// (First, Last, After, Before and For Each skip deleted objects and unlink the ones they skip) or a For Each moves off it;
/// a walk never unlinks the object it starts from. An unlinked object keeps its links, so a walk from a stale variable still
/// finds a live neighbour. When deleted objects pile up because nothing walks the list, New unlinks them all.
/// Memory reuse is not modelled: a stale variable never sees a newer object.</summary>
static class BlitzObjects
{
    internal const string NoObject = "Object does not exist";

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
        if (list.DeletedLinked > list.LiveCount + 1024) Sweep(list);
        obj.List = list;
        InsertBefore(obj, list);
        list.LiveCount++;
        return obj;
    }

    /// <summary>_bbObjDelete: Null or an already deleted object does nothing.</summary>
    internal static void Delete(BlitzObject? obj)
    {
        if (obj is null || obj.Deleted) return;
        obj.Deleted = true;
        var list = obj.List;
        list.LiveCount--;
        if (obj.Linked) list.DeletedLinked++;
        if (obj.HandleNumber != 0)
        {
            list.Handles.Objects.Remove(obj.HandleNumber);
            obj.HandleNumber = 0;
        }
    }

    /// <summary>_bbObjDeleteEach: deletes every live object of the list.</summary>
    internal static void DeleteEach(BlitzObjectList list)
    {
        for (var o = list.Next; o != list; o = o.Next) Delete(o);
    }

    internal static T? First<T>(BlitzObjectList list) where T : BlitzObject => Unsafe.As<T?>(Next(list));

    internal static T? Last<T>(BlitzObjectList list) where T : BlitzObject => Unsafe.As<T?>(Prev(list));

    /// <summary>After: the next live object, or Null at the end. A deleted object has neighbours too.</summary>
    internal static T? After<T>(T? obj) where T : BlitzObject => Unsafe.As<T?>(Next(Present(obj)));

    internal static T? Before<T>(T? obj) where T : BlitzObject => Unsafe.As<T?>(Prev(Present(obj)));

    /// <summary>The next step of For Each (_bbObjEachNext): the live object after the current one, or Null; a deleted
    /// current object is unlinked once the loop has moved off it.</summary>
    internal static T? EachNext<T>(T? current) where T : BlitzObject
    {
        var next = Next(Present(current));
        if (current!.Deleted && current.Linked) Unlink(current);
        return Unsafe.As<T?>(next);
    }

    /// <summary>_bbObjNext: the first live object after <paramref name="obj"/>, unlinking the deleted ones it passes.</summary>
    static BlitzObject? Next(BlitzObject obj)
    {
        var o = obj.Next;
        while (o is not BlitzObjectList)
        {
            if (!o.Deleted) return o;
            var next = o.Next;
            if (o.Linked) Unlink(o);
            o = next;
        }
        return null;
    }

    static BlitzObject? Prev(BlitzObject obj)
    {
        var o = obj.Prev;
        while (o is not BlitzObjectList)
        {
            if (!o.Deleted) return o;
            var prev = o.Prev;
            if (o.Linked) Unlink(o);
            o = prev;
        }
        return null;
    }

    /// <summary>Insert a Before/After b (_bbObjInsBefore/After): a moves next to b; an object inserted next to itself
    /// stays. Next to an object already unlinked, a goes before the live object that follows it.</summary>
    internal static void Insert(BlitzObject? a, BlitzObject? b, bool before)
    {
        Present(a);
        Present(b);
        if (a == b) return;
        if (a!.Linked) Unlink(a);
        var anchor = b!.Linked ? (before ? b : b.Next) : (Next(b) ?? b.List);
        InsertBefore(a, anchor);
        if (a.Deleted) a.List.DeletedLinked++;
    }

    static void InsertBefore(BlitzObject obj, BlitzObject next)
    {
        obj.Next = next;
        obj.Prev = next.Prev;
        next.Prev.Next = obj;
        next.Prev = obj;
        obj.Linked = true;
    }

    /// <summary>Takes the object out of the ring; it keeps its own links.</summary>
    static void Unlink(BlitzObject obj)
    {
        obj.Next.Prev = obj.Prev;
        obj.Prev.Next = obj.Next;
        obj.Linked = false;
        if (obj.Deleted) obj.List.DeletedLinked--;
    }

    static void Sweep(BlitzObjectList list)
    {
        for (var o = list.Next; o != list;)
        {
            var next = o.Next;
            if (o.Deleted) Unlink(o);
            o = next;
        }
    }

    /// <summary>_bbObjCompare: two objects are the same when both are Null or deleted, or both are the same live object.</summary>
    internal static bool Same(BlitzObject? a, BlitzObject? b) =>
        (a is null || a.Deleted ? null : a) == (b is null || b.Deleted ? null : b);

    /// <summary>_bbObjToHandle: 0 for Null or a deleted object; an object keeps its first handle.</summary>
    internal static int Handle(BlitzObject? obj)
    {
        if (obj is null || obj.Deleted) return 0;
        if (obj.HandleNumber != 0) return obj.HandleNumber;
        var handles = obj.List.Handles;
        obj.HandleNumber = ++handles.Last;
        handles.Objects[obj.HandleNumber] = obj;
        return obj.HandleNumber;
    }

    /// <summary>_bbObjFromHandle: the object with that handle if it is of the list's type, else Null.</summary>
    internal static T? FromHandle<T>(BlitzObjectList list, int handle) where T : BlitzObject =>
        list.Handles.Objects.TryGetValue(handle, out var obj) ? obj as T : null;

    /// <summary>Int of an object (CastNode passes Blitz3D's pointer through): 0 for Null, else a number that stands for
    /// the object's address (not unique, as no address is).</summary>
    internal static int Address(BlitzObject? obj) => obj is null ? 0 : RuntimeHelpers.GetHashCode(obj) | 1;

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
        var fields = FieldsOf(obj.GetType());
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

    static FieldInfo[] FieldsOf(Type type) =>
        [.. type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken)];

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
