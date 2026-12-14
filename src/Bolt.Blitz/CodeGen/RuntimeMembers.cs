using System.Reflection;
using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>Every method and field of the runtime classes that the expression trees call or read, looked up in one
/// place. The runtime classes themselves (<see cref="ProgramState"/>, <see cref="DebugState"/>, <see cref="BlitzArrays"/>,
/// <see cref="BlitzObjects"/>, <see cref="BlitzData"/>) hold no Reflection, so a native build that has no tree compiler
/// needs none of it there. The generic methods have a <c>…Definition</c> member for the open method and a function that
/// closes it over a type; the definitions are listed so that a check can see every member the trees use.</summary>
static class RuntimeMembers
{
    const BindingFlags Internal = BindingFlags.NonPublic | BindingFlags.Static;

    // ProgramState
    internal static readonly FieldInfo Runtime = Field(nameof(ProgramState.Runtime));
    internal static readonly FieldInfo Statement = Field(nameof(ProgramState.Statement));
    internal static readonly FieldInfo Program = Field(nameof(ProgramState.Program));

    /// <summary>RuntimeHelpers.TryEnsureSufficientExecutionStack, which every Blitz function calls on entry; when it says
    /// too little machine stack is left, the function throws <see cref="ProgramState.StackOverflow"/> instead of letting
    /// the process die of a stack overflow that cannot be caught. (Called directly from the tree: measured cheaper than a
    /// helper method around it or a depth counter, see the A6 report.)</summary>
    internal static readonly MethodInfo HasStack =
        typeof(RuntimeHelpers).GetMethod(nameof(RuntimeHelpers.TryEnsureSufficientExecutionStack))
        ?? throw new InvalidOperationException("RuntimeHelpers.TryEnsureSufficientExecutionStack not found");

    internal static readonly MethodInfo HasStackFor = Method(typeof(ProgramState), nameof(ProgramState.HasStackFor));
    internal static readonly MethodInfo StackOverflow = Method(typeof(ProgramState), nameof(ProgramState.StackOverflow));
    internal static readonly MethodInfo PushReturn = Method(typeof(ProgramState), nameof(ProgramState.PushReturn));
    internal static readonly MethodInfo PopReturn = Method(typeof(ProgramState), nameof(ProgramState.PopReturn));

    // DebugState
    internal static readonly MethodInfo PauseRequested = Method(typeof(DebugState), nameof(DebugState.PauseRequested));
    internal static readonly MethodInfo Pausing = Method(typeof(DebugState), nameof(DebugState.Pausing));
    internal static readonly MethodInfo Stopping = Method(typeof(DebugState), nameof(DebugState.Stopping));
    internal static readonly MethodInfo Pause = Method(typeof(DebugState), nameof(DebugState.Pause));
    internal static readonly MethodInfo Enter = Method(typeof(DebugState), nameof(DebugState.Enter));
    internal static readonly MethodInfo Leave = Method(typeof(DebugState), nameof(DebugState.Leave));

    // BlitzArrays
    internal static readonly MethodInfo ArrayIndex = Method(typeof(BlitzArrays), nameof(BlitzArrays.Index));
    internal static readonly MethodInfo ArrayVectorIndex = Method(typeof(BlitzArrays), nameof(BlitzArrays.VectorIndex));
    internal static readonly MethodInfo ArrayNewDefinition = Method(typeof(BlitzArrays), nameof(BlitzArrays.New));

    /// <summary>Array.Empty, open: what an array holds before its first Dim, and while a Dim evaluates its sizes.</summary>
    internal static readonly MethodInfo ArrayEmptyDefinition =
        typeof(Array).GetMethod(nameof(Array.Empty)) ?? throw new InvalidOperationException("Array.Empty not found");

    /// <summary><see cref="BlitzArrays.New{T}"/> for the element type.</summary>
    internal static MethodInfo NewArray(Type element) => ArrayNewDefinition.MakeGenericMethod(element);

    /// <summary>Array.Empty for the element type.</summary>
    internal static MethodInfo EmptyArray(Type element) => ArrayEmptyDefinition.MakeGenericMethod(element);

    // BlitzObjects
    internal static readonly MethodInfo ObjectDelete = Method(typeof(BlitzObjects), nameof(BlitzObjects.Delete));
    internal static readonly MethodInfo ObjectDeleteEach = Method(typeof(BlitzObjects), nameof(BlitzObjects.DeleteEach));
    internal static readonly MethodInfo ObjectInsert = Method(typeof(BlitzObjects), nameof(BlitzObjects.Insert));
    internal static readonly MethodInfo ObjectSame = Method(typeof(BlitzObjects), nameof(BlitzObjects.Same));
    internal static readonly MethodInfo ObjectHandle = Method(typeof(BlitzObjects), nameof(BlitzObjects.Handle));
    internal static readonly MethodInfo ObjectAddress = Method(typeof(BlitzObjects), nameof(BlitzObjects.Address));
    internal static readonly MethodInfo ObjectToText = Method(typeof(BlitzObjects), nameof(BlitzObjects.ToText), typeof(BlitzObject));

    internal static readonly MethodInfo ObjectLiveDefinition = Method(typeof(BlitzObjects), nameof(BlitzObjects.Live));
    internal static readonly MethodInfo ObjectNewDefinition = Method(typeof(BlitzObjects), nameof(BlitzObjects.New));
    internal static readonly MethodInfo ObjectFirstDefinition = Method(typeof(BlitzObjects), nameof(BlitzObjects.First));
    internal static readonly MethodInfo ObjectLastDefinition = Method(typeof(BlitzObjects), nameof(BlitzObjects.Last));
    internal static readonly MethodInfo ObjectAfterDefinition = Method(typeof(BlitzObjects), nameof(BlitzObjects.After));
    internal static readonly MethodInfo ObjectBeforeDefinition = Method(typeof(BlitzObjects), nameof(BlitzObjects.Before));
    internal static readonly MethodInfo ObjectEachNextDefinition = Method(typeof(BlitzObjects), nameof(BlitzObjects.EachNext));
    internal static readonly MethodInfo ObjectFromHandleDefinition = Method(typeof(BlitzObjects), nameof(BlitzObjects.FromHandle));

    /// <summary>The generic method of BlitzObjects called <paramref name="name"/> (Live, New, First, Last, After, Before,
    /// EachNext, FromHandle) for the emitted class <paramref name="type"/>.</summary>
    internal static MethodInfo ObjectGeneric(string name, Type type) => (name switch
    {
        "Live" => ObjectLiveDefinition,
        "New" => ObjectNewDefinition,
        "First" => ObjectFirstDefinition,
        "Last" => ObjectLastDefinition,
        "After" => ObjectAfterDefinition,
        "Before" => ObjectBeforeDefinition,
        "EachNext" => ObjectEachNextDefinition,
        "FromHandle" => ObjectFromHandleDefinition,
        _ => throw new ArgumentException($"BlitzObjects.{name} is not a generic method the trees use", nameof(name)),
    }).MakeGenericMethod(type);

    // BlitzMath: where an operator, Abs, Sgn or ^ differs from the plain CLR one (internal: printed code has a PrintedCode forwarder for each)
    internal static readonly MethodInfo IntDivide = Public(typeof(BlitzMath), nameof(BlitzMath.Divide), typeof(int), typeof(int));
    internal static readonly MethodInfo IntModulo = Public(typeof(BlitzMath), nameof(BlitzMath.Modulo), typeof(int), typeof(int));
    internal static readonly MethodInfo FloatPow = Public(typeof(BlitzMath), nameof(BlitzMath.Pow), typeof(float), typeof(float));
    internal static readonly MethodInfo IntAbs = Public(typeof(BlitzMath), nameof(BlitzMath.Abs), typeof(int));
    internal static readonly MethodInfo FloatAbs = Public(typeof(BlitzMath), nameof(BlitzMath.Abs), typeof(float));
    internal static readonly MethodInfo IntSgn = Public(typeof(BlitzMath), nameof(BlitzMath.Sgn), typeof(int));
    internal static readonly MethodInfo FloatSgn = Public(typeof(BlitzMath), nameof(BlitzMath.Sgn), typeof(float));
    internal static readonly MethodInfo FloatEqual = Public(typeof(BlitzMath), nameof(BlitzMath.FloatEqual), typeof(float), typeof(float));
    internal static readonly MethodInfo FloatNotEqual = Public(typeof(BlitzMath), nameof(BlitzMath.FloatNotEqual), typeof(float), typeof(float));

    // BlitzData
    internal static readonly MethodInfo DataRestore = Public(typeof(BlitzData), nameof(BlitzData.Restore));
    static readonly MethodInfo dataReadInt = Public(typeof(BlitzData), nameof(BlitzData.ReadInt));
    static readonly MethodInfo dataReadFloat = Public(typeof(BlitzData), nameof(BlitzData.ReadFloat));
    static readonly MethodInfo dataReadString = Public(typeof(BlitzData), nameof(BlitzData.ReadString));

    /// <summary>The Read method for a value of the kind (int, float or string).</summary>
    internal static MethodInfo DataRead(BlitzKind kind) => kind switch
    {
        BlitzKind.Int => dataReadInt,
        BlitzKind.Float => dataReadFloat,
        _ => dataReadString,
    };

    static FieldInfo Field(string name) =>
        typeof(ProgramState).GetField(name, Internal) ?? throw new InvalidOperationException($"ProgramState.{name} not found");

    static MethodInfo Method(Type type, string name, params Type[] parameters) =>
        (parameters.Length == 0 ? type.GetMethod(name, Internal) : type.GetMethod(name, Internal, parameters))
        ?? throw new InvalidOperationException($"{type.Name}.{name} not found");

    static MethodInfo Public(Type type, string name, params Type[] parameters) =>
        (parameters.Length == 0 ? type.GetMethod(name) : type.GetMethod(name, parameters)) ?? throw new InvalidOperationException($"{type.Name}.{name} not found");
}
