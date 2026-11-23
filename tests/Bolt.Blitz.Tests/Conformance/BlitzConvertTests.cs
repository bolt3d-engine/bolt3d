namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Every expected value here was printed by real Blitz3D 1.98 (the oracle, tools/BlitzOracle), run on 2026-11-23.
/// The rules come from stdutil/stdutil.cpp (ftoa, atoi, atof) and compiler/codegen_x86/codegen_x86.cpp (IR_CAST is fistp
/// under the round-to-nearest control word set in bbruntime_dll/bbruntime_dll.cpp); where Blitz3D and the source could
/// differ, Blitz3D's output was used.</summary>
public class BlitzConvertTests
{
    // ----- float to string (stdutil.cpp ftoa: _ecvt to 6 digits, e-notation through _gcvt when the decimal point
    // position is <= -3 or > 8) -----

    /// <summary>Bits of the float, then what <c>Print</c> showed. Bits were read back in Blitz3D with PokeFloat/PeekInt;
    /// the comment is the Blitz expression that produced the value.</summary>
    [Theory]
    [InlineData(0x00000000u, "0.0")] // 0.0
    [InlineData(0x80000000u, "0.0")] // -z (z# = 0): negative zero prints without a sign
    [InlineData(0x3F800000u, "1.0")] // 1.0
    [InlineData(0x40600000u, "3.5")] // 3.5
    [InlineData(0xBE800000u, "-0.25")] // -0.25
    [InlineData(0x3EAAAAABu, "0.333333")] // one# / 3
    [InlineData(0x3F2AAAABu, "0.666667")] // 2.0 / 3
    [InlineData(0x3E124925u, "0.142857")] // one# / 7
    [InlineData(0x3DCCCCCDu, "0.1")] // 0.1
    [InlineData(0x3F000000u, "0.5")] // 0.5
    [InlineData(0x42C80000u, "100.0")] // 100.0
    [InlineData(0x47C35000u, "100000.0")] // 100000.0
    [InlineData(0x47F12000u, "123456.0")] // 123456.0
    [InlineData(0x497423F0u, "999999.0")] // 999999.0
    [InlineData(0x497423F8u, "1000000.0")] // 999999.5: rounds up to 7 digits
    [InlineData(0x49742400u, "1000000.0")] // 1000000.0
    [InlineData(0x4996B428u, "1234570.0")] // 1234565.0: an exact tie rounds away from zero
    [InlineData(0x4996B438u, "1234570.0")] // 1234567.0
    [InlineData(0x4B18967Fu, "10000000.0")] // 9999999.0
    [InlineData(0x4B189680u, "10000000.0")] // 10000000.0
    [InlineData(0x4B3C614Eu, "12345700.0")] // 12345678.0
    [InlineData(0x4B800000u, "16777200.0")] // 16777216.0
    [InlineData(0x4CBEBC20u, "1.e+008")] // 100000000.0 (also 99999999.0, the same float)
    [InlineData(0x4CEB79A3u, "1.23457e+008")] // 123456789.0
    [InlineData(0xCCBEBC20u, "-1.e+008")] // -100000000.0
    [InlineData(0x4F800000u, "4.29497e+009")] // 65536.0 * 65536.0
    [InlineData(0x60AD78ECu, "1.e+020")] // 10.0 ^ 20
    [InlineData(0x7F7FC99Eu, "3.4e+038")] // 3.4 * 10.0 ^ 38
    [InlineData(0x3A83126Fu, "0.001")] // 0.001
    [InlineData(0x3AA137F4u, "0.00123")] // 0.00123
    [InlineData(0x3A03126Fu, "5.e-004")] // 0.0005
    [InlineData(0x38D1B717u, "1.e-004")] // 0.0001
    [InlineData(0x3900F990u, "1.23e-004")] // 0.000123
    [InlineData(0x39AEC33Fu, "3.33333e-004")] // 0.001 / 3
    [InlineData(0x3851B717u, "5.e-005")] // 0.00005
    [InlineData(0x3727C5ACu, "1.e-005")] // 0.00001
    [InlineData(0x377BA882u, "1.5e-005")] // 0.000015
    [InlineData(0x2EDBE6FFu, "1.e-010")] // 10.0 ^ -10
    [InlineData(0x006CE3EEu, "1.e-038")] // 10.0 ^ -38 (a denormal)
    [InlineData(0x00000001u, "1.4013e-045")] // 10.0 ^ -45, the smallest denormal
    [InlineData(0xC2F6E979u, "-123.456")] // -123.456
    [InlineData(0x9E3CE508u, "-1.e-020")] // -(10.0 ^ -20)
    [InlineData(0x7F800000u, "Infinity")] // one# / z#
    [InlineData(0xFF800000u, "-Infinity")] // -one# / z#
    [InlineData(0xFFC00000u, "NaN")] // z# / z#
    [InlineData(0x7FC00000u, "NaN")] // -(z# / z#)
    [InlineData(0x41480000u, "12.5")] // 12.5
    [InlineData(0x3D800000u, "0.0625")] // 0.0625
    [InlineData(0x3FA00000u, "1.25")] // 1.25
    [InlineData(0x402B3333u, "2.675")] // 2.675
    [InlineData(0x3E99999Au, "0.3")] // 0.3
    [InlineData(0x42055555u, "33.3333")] // 100.0 / 3
    [InlineData(0x4A4B7355u, "3333330.0")] // 10000000.0 / 3
    [InlineData(0x48A2C2ABu, "333333.0")] // 1000000.0 / 3
    [InlineData(0x47023555u, "33333.3")] // 100000.0 / 3
    [InlineData(0x40490FDBu, "3.14159")] // Pi
    public void Float_to_string(uint bits, string expected) =>
        Assert.Equal(expected, BlitzConvert.ToString(BitConverter.UInt32BitsToSingle(bits)));

    /// <summary>Exactly representable values whose 7th digit is a 5 (a tie): _ecvt rounds them away from zero.</summary>
    [Theory]
    [InlineData(-1234565f, "-1234570.0")]
    [InlineData(1234575f, "1234580.0")]
    [InlineData(100000.5f, "100001.0")]
    [InlineData(2.5f, "2.5")]
    public void Float_to_string_rounds_ties_away_from_zero(float value, string expected) =>
        Assert.Equal(expected, BlitzConvert.ToString(value));

    // ----- int to string (stdutil.cpp itoa) -----

    [Theory]
    [InlineData(0, "0")]
    [InlineData(7, "7")]
    [InlineData(-7, "-7")]
    [InlineData(int.MaxValue, "2147483647")]
    [InlineData(int.MinValue, "-2147483648")] // mn = $80000000 : Print mn
    public void Int_to_string(int value, string expected) =>
        Assert.Equal(expected, BlitzConvert.ToString(value));

    // ----- float to int: Int(x) and assignment i% = x# gave the same result for every value -----

    [Theory]
    [InlineData(2.5f, 2)]
    [InlineData(3.5f, 4)]
    [InlineData(-2.5f, -2)]
    [InlineData(-3.5f, -4)]
    [InlineData(0.5f, 0)]
    [InlineData(1.5f, 2)]
    [InlineData(-0.5f, 0)]
    [InlineData(2.4999f, 2)]
    [InlineData(2.5001f, 3)]
    [InlineData(0.49999997f, 0)]
    [InlineData(7.9f, 8)]
    [InlineData(-7.9f, -8)]
    [InlineData(1000000.5f, 1000000)]
    [InlineData(8388607.5f, 8388608)]
    [InlineData(2147483520f, 2147483520)] // the largest float below 2^31
    [InlineData(2147483647f, int.MinValue)] // that literal is the float 2^31: out of range
    [InlineData(-2147483648f, int.MinValue)]
    [InlineData(3e9f, int.MinValue)]
    [InlineData(-3e9f, int.MinValue)]
    [InlineData(float.PositiveInfinity, int.MinValue)]
    [InlineData(float.NegativeInfinity, int.MinValue)]
    [InlineData(float.NaN, int.MinValue)]
    [InlineData(0f, 0)]
    public void Float_to_int_rounds_half_to_even_and_gives_min_value_out_of_range(float value, int expected) =>
        Assert.Equal(expected, BlitzConvert.ToInt(value));

    // ----- string to int (atoi) and string to float (atof); i% = s$ and Int(s$) agreed for every string -----

    [Theory]
    [InlineData("12abc", 12, 12f)]
    [InlineData("abc", 0, 0f)]
    [InlineData("  7", 7, 7f)]
    [InlineData("\t7", 7, 7f)]
    [InlineData("\n8", 8, 8f)]
    [InlineData("\r8", 8, 8f)]
    [InlineData("\v8", 8, 8f)]
    [InlineData("\f8", 8, 8f)]
    [InlineData("-", 0, 0f)]
    [InlineData("+5", 5, 5f)]
    [InlineData("-5", -5, -5f)]
    [InlineData(" - 5", 0, 0f)]
    [InlineData("1e3", 1, 1000f)]
    [InlineData("1E3", 1, 1000f)]
    [InlineData("1d3", 1, 1000f)] // the Microsoft C runtime's atof also takes d as the exponent letter
    [InlineData("1e", 1, 1f)]
    [InlineData("1e+", 1, 1f)]
    [InlineData("1e-2", 1, 0.01f)]
    [InlineData(".5", 0, 0.5f)]
    [InlineData("-.5", 0, -0.5f)]
    [InlineData("5.", 5, 5f)]
    [InlineData("0x10", 0, 0f)]
    [InlineData("$10", 0, 0f)]
    [InlineData("%101", 0, 0f)]
    [InlineData("1.5.2", 1, 1.5f)]
    [InlineData("1.5x", 1, 1.5f)]
    [InlineData("3.7", 3, 3.7f)]
    [InlineData("-3.7", -3, -3.7f)]
    [InlineData("2147483647", 2147483647, 2147483647f)]
    [InlineData("2147483648", int.MinValue, 2147483648f)] // atoi wraps
    [InlineData("4294967296", 0, 4294967296f)]
    [InlineData("4294967297", 1, 4294967297f)]
    [InlineData("-2147483648", int.MinValue, -2147483648f)]
    [InlineData("-2147483649", 2147483647, -2147483649f)]
    [InlineData("99999999999999999999", 1661992959, 1e20f)]
    [InlineData("1e39", 1, float.PositiveInfinity)]
    [InlineData("-1e39", -1, float.NegativeInfinity)]
    [InlineData("1e-50", 1, 0f)]
    [InlineData("inf", 0, 0f)]
    [InlineData("nan", 0, 0f)]
    [InlineData("Infinity", 0, 0f)]
    [InlineData("", 0, 0f)]
    [InlineData("  ", 0, 0f)]
    [InlineData("007", 7, 7f)]
    [InlineData("12 34", 12, 12f)]
    [InlineData("16777217", 16777217, 16777216f)]
    [InlineData("0.1", 0, 0.1f)]
    [InlineData("1,5", 1, 1f)]
    [InlineData("  -12x", -12, -12f)]
    public void String_to_int_and_float(string text, int expectedInt, float expectedFloat)
    {
        Assert.Equal(expectedInt, BlitzConvert.ToInt(text));
        Assert.Equal(expectedFloat, BlitzConvert.ToFloat(text));
    }

    /// <summary>What Blitz3D printed for Float(s$), through ftoa, for the strings above whose float is not obvious.</summary>
    [Theory]
    [InlineData("2147483647", "2.14748e+009")]
    [InlineData("-2147483649", "-2.14748e+009")]
    [InlineData("99999999999999999999", "1.e+020")]
    [InlineData("16777217", "16777200.0")]
    [InlineData("1e-2", "0.01")]
    [InlineData("1e39", "Infinity")]
    public void String_to_float_prints_as_blitz3d_printed_it(string text, string printed) =>
        Assert.Equal(printed, BlitzConvert.ToString(BlitzConvert.ToFloat(text)));
}
