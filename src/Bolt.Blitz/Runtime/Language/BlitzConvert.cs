using System.Globalization;
using System.Numerics;

namespace Bolt.Blitz;

/// <summary>Blitz3D's conversions between int, float and string. Called from compiled code and from commands.
/// Behaviour confirmed on real Blitz3D 1.98 (tests in Conformance/BlitzConvertTests.cs).</summary>
public static class BlitzConvert
{
    /// <summary>stdutil.cpp itoa.</summary>
    public static string ToString(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>stdutil.cpp ftoa: six significant digits (_ecvt, which rounds a tie away from zero); e-notation through
    /// _gcvt ("1.e+008", "1.23e-004") when the decimal point falls at or before the third place after it, or more than
    /// eight places in; otherwise plain digits with at least one after the point and no other trailing zeros.</summary>
    public static string ToString(float value)
    {
        if (float.IsNaN(value)) return "NaN";
        if (float.IsInfinity(value)) return value > 0 ? "Infinity" : "-Infinity";
        if (value == 0) return "0.0"; // also -0.0: _ecvt reports no sign for it

        const int digits = 6;
        var (t, dec) = Ecvt(Math.Abs(value), digits);
        var sign = value < 0 ? "-" : "";

        if (dec <= -3 || dec > 8)
        {
            // _gcvt: mantissa without trailing zeros (but keeping the point), exponent with a sign and three digits.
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

        // Trim trailing zeros, keeping one digit after the point.
        int dp1 = dec + 1, p = t.Length;
        while (--p > dp1 && t[p] == '0') { }
        return sign + t[..(p + 1)];
    }

    /// <summary>The first <paramref name="count"/> significant decimal digits of a positive finite float, rounded half away
    /// from zero on its exact value, and the position of the decimal point relative to them (as _ecvt returns them).</summary>
    static (string Digits, int Point) Ecvt(float value, int count)
    {
        var bits = BitConverter.SingleToUInt32Bits(value);
        var exponent = (int)((bits >> 23) & 0xFF);
        var mantissa = bits & 0x7FFFFF;
        if (exponent == 0) exponent = 1; // denormal
        else mantissa |= 0x800000;
        exponent -= 127 + 23;

        // value = mantissa * 2^exponent, exactly = n / 10^scale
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
                kept[0] = '1'; // 999999.5 -> 100000, one place further
                point++;
            }
        }
        return (new string(kept), point);
    }

    /// <summary>The float to int conversion of compiled code (codegen_x86.cpp IR_CAST: fistp under the round-to-nearest
    /// control word that bbruntime_dll.cpp sets): halves round to even; NaN and values outside the int range give
    /// int.MinValue, the x87 "integer indefinite".</summary>
    public static int ToInt(float value)
    {
        if (!(value >= -2147483648f && value < 2147483648f)) return int.MinValue;
        return (int)MathF.Round(value, MidpointRounding.ToEven);
    }

    /// <summary>atoi (stdutil.cpp, the Microsoft C runtime): leading white space, an optional sign, then decimal digits up to
    /// the first other character; no digits gives 0, and the value wraps on overflow.</summary>
    public static int ToInt(string value)
    {
        var i = SkipSpace(value);
        var negative = false;
        if (i < value.Length && value[i] is '+' or '-') negative = value[i++] == '-';
        var n = 0;
        unchecked
        {
            for (; i < value.Length && char.IsAsciiDigit(value[i]); i++) n = n * 10 + (value[i] - '0');
            return negative ? -n : n;
        }
    }

    /// <summary>atof (stdutil.cpp, the Microsoft C runtime), then rounded to float: leading white space, an optional sign,
    /// digits with an optional point, and an optional exponent written with e, E, d or D. No hexadecimal, no "inf" or "nan";
    /// what cannot be read gives 0, and too large a value gives infinity.</summary>
    public static float ToFloat(string value)
    {
        var start = SkipSpace(value);
        var i = start;
        if (i < value.Length && value[i] is '+' or '-') i++;
        var digits = 0;
        for (; i < value.Length && char.IsAsciiDigit(value[i]); i++) digits++;
        if (i < value.Length && value[i] == '.')
            for (i++; i < value.Length && char.IsAsciiDigit(value[i]); i++) digits++;
        if (digits == 0) return 0f;

        var number = value[start..i];
        if (i < value.Length && value[i] is 'e' or 'E' or 'd' or 'D')
        {
            var j = i + 1;
            if (j < value.Length && value[j] is '+' or '-') j++;
            var expStart = j;
            while (j < value.Length && char.IsAsciiDigit(value[j])) j++;
            if (j > expStart) number += "e" + value[(i + 1)..j];
        }
        return (float)double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>C isspace in the "C" locale: space, tab, line feed, vertical tab, form feed, carriage return.</summary>
    static int SkipSpace(string value)
    {
        var i = 0;
        while (i < value.Length && value[i] is ' ' or (>= '\t' and <= '\r')) i++;
        return i;
    }
}
