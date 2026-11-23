using System.Globalization;

namespace Bolt.Blitz.Tests.Commands;

// Return values here were confirmed by running the same call on Blitz3D 1.98 (blitzcc.exe). The error cases are
// runtime errors in real Blitz3D; "parameter must be greater than 0" (Mid, Instr) was read from the 1.98 error dialog,
// the other texts ("parameter must be positive") come from bbstring.cpp. The length cap and its "Out of memory"
// message are this project's choice, not Blitz3D text.
public class StringCommandsTests
{
    static BlitzRuntime Make() => new(new TestHost(), new BlitzRunOptions());

    static void Fails(string message, Action call) =>
        Assert.Equal(message, Assert.Throws<BlitzRuntimeException>(call).BlitzMessage);

    const string NotPositive = "parameter must be positive";
    const string NotGreaterThanZero = "parameter must be greater than 0";

    [Fact] public void Left_and_Right()
    {
        Assert.Equal("he", StringCommands.Left("hello", 2));
        Assert.Equal("llo", StringCommands.Right("hello", 3));
        Assert.Equal("", StringCommands.Left("abc", 0));
        Assert.Equal("", StringCommands.Right("abc", 0));
        Assert.Equal("abc", StringCommands.Left("abc", 99));
        Assert.Equal("abc", StringCommands.Right("abc", 10));
        Assert.Equal("abc", StringCommands.Left("abc", int.MaxValue));
        Assert.Equal("abc", StringCommands.Right("abc", int.MaxValue));
        Assert.Equal("", StringCommands.Left("", 3));
        Assert.Equal("", StringCommands.Right("", 3));
    }

    [Fact] public void Left_and_Right_with_a_negative_count_are_runtime_errors()
    {
        Fails(NotPositive, () => StringCommands.Left("abc", -1));
        Fails(NotPositive, () => StringCommands.Right("abc", -1));
        Fails(NotPositive, () => StringCommands.Left("abc", int.MinValue));
    }

    [Fact] public void Mid()
    {
        Assert.Equal("ell", StringCommands.Mid("hello", 2, 3));
        Assert.Equal("ello", StringCommands.Mid("hello", 2));
        Assert.Equal("abc", StringCommands.Mid("abc", 1, 3));
        Assert.Equal("bc", StringCommands.Mid("abc", 2, 99));
        Assert.Equal("bc", StringCommands.Mid("abc", 2, int.MaxValue));
        Assert.Equal("", StringCommands.Mid("abc", 2, 0));
        Assert.Equal("bc", StringCommands.Mid("abc", 2, -5));      // a negative count means "to the end"
        Assert.Equal("", StringCommands.Mid("", 1));
    }

    [Fact] public void Mid_with_a_start_beyond_the_end_is_empty()
    {
        Assert.Equal("", StringCommands.Mid("abc", 4));
        Assert.Equal("", StringCommands.Mid("abc", 5));
        Assert.Equal("", StringCommands.Mid("abc", 4, 1));
        Assert.Equal("", StringCommands.Mid("abc", int.MaxValue));
    }

    [Fact] public void Mid_with_a_start_below_one_is_a_runtime_error()
    {
        Fails(NotGreaterThanZero, () => StringCommands.Mid("abc", 0));
        Fails(NotGreaterThanZero, () => StringCommands.Mid("abc", -1, 2));
    }

    [Fact] public void Instr()
    {
        Assert.Equal(3, StringCommands.Instr("hello", "l"));
        Assert.Equal(4, StringCommands.Instr("hello", "l", 4));
        Assert.Equal(0, StringCommands.Instr("hello", "z"));
        Assert.Equal(5, StringCommands.Instr("abcabc", "bc", 3));
        Assert.Equal(3, StringCommands.Instr("abc", "c", 3));
        Assert.Equal(0, StringCommands.Instr("abc", "c", 10));
        Assert.Equal(0, StringCommands.Instr("ab", "abc"));
        Assert.Equal(0, StringCommands.Instr("", "a"));
    }

    [Fact] public void Instr_of_an_empty_string_is_found_at_the_start_position_up_to_just_past_the_end()
    {
        Assert.Equal(1, StringCommands.Instr("abc", "", 1));
        Assert.Equal(3, StringCommands.Instr("abc", "", 3));
        Assert.Equal(4, StringCommands.Instr("abc", "", 4));
        Assert.Equal(0, StringCommands.Instr("abc", "", 5));
        Assert.Equal(0, StringCommands.Instr("abc", "", int.MaxValue));
        Assert.Equal(1, StringCommands.Instr("", "", 1));
    }

    [Fact] public void Instr_with_a_start_below_one_is_a_runtime_error()
    {
        Fails(NotGreaterThanZero, () => StringCommands.Instr("abc", "b", 0));
        Fails(NotGreaterThanZero, () => StringCommands.Instr("abc", "b", -1));
    }

    [Fact] public void Replace()
    {
        Assert.Equal("a--b--c", StringCommands.Replace("aXbXc", "X", "--"));
        Assert.Equal("abc", StringCommands.Replace("aXbXc", "X", ""));
        Assert.Equal("abc", StringCommands.Replace("abc", "z", "X"));
        Assert.Equal("aa", StringCommands.Replace("aaa", "aa", "a"));
        Assert.Equal("aaaaaa", StringCommands.Replace("aaa", "a", "aa"));
        Assert.Equal("abbabb", StringCommands.Replace("abab", "b", "bb"));   // the replacement is not searched again
        Assert.Equal("xbax", StringCommands.Replace("xaaax", "aa", "b"));
        Assert.Equal("", StringCommands.Replace("abcabc", "abc", ""));
        Assert.Equal("", StringCommands.Replace("", "a", "b"));
        Assert.Equal("", StringCommands.Replace("", "", "X"));
    }

    // Real Blitz3D never returns from Replace("abc", "", "X") (the C++ loop grows the string for ever, the program
    // hangs), so there is no value to match; leaving the text unchanged avoids both a hang and an exception.
    [Fact] public void Replace_with_an_empty_search_leaves_the_text_unchanged()
    {
        Assert.Equal("abc", StringCommands.Replace("abc", "", "X"));
        Assert.Equal("abc", StringCommands.Replace("abc", "", ""));
    }

    [Fact] public void Upper_and_Lower_change_only_ASCII_letters()
    {
        Assert.Equal("ABCXYZ-äÿé", StringCommands.Upper("abcXYZ-äÿé"));
        Assert.Equal("abcxyz-ÄÉ", StringCommands.Lower("ABCxyz-ÄÉ"));
        Assert.Equal("", StringCommands.Upper(""));
    }

    [Fact] public void Trim_removes_everything_that_is_not_a_visible_ASCII_character()
    {
        Assert.Equal("a b", StringCommands.Trim("  a b  "));
        Assert.Equal("a", StringCommands.Trim("\t\n\r\v\f a \t"));
        Assert.Equal("a", StringCommands.Trim("\u0001a\u007f \0"));
        Assert.Equal("a", StringCommands.Trim(" a "));
        Assert.Equal("aéb", StringCommands.Trim(" éaébé "));   // 128..255 count as blanks at the ends only
        Assert.Equal("~a!", StringCommands.Trim("~a!"));
        Assert.Equal("!~", StringCommands.Trim("!~ "));
        Assert.Equal("", StringCommands.Trim("   "));
        Assert.Equal("", StringCommands.Trim(""));
    }

    [Fact] public void LSet_and_RSet_pad_with_spaces_or_cut()
    {
        Assert.Equal("ab  ", StringCommands.LSet("ab", 4));
        Assert.Equal("  ab", StringCommands.RSet("ab", 4));
        Assert.Equal("abc", StringCommands.LSet("abcdef", 3));   // keeps the start
        Assert.Equal("def", StringCommands.RSet("abcdef", 3));   // keeps the end
        Assert.Equal("", StringCommands.LSet("abc", 0));
        Assert.Equal("", StringCommands.RSet("abc", 0));
        Assert.Equal("  ", StringCommands.LSet("", 2));
        Assert.Equal("  ", StringCommands.RSet("", 2));
    }

    [Fact] public void LSet_and_RSet_with_a_negative_size_are_runtime_errors()
    {
        Fails(NotPositive, () => StringCommands.LSet("abc", -1));
        Fails(NotPositive, () => StringCommands.RSet("abc", -1));
    }

    [Fact] public void Chr_keeps_the_low_byte()
    {
        Assert.Equal("A", StringCommands.Chr(65));
        Assert.Equal(200, StringCommands.Chr(200)[0]);
        Assert.Equal(0, StringCommands.Chr(0)[0]);
        Assert.Equal(255, StringCommands.Chr(255)[0]);
        Assert.Equal(0, StringCommands.Chr(256)[0]);
        Assert.Equal(1, StringCommands.Chr(257)[0]);
        Assert.Equal(255, StringCommands.Chr(-1)[0]);
        Assert.Equal(65, StringCommands.Chr(321)[0]);
        Assert.Single(StringCommands.Chr(int.MinValue + 1));
    }

    [Fact] public void Asc_is_the_first_character_or_minus_one()
    {
        Assert.Equal(65, StringCommands.Asc("A"));
        Assert.Equal(-1, StringCommands.Asc(""));
        Assert.Equal(200, StringCommands.Asc("È"));
        Assert.Equal(255, StringCommands.Asc("ÿ"));
        Assert.Equal(128, StringCommands.Asc("\u0080"));
        Assert.Equal(66, StringCommands.Asc("BC"));
        Assert.Equal(0, StringCommands.Asc("\0"));
    }

    [Fact] public void Len()
    {
        Assert.Equal(0, StringCommands.Len(""));
        Assert.Equal(3, StringCommands.Len("abc"));
        Assert.Equal(1, StringCommands.Len("\0"));
    }

    [Fact] public void Hex_is_eight_digits_of_the_32_bit_pattern()
    {
        Assert.Equal("000000FF", StringCommands.Hex(255));
        Assert.Equal("00000000", StringCommands.Hex(0));
        Assert.Equal("FFFFFFFF", StringCommands.Hex(-1));
        Assert.Equal("FFFFFF01", StringCommands.Hex(-255));
        Assert.Equal("80000000", StringCommands.Hex(int.MinValue));
        Assert.Equal("7FFFFFFF", StringCommands.Hex(int.MaxValue));
    }

    [Fact] public void Bin_is_32_digits_of_the_32_bit_pattern()
    {
        Assert.Equal(32, StringCommands.Bin(5).Length);
        Assert.EndsWith("101", StringCommands.Bin(5));
        Assert.Equal(new string('0', 29) + "101", StringCommands.Bin(5));
        Assert.Equal(new string('0', 32), StringCommands.Bin(0));
        Assert.Equal(new string('1', 32), StringCommands.Bin(-1));
        Assert.Equal(new string('1', 31) + "0", StringCommands.Bin(-2));
        Assert.Equal("1" + new string('0', 31), StringCommands.Bin(int.MinValue));
    }

    [Fact] public void String_repeats()
    {
        Assert.Equal("ababab", StringCommands.String("ab", 3));
        Assert.Equal("ab", StringCommands.String("ab", 1));
        Assert.Equal("", StringCommands.String("ab", 0));
        Assert.Equal("", StringCommands.String("ab", -1));        // no error: the C++ loop just does not run
        Assert.Equal("", StringCommands.String("", 5));
    }

    [Fact] public void Absurd_lengths_are_a_Blitz_error_not_a_CLR_exception()
    {
        Fails("Out of memory", () => StringCommands.String("ab", int.MaxValue));
        Fails("Out of memory", () => StringCommands.LSet("a", int.MaxValue));
        Fails("Out of memory", () => StringCommands.RSet("a", int.MaxValue));
    }

    [Fact] public void Replace_whose_result_would_pass_the_cap_is_a_Blitz_error()
    {
        var text = new string('a', 1_000_000);
        var replacement = new string('b', 300);               // 1M matches x 299 extra characters is about 299M
        Fails("Out of memory", () => StringCommands.Replace(text, "a", replacement));
        Assert.Equal(1_000_000, StringCommands.Replace(text, "a", "b").Length);
    }

    [Fact] public void CurrentDate_and_CurrentTime_read_the_runtime_clock()
    {
        var runtime = Make();
        runtime.State<ClockState>().Now = () => new DateTime(2026, 3, 7, 9, 5, 2);
        Assert.Equal("07 Mar 2026", StringCommands.CurrentDate(runtime));
        Assert.Equal("09:05:02", StringCommands.CurrentTime(runtime));
        runtime.State<ClockState>().Now = () => new DateTime(2026, 11, 23, 22, 37, 42);
        Assert.Equal("23 Nov 2026", StringCommands.CurrentDate(runtime));   // Blitz3D 1.98 printed "23 Nov 2026" / "22:37:42"
        Assert.Equal("22:37:42", StringCommands.CurrentTime(runtime));
    }

    [Fact] public void CurrentDate_uses_English_month_names_whatever_the_culture()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var runtime = Make();
            runtime.State<ClockState>().Now = () => new DateTime(2026, 3, 7, 9, 5, 2);
            Assert.Equal("07 Mar 2026", StringCommands.CurrentDate(runtime));
        }
        finally { CultureInfo.CurrentCulture = old; }
    }
}
