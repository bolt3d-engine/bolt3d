using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>What C# printed from a Blitz program calls. Printed code lives in its own assembly and may use only public
/// members, but the runtime's own classes are internal: this one public class forwards to them, one line per member,
/// each inlined so that a printed program costs what the expression trees do. It is hidden from completion because
/// nobody writes against it; <see cref="Targets"/> says which member stands for which runtime method, so that a test can
/// see that the printer has a way to call everything a tree can.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class PrintedCode
{
    // ----- state -----

    /// <summary>The id of the statement that runs now (<c>ProgramState.Statement</c>): printed code stores each statement's id here.</summary>
    public static ref int Statement
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => ref ProgramState.Statement;
    }

    /// <summary>The runtime of the running program, which commands that take one are given.</summary>
    public static BlitzRuntime Runtime
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => ProgramState.Runtime!;
    }

    /// <summary>A volatile write of <see cref="Statement"/> to itself. Printed before <c>return</c> in a function that checks
    /// the stack, so that the call before it is never a tail call, which would reuse the frame the check measures.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void KeepFrame() => Volatile.Write(ref ProgramState.Statement, ProgramState.Statement);

    // ----- stack -----

    /// <summary>Whether enough machine stack is left for a call (<c>RuntimeHelpers.TryEnsureSufficientExecutionStack</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool HasStack() => RuntimeHelpers.TryEnsureSufficientExecutionStack();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool HasStackFor(int bytes) => ProgramState.HasStackFor(bytes);

    /// <summary>The error of unbounded recursion: "Stack overflow!".</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static BlitzRuntimeException StackOverflow() => ProgramState.StackOverflow();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void PushReturn(int site) => ProgramState.PushReturn(site);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int PopReturn() => ProgramState.PopReturn();

    // ----- objects -----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Live<T>(T? obj) where T : BlitzObject => BlitzObjects.Live(obj);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T NewObject<T>(BlitzObjectList list, T obj) where T : BlitzObject => BlitzObjects.New(list, obj);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Delete(BlitzObject? obj) => BlitzObjects.Delete(obj);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void DeleteEach(BlitzObjectList list) => BlitzObjects.DeleteEach(list);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T? First<T>(BlitzObjectList list) where T : BlitzObject => BlitzObjects.First<T>(list);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T? Last<T>(BlitzObjectList list) where T : BlitzObject => BlitzObjects.Last<T>(list);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T? After<T>(T? obj) where T : BlitzObject => BlitzObjects.After(obj);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T? Before<T>(T? obj) where T : BlitzObject => BlitzObjects.Before(obj);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T? EachNext<T>(T? current) where T : BlitzObject => BlitzObjects.EachNext(current);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Insert(BlitzObject? a, BlitzObject? b, bool before) => BlitzObjects.Insert(a, b, before);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Same(BlitzObject? a, BlitzObject? b) => BlitzObjects.Same(a, b);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Handle(BlitzObject? obj) => BlitzObjects.Handle(obj);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T? FromHandle<T>(BlitzObjectList list, int handle) where T : BlitzObject => BlitzObjects.FromHandle<T>(list, handle);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Address(BlitzObject? obj) => BlitzObjects.Address(obj);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string ToText(BlitzObject? obj) => BlitzObjects.ToText(obj);

    // ----- arrays -----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T[] NewArray<T>(int length) => BlitzArrays.New<T>(length);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Index(int index, int bound) => BlitzArrays.Index(index, bound);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int VectorIndex(int index, int length) => BlitzArrays.VectorIndex(index, length);

    // ----- arithmetic -----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Divide(int x, int y) => BlitzMath.Divide(x, y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Modulo(int x, int y) => BlitzMath.Modulo(x, y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Abs(int n) => BlitzMath.Abs(n);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Abs(float n) => BlitzMath.Abs(n);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Sgn(int n) => BlitzMath.Sgn(n);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Sgn(float n) => BlitzMath.Sgn(n);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool FloatEqual(float x, float y) => BlitzMath.FloatEqual(x, y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool FloatNotEqual(float x, float y) => BlitzMath.FloatNotEqual(x, y);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Pow(float x, float y) => BlitzMath.Pow(x, y);

    // ----- debug mode (the test suites run printed code in debug mode; an exported program never does) -----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Enter(int scope) => DebugState.Enter(scope);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Leave() => DebugState.Leave();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool PauseRequested() => DebugState.PauseRequested();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Pausing() => DebugState.Pausing();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Stopping() => DebugState.Stopping();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Pause(object[] locals, int scope) => DebugState.Pause(locals, scope);

    // ----- values -----

    /// <summary>Raises a Blitz runtime error where an expression is wanted (a constant that cannot be divided, say).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Fail<T>(string message) => throw new BlitzRuntimeException(message);

    /// <summary>Sets the statement id after a call that may have run other statements, then gives the call's value, so
    /// that an error later in the same statement is reported at this one.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T At<T>(T value, int statement)
    {
        ProgramState.Statement = statement;
        return value;
    }

    // ----- what stands for what -----

    /// <summary>For each runtime method a tree may call (those <see cref="RuntimeMembers"/> lists), the name of the member
    /// of this class that stands for it, with the same parameters. The key of a generic method is the open generic
    /// definition: the trees call constructed methods, so look up <c>method.IsGenericMethod ?
    /// method.GetGenericMethodDefinition() : method</c>.</summary>
    internal static IReadOnlyDictionary<MethodInfo, string> Targets { get; } = new Dictionary<MethodInfo, string>
    {
        [RuntimeMembers.HasStack] = nameof(HasStack),
        [RuntimeMembers.HasStackFor] = nameof(HasStackFor),
        [RuntimeMembers.StackOverflow] = nameof(StackOverflow),
        [RuntimeMembers.PushReturn] = nameof(PushReturn),
        [RuntimeMembers.PopReturn] = nameof(PopReturn),
        [RuntimeMembers.PauseRequested] = nameof(PauseRequested),
        [RuntimeMembers.Pausing] = nameof(Pausing),
        [RuntimeMembers.Stopping] = nameof(Stopping),
        [RuntimeMembers.Pause] = nameof(Pause),
        [RuntimeMembers.Enter] = nameof(Enter),
        [RuntimeMembers.Leave] = nameof(Leave),
        [RuntimeMembers.ArrayIndex] = nameof(Index),
        [RuntimeMembers.ArrayVectorIndex] = nameof(VectorIndex),
        [RuntimeMembers.ArrayNewDefinition] = nameof(NewArray),
        [RuntimeMembers.ObjectDelete] = nameof(Delete),
        [RuntimeMembers.ObjectDeleteEach] = nameof(DeleteEach),
        [RuntimeMembers.ObjectInsert] = nameof(Insert),
        [RuntimeMembers.ObjectSame] = nameof(Same),
        [RuntimeMembers.ObjectHandle] = nameof(Handle),
        [RuntimeMembers.ObjectAddress] = nameof(Address),
        [RuntimeMembers.ObjectToText] = nameof(ToText),
        [RuntimeMembers.ObjectLiveDefinition] = nameof(Live),
        [RuntimeMembers.ObjectNewDefinition] = nameof(NewObject),
        [RuntimeMembers.ObjectFirstDefinition] = nameof(First),
        [RuntimeMembers.ObjectLastDefinition] = nameof(Last),
        [RuntimeMembers.ObjectAfterDefinition] = nameof(After),
        [RuntimeMembers.ObjectBeforeDefinition] = nameof(Before),
        [RuntimeMembers.ObjectEachNextDefinition] = nameof(EachNext),
        [RuntimeMembers.ObjectFromHandleDefinition] = nameof(FromHandle),
        [RuntimeMembers.IntDivide] = nameof(Divide),
        [RuntimeMembers.IntModulo] = nameof(Modulo),
        [RuntimeMembers.FloatPow] = nameof(Pow),
        [RuntimeMembers.IntAbs] = nameof(Abs),
        [RuntimeMembers.FloatAbs] = nameof(Abs),
        [RuntimeMembers.IntSgn] = nameof(Sgn),
        [RuntimeMembers.FloatSgn] = nameof(Sgn),
        [RuntimeMembers.FloatEqual] = nameof(FloatEqual),
        [RuntimeMembers.FloatNotEqual] = nameof(FloatNotEqual),
    };
}
