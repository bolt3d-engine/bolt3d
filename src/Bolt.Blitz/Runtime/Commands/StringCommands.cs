using System.Globalization;
using System.Text;

namespace Bolt.Blitz;

/// <summary>The clock CurrentDate and CurrentTime read, one per run, so tests can fix it.</summary>
internal sealed class ClockState
{
    public Func<DateTime> Now = () => DateTime.Now;
}

/// <summary>
/// The string commands of bbstring.cpp. Strings hold characters 0-255 and are never null; the C++ works on bytes with
/// the C locale, so case changes and Trim look at ASCII only.
/// </summary>
[BlitzCommands]
public static class StringCommands
{
    static void RequirePositive(int n)
    {
        if (n < 0) throw new BlitzRuntimeException("parameter must be positive");
    }

    static void RequireGreaterThanZero(int n)
    {
        if (n <= 0) throw new BlitzRuntimeException("parameter must be greater than 0");
    }

    // This project's choice, not Blitz3D's: the longest string these commands will build. Real Blitz3D would run out
    // of memory somewhere; the CLR would throw an exception that is not ours. The "Out of memory" text is ours too.
    internal const long MaxLength = 256L * 1024 * 1024;

    static void RequireFits(long length)
    {
        if (length > MaxLength) throw new BlitzRuntimeException("Out of memory");
    }

    [BlitzCommand] public static string String(string @string, int repeat)
    {
        if (repeat <= 0 || @string.Length == 0) return "";
        RequireFits((long)@string.Length * repeat);
        try
        {
            var text = new StringBuilder(@string.Length * repeat);
            for (var i = 0; i < repeat; i++) text.Append(@string);
            return text.ToString();
        }
        catch (OutOfMemoryException)
        {
            throw new BlitzRuntimeException("Out of memory");
        }
    }

    [BlitzCommand] public static string Left(string @string, int count)
    {
        RequirePositive(count);
        return count >= @string.Length ? @string : @string[..count];
    }

    [BlitzCommand] public static string Right(string @string, int count)
    {
        RequirePositive(count);
        return count >= @string.Length ? @string : @string[(@string.Length - count)..];
    }

    [BlitzCommand] public static string Replace(string @string, string from, string to)
    {
        // Blitz3D loops for ever on an empty search text; return the text as it is instead.
        if (from.Length == 0) return @string;
        long matches = 0;
        for (var at = @string.IndexOf(from, StringComparison.Ordinal); at >= 0;
             at = @string.IndexOf(from, at + from.Length, StringComparison.Ordinal))
            matches++;
        RequireFits(@string.Length + matches * ((long)to.Length - from.Length));
        try
        {
            return matches == 0 ? @string : @string.Replace(from, to, StringComparison.Ordinal);
        }
        catch (OutOfMemoryException)
        {
            throw new BlitzRuntimeException("Out of memory");
        }
    }

    [BlitzCommand] public static int Instr(string @string, string find, int from = 1)
    {
        RequireGreaterThanZero(from);
        var start = from - 1;
        if (start > @string.Length) return 0;
        var index = @string.IndexOf(find, start, StringComparison.Ordinal);
        return index < 0 ? 0 : index + 1;
    }

    [BlitzCommand] public static string Mid(string @string, int start, int count = -1)
    {
        RequireGreaterThanZero(start);
        var offset = Math.Min(start - 1, @string.Length);
        var available = @string.Length - offset;
        return count < 0 || count >= available ? @string[offset..] : @string.Substring(offset, count);
    }

    [BlitzCommand] public static string Upper(string @string) =>
        string.Create(@string.Length, @string, (span, s) =>
        {
            for (var i = 0; i < s.Length; i++) span[i] = s[i] is >= 'a' and <= 'z' ? (char)(s[i] - 32) : s[i];
        });

    [BlitzCommand] public static string Lower(string @string) =>
        string.Create(@string.Length, @string, (span, s) =>
        {
            for (var i = 0; i < s.Length; i++) span[i] = s[i] is >= 'A' and <= 'Z' ? (char)(s[i] + 32) : s[i];
        });

    /// <summary>isgraph in the C locale: the visible ASCII characters, '!' to '~'.</summary>
    static bool IsGraph(char c) => c is >= '!' and <= '~';

    [BlitzCommand] public static string Trim(string @string)
    {
        var start = 0;
        var end = @string.Length;
        while (start < end && !IsGraph(@string[start])) start++;
        while (end > start && !IsGraph(@string[end - 1])) end--;
        return @string[start..end];
    }

    [BlitzCommand] public static string LSet(string @string, int size)
    {
        RequirePositive(size);
        RequireFits(size);
        try
        {
            return @string.Length > size ? @string[..size] : @string.PadRight(size);
        }
        catch (OutOfMemoryException)
        {
            throw new BlitzRuntimeException("Out of memory");
        }
    }

    [BlitzCommand] public static string RSet(string @string, int size)
    {
        RequirePositive(size);
        RequireFits(size);
        try
        {
            return @string.Length > size ? @string[(@string.Length - size)..] : @string.PadLeft(size);
        }
        catch (OutOfMemoryException)
        {
            throw new BlitzRuntimeException("Out of memory");
        }
    }

    [BlitzCommand] public static string Chr(int ascii) => ((char)(byte)ascii).ToString();

    [BlitzCommand] public static int Asc(string @string) => @string.Length == 0 ? -1 : @string[0] & 255;

    [BlitzCommand] public static int Len(string @string) => @string.Length;

    [BlitzCommand] public static string Hex(int value) => ((uint)value).ToString("X8", CultureInfo.InvariantCulture);

    [BlitzCommand] public static string Bin(int value) => Convert.ToString(value, 2).PadLeft(32, '0');

    [BlitzCommand] public static string CurrentDate(BlitzRuntime runtime) =>
        runtime.State<ClockState>().Now().ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    [BlitzCommand] public static string CurrentTime(BlitzRuntime runtime) =>
        runtime.State<ClockState>().Now().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
}
