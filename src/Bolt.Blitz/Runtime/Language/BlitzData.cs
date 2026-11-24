using System.Reflection;

namespace Bolt.Blitz;

/// <summary>The Data values of a program and the read position of one run (basic.cpp _bbRestore, _bbReadInt,
/// _bbReadFloat, _bbReadStr). The values are the program's Data expressions in source order, each an int, a float or a
/// string as written; Read converts to the variable's type: a float read into an int is truncated (a C conversion, not
/// Blitz's rounding), a string goes through atoi or atof. Each run gets its own reader, starting at the first value.</summary>
internal sealed class BlitzData
{
    readonly object[] values;
    int next;

    public BlitzData(object[] values) => this.values = values;

    /// <summary>Restore: the next Read takes the value at <paramref name="position"/> (0 for the first).</summary>
    public void Restore(int position) => next = position;

    object Next() => next < values.Length ? values[next++] : throw new BlitzRuntimeException("Out of data");

    public int ReadInt() => Next() switch
    {
        int i => i,
        float f => Truncate(f),
        var s => BlitzConvert.ToInt((string)s),
    };

    public float ReadFloat() => Next() switch
    {
        int i => i,
        float f => f,
        var s => BlitzConvert.ToFloat((string)s),
    };

    public string ReadString() => Next() switch
    {
        int i => BlitzConvert.ToString(i),
        float f => BlitzConvert.ToString(f),
        var s => (string)s,
    };

    /// <summary>The C float-to-int conversion of Blitz3D's runtime (_ftol): toward zero, and the x86 "integer indefinite"
    /// value int.MinValue when out of range.</summary>
    static int Truncate(float f) => f is >= -2147483648f and < 2147483648f ? (int)f : int.MinValue;

    internal static readonly MethodInfo RestoreMethod = Method(nameof(Restore));

    /// <summary>The Read method for a value of the kind (int, float or string).</summary>
    internal static MethodInfo ReadMethod(BlitzKind kind) => Method(kind switch
    {
        BlitzKind.Int => nameof(ReadInt),
        BlitzKind.Float => nameof(ReadFloat),
        _ => nameof(ReadString),
    });

    static MethodInfo Method(string name) =>
        typeof(BlitzData).GetMethod(name) ?? throw new InvalidOperationException($"BlitzData.{name} not found");
}
