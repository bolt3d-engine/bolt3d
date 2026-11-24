namespace Bolt.Blitz;

/// <summary>Arithmetic that compiled code calls where Blitz3D differs from the plain CLR operator.</summary>
internal static class BlitzMath
{
    /// <summary>Int <c>/</c> (codegen_x86.cpp: idiv). Division by zero raises Blitz3D's message; int.MinValue / -1, where
    /// idiv faults with an overflow, raises what bbruntime_dll.cpp seTranslator reports for that fault.</summary>
    public static int Divide(int x, int y)
    {
        Check(x, y);
        return x / y;
    }

    /// <summary>Int <c>Mod</c> (basic.cpp _bbMod: C's %, with the sign of the dividend).</summary>
    public static int Modulo(int x, int y)
    {
        Check(x, y);
        return x % y;
    }

    static void Check(int x, int y)
    {
        if (y == 0) throw new BlitzRuntimeException("Integer divide by zero");
        if (y == -1 && x == int.MinValue) throw new BlitzRuntimeException("Unknown runtime exception");
    }

    /// <summary>basic.cpp _bbAbs: wraps, so Abs of int.MinValue is int.MinValue.</summary>
    public static int Abs(int n) => n >= 0 ? n : unchecked(-n);

    /// <summary>basic.cpp _bbFAbs.</summary>
    public static float Abs(float n) => n >= 0 ? n : -n;

    /// <summary>basic.cpp _bbSgn.</summary>
    public static int Sgn(int n) => n > 0 ? 1 : n < 0 ? -1 : 0;

    /// <summary>basic.cpp _bbFSgn as Blitz3D's build runs it: NaN gives -1 (confirmed on Blitz3D 1.98).</summary>
    public static float Sgn(float n) => n > 0 ? 1 : n == 0 ? 0 : -1;

    /// <summary>Float <c>=</c> as compiled code runs it (codegen_x86.cpp munchFPRelop, sete after fucompp): true also when
    /// either side is NaN.</summary>
    public static bool FloatEqual(float x, float y) => !(x < y || x > y);

    /// <summary>Float <c>&lt;&gt;</c>: false when either side is NaN.</summary>
    public static bool FloatNotEqual(float x, float y) => x < y || x > y;

    /// <summary>basic.cpp _bbFPow: computed in double, rounded to float.</summary>
    public static float Pow(float x, float y) => (float)Math.Pow(x, y);
}
