using System.Globalization;
using System.Numerics;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>Records exceptions a model format let escape (<see cref="ModelLoader.UnexpectedFailure"/>) while it is
/// alive, so a hostile-input test can tell a clean refusal (the format's own checks) from a crash turned into null.
/// Use as <c>using var failures = new LoaderFailures();</c> in the test method itself.</summary>
internal sealed class LoaderFailures : IDisposable
{
    readonly List<Exception> _seen = [];
    readonly Action<Exception>? _before;

    public LoaderFailures()
    {
        _before = ModelLoader.UnexpectedFailure;
        ModelLoader.UnexpectedFailure = e => { lock (_seen) _seen.Add(e); };
    }

    public void AssertNone()
    {
        lock (_seen)
            Assert.True(_seen.Count == 0, "a loader failed by exception:\n" + string.Join("\n", _seen));
    }

    /// <summary>As <see cref="AssertNone()"/>, the message starting with what was loaded (<paramref name="what"/>),
    /// for a test that checks after each of many loads.</summary>
    public void AssertNone(string what)
    {
        lock (_seen)
            Assert.True(_seen.Count == 0, what + ": a loader failed by exception:\n" + string.Join("\n", _seen));
    }

    public void Dispose() => ModelLoader.UnexpectedFailure = _before;
}

/// <summary>Records the sentences a model format reported when it refused a file (<see cref="ModelLoader.Problem"/>)
/// while it is alive. Use as <c>using var problems = new LoaderProblems();</c> in the test method itself.</summary>
internal sealed class LoaderProblems : IDisposable
{
    readonly List<string> _seen = [];
    readonly Action<string>? _before;

    public LoaderProblems()
    {
        _before = ModelLoader.Problem;
        ModelLoader.Problem = p => { lock (_seen) _seen.Add(p); };
    }

    public IReadOnlyList<string> Seen
    {
        get
        {
            lock (_seen) return [.. _seen];
        }
    }

    public void Dispose() => ModelLoader.Problem = _before;
}

/// <summary>How real Blitz3D prints a float (stdutil.cpp <c>ftoa</c>): a copy of Bolt.Blitz's
/// <c>BlitzConvert.ToString(float)</c> (confirmed on Blitz3D 1.98 there), so the loader tests can compare our numbers
/// with what Blitz3D printed exactly as printed.</summary>
internal static class BlitzText
{
    public static string Float(float value)
    {
        if (float.IsNaN(value)) return "NaN";
        if (float.IsInfinity(value)) return value > 0 ? "Infinity" : "-Infinity";
        if (value == 0) return "0.0";

        const int digits = 6;
        var (t, dec) = Ecvt(Math.Abs(value), digits);
        var sign = value < 0 ? "-" : "";

        if (dec <= -3 || dec > 8)
        {
            var exponent = dec - 1;
            return sign + t[0] + "." + t[1..].TrimEnd('0') + "e" + (exponent < 0 ? "-" : "+")
                + Math.Abs(exponent).ToString("000", CultureInfo.InvariantCulture);
        }

        if (dec <= 0)
        {
            t = "0." + new string('0', -dec) + t;
            dec = 1;
        }
        else if (dec < digits)
        {
            t = t[..dec] + "." + t[dec..];
        }
        else
        {
            t = t + new string('0', dec - digits) + ".0";
            dec += dec - digits;
        }

        int dp1 = dec + 1, p = t.Length;
        while (--p > dp1 && t[p] == '0') { }
        return sign + t[..(p + 1)];
    }

    static (string Digits, int Point) Ecvt(float value, int count)
    {
        var bits = BitConverter.SingleToUInt32Bits(value);
        var exponent = (int)((bits >> 23) & 0xFF);
        var mantissa = bits & 0x7FFFFF;
        if (exponent == 0) exponent = 1;
        else mantissa |= 0x800000;
        exponent -= 127 + 23;

        BigInteger n = mantissa;
        var scale = 0;
        if (exponent >= 0) n <<= exponent;
        else
        {
            n *= BigInteger.Pow(5, -exponent);
            scale = -exponent;
        }

        var all = n.ToString(CultureInfo.InvariantCulture);
        var point = all.Length - scale;
        if (all.Length <= count) return (all.PadRight(count, '0'), point);

        var kept = all[..count].ToCharArray();
        if (all[count] >= '5')
        {
            var i = count - 1;
            while (i >= 0 && kept[i] == '9') kept[i--] = '0';
            if (i >= 0) kept[i]++;
            else
            {
                kept[0] = '1';
                point++;
            }
        }
        return (new string(kept), point);
    }
}
