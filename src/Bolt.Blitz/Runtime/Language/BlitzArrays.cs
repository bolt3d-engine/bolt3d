using System.Reflection;
using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>What compiled code calls for Dim arrays and Blitz arrays (basic.cpp _bbDimArray, _bbArrayBoundsEx,
/// _bbVecAlloc, _bbVecBoundsEx). Elements are typed CLR arrays, flattened over the dimensions with the first subscript
/// varying fastest, as Blitz3D lays them out; a string element is never null.</summary>
static class BlitzArrays
{
    /// <summary>The element storage of a Dim array or a Blitz array of <paramref name="length"/> elements, all 0, 0.0, ""
    /// or Null. A negative length (Dim a(-2)) is what crashes Blitz3D's allocation; Bolt stops with the text of that crash.</summary>
    internal static T[] New<T>(int length)
    {
        if (length < 0) throw new BlitzRuntimeException("Memory access violation");
        T[] array;
        try { array = new T[length]; }
        catch (OutOfMemoryException) { throw new BlitzRuntimeException("Memory access violation"); }
        if (typeof(T) == typeof(string)) Array.Fill((string[])(object)array, "");
        return array;
    }

    /// <summary>Debug mode's check of a Dim array subscript (varnode.cpp ArrayVarNode::translate, jumpge to
    /// __bbArrayBoundsEx): the index so far, compared unsigned with the number of elements it may reach. The throw is in
    /// a helper of its own, so that the JIT inlines the check into compiled code (with the throw inline it did not).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Index(int index, int bound)
    {
        if ((uint)index >= (uint)bound) OutOfBounds("Array index out of bounds");
        return index;
    }

    /// <summary>Debug mode's check of a Blitz array subscript (VectorVarNode::translate, jumpge to __bbVecBoundsEx).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int VectorIndex(int index, int length)
    {
        if ((uint)index >= (uint)length) OutOfBounds("Blitz array index out of bounds");
        return index;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void OutOfBounds(string message) => throw new BlitzRuntimeException(message);

    internal static readonly MethodInfo IndexMethod = Method(nameof(Index));
    internal static readonly MethodInfo VectorIndexMethod = Method(nameof(VectorIndex));

    /// <summary><see cref="New{T}"/> for the element type.</summary>
    internal static MethodInfo NewMethod(Type element) => Method(nameof(New)).MakeGenericMethod(element);

    /// <summary>Array.Empty for the element type: what an array holds before its first Dim, and while a Dim evaluates its sizes.</summary>
    internal static MethodInfo EmptyMethod(Type element) =>
        (typeof(Array).GetMethod(nameof(Array.Empty)) ?? throw new InvalidOperationException("Array.Empty not found")).MakeGenericMethod(element);

    static MethodInfo Method(string name) =>
        typeof(BlitzArrays).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException($"BlitzArrays.{name} not found");
}
