using System.Text;

namespace Bolt.Blitz.Tests.Commands;

// Every expected value here was confirmed by running the same program on Blitz3D 1.98 (through tools/BlitzOracle), except
// where a comment says it follows the C++ source or is a deliberate difference. The cases that differ from the real thing:
//  - handles are small counting integers here, not addresses;
//  - Blitz3D opens read-write files through the C stdio library, which silently loses a write that is followed by a read
//    without a seek in between; writes always reach the file here;
//  - ReadString with a length beyond the end of the file pads with zero bytes where Blitz3D pads with uninitialised memory;
//  - ReadDir lists the directory as it is when it is opened.
public sealed class FileCommandsTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "bolt-files-" + Guid.NewGuid().ToString("N"));
    readonly BlitzRuntime rt;

    public FileCommandsTests()
    {
        Directory.CreateDirectory(root);
        rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions { WorkingDirectory = root });
    }

    public void Dispose()
    {
        rt.Dispose();
        Directory.Delete(root, true);
    }

    /// <summary>The full path of a name under the test's folder; the name may use backslashes, as the programs do.</summary>
    string P(string name) => Path.Combine(root, name.Replace('\\', Path.DirectorySeparatorChar));
    byte[] Disk(string name) => File.ReadAllBytes(P(name));
    void Put(string name, params int[] bytes) => File.WriteAllBytes(P(name), bytes.Select(b => (byte)b).ToArray());
    void PutText(string name, string text) => File.WriteAllBytes(P(name), Encoding.Latin1.GetBytes(text));
    static byte[] B(params int[] bytes) => bytes.Select(b => (byte)b).ToArray();

    int Write(string name) => FileCommands.WriteFile(rt, name);
    int Read(string name) => FileCommands.ReadFile(rt, name);
    int Open(string name) => FileCommands.OpenFile(rt, name);
    void Close(int f) => FileCommands.CloseFile(rt, f);

    // ---- opening ----

    [Fact] public void Missing_files_open_as_0()
    {
        Assert.Equal(0, Read("nope.dat"));
        Assert.Equal(0, Open("nope.dat"));
        Assert.Equal(0, FileCommands.FileType(rt, "nope.dat"));            // OpenFile does not create it
    }

    [Fact] public void Unopenable_names_open_as_0()
    {
        Directory.CreateDirectory(P("dd"));
        Assert.Equal(0, Read("dd"));
        Assert.Equal(0, Write("dd"));
        Assert.Equal(0, Open("dd"));
        Assert.Equal(0, Read(""));
        Assert.Equal(0, Write(""));
        Assert.Equal(0, Write("a?b"));
        Assert.Equal(0, Read("a*b"));
        Assert.Equal(0, Write("a\0b"));
        Assert.Equal(0, Write("no\\such\\dir\\f.txt"));
    }

    [Fact] public void WriteFile_truncates_an_existing_file()
    {
        Put("t", 1, 2, 3);
        var f = Write("t");
        Assert.True(f > 0);
        Assert.Equal(0, FileCommands.FileSize(rt, "t"));
        Close(f);
        Assert.Empty(Disk("t"));
    }

    [Fact] public void Several_handles_can_read_one_file_and_a_reader_can_open_a_file_being_written()
    {
        Put("t", 65, 66);
        int f = Read("t"), g = Read("t");
        Assert.NotEqual(f, g);
        Assert.Equal(65, StreamCommands.ReadByte(rt, f));
        Assert.Equal(65, StreamCommands.ReadByte(rt, g));
        int w = Write("t");
        Assert.True(Read("t") > 0);
        Close(w);
    }

    // ---- writing and reading back ----

    [Fact] public void Values_round_trip_and_the_bytes_on_disk_are_little_endian()
    {
        var f = Write("a.dat");
        StreamCommands.WriteByte(rt, f, 65);
        StreamCommands.WriteByte(rt, f, 256 + 66);                         // only the low byte
        StreamCommands.WriteByte(rt, f, -1);
        StreamCommands.WriteShort(rt, f, 65536 + 0x4443);
        StreamCommands.WriteShort(rt, f, -2);
        StreamCommands.WriteInt(rt, f, 0x01020304);
        StreamCommands.WriteInt(rt, f, -2);
        StreamCommands.WriteFloat(rt, f, 1.5f);
        StreamCommands.WriteString(rt, f, "Hi\u00c8");
        StreamCommands.WriteLine(rt, f, "L\u00c8");
        StreamCommands.WriteLine(rt, f, "");
        StreamCommands.WriteString(rt, f, "");
        Assert.Equal(36, FileCommands.FilePos(rt, f));
        Close(f);

        Assert.Equal(B(65, 66, 255, 0x43, 0x44, 0xFE, 0xFF, 4, 3, 2, 1, 0xFE, 0xFF, 0xFF, 0xFF, 0, 0, 0xC0, 0x3F,
            3, 0, 0, 0, (byte)'H', (byte)'i', 200, (byte)'L', 200, 13, 10, 13, 10, 0, 0, 0, 0), Disk("a.dat"));
        Assert.Equal(36, FileCommands.FileSize(rt, "a.dat"));

        f = Read("a.dat");
        Assert.Equal(0, StreamCommands.Eof(rt, f));
        Assert.Equal(0, StreamCommands.ReadAvail(rt, f));                  // a file always reports 0 available
        Assert.Equal(65, StreamCommands.ReadByte(rt, f));
        Assert.Equal(66, StreamCommands.ReadByte(rt, f));
        Assert.Equal(255, StreamCommands.ReadByte(rt, f));
        Assert.Equal(0x4443, StreamCommands.ReadShort(rt, f));
        Assert.Equal(65534, StreamCommands.ReadShort(rt, f));              // shorts and bytes read back unsigned
        Assert.Equal(0x01020304, StreamCommands.ReadInt(rt, f));
        Assert.Equal(-2, StreamCommands.ReadInt(rt, f));
        Assert.Equal(1.5f, StreamCommands.ReadFloat(rt, f));
        Assert.Equal("Hi\u00c8", StreamCommands.ReadString(rt, f));
        Assert.Equal("L\u00c8", StreamCommands.ReadLine(rt, f));
        Assert.Equal("", StreamCommands.ReadLine(rt, f));
        Assert.Equal("", StreamCommands.ReadString(rt, f));
        Assert.Equal(36, FileCommands.FilePos(rt, f));
        Assert.Equal(1, StreamCommands.Eof(rt, f));
    }

    [Fact] public void A_character_200_is_the_single_byte_200()
    {
        var f = Write("c.dat");
        StreamCommands.WriteLine(rt, f, "\u00c8");
        StreamCommands.WriteString(rt, f, "\u00c8");
        Close(f);
        Assert.Equal(B(200, 13, 10, 1, 0, 0, 0, 200), Disk("c.dat"));
        f = Read("c.dat");
        Assert.Equal("\u00c8", StreamCommands.ReadLine(rt, f));
        Assert.Equal("\u00c8", StreamCommands.ReadString(rt, f));
    }

    [Fact] public void Float_bytes_are_the_IEEE_single()
    {
        var f = Write("f.dat");
        StreamCommands.WriteFloat(rt, f, -0.1f);
        Close(f);
        Assert.Equal(BitConverter.GetBytes(-0.1f), Disk("f.dat"));
        f = Read("f.dat");
        Assert.Equal(-0.1f, StreamCommands.ReadFloat(rt, f));
    }

    [Fact] public void Eof_is_false_until_the_last_byte_is_read()
    {
        Put("e", 1, 2);
        var f = Read("e");
        Assert.Equal(0, StreamCommands.Eof(rt, f));
        StreamCommands.ReadByte(rt, f);
        Assert.Equal(0, StreamCommands.Eof(rt, f));
        StreamCommands.ReadByte(rt, f);
        Assert.Equal(1, StreamCommands.Eof(rt, f));
        Put("empty");
        Assert.Equal(1, StreamCommands.Eof(rt, Read("empty")));
    }

    [Fact] public void Reading_past_the_end_returns_zero_or_empty_and_stays_put()
    {
        Put("e", 7);
        var f = Read("e");
        StreamCommands.ReadByte(rt, f);
        Assert.Equal(0, StreamCommands.ReadByte(rt, f));
        Assert.Equal(0, StreamCommands.ReadShort(rt, f));
        Assert.Equal(0, StreamCommands.ReadInt(rt, f));
        Assert.Equal(0f, StreamCommands.ReadFloat(rt, f));
        Assert.Equal("", StreamCommands.ReadString(rt, f));
        Assert.Equal("", StreamCommands.ReadLine(rt, f));
        Assert.Equal(1, StreamCommands.Eof(rt, f));
        Assert.Equal(1, FileCommands.FilePos(rt, f));
        Assert.Equal(0, StreamCommands.ReadAvail(rt, f));
    }

    [Fact] public void A_read_that_runs_out_of_bytes_returns_the_bytes_there_were()
    {
        Put("p", 1, 2, 3, 4, 5);
        var f = Read("p");
        Assert.Equal(0x04030201, StreamCommands.ReadInt(rt, f));
        Assert.Equal(5, StreamCommands.ReadInt(rt, f));                    // 1 byte of 4
        Assert.Equal(5, FileCommands.FilePos(rt, f));
        Assert.Equal(1, StreamCommands.Eof(rt, f));
        FileCommands.SeekFile(rt, f, 4);
        Assert.Equal(5, StreamCommands.ReadShort(rt, f));                  // 1 byte of 2
        FileCommands.SeekFile(rt, f, 3);
        Assert.Equal(BitConverter.Int32BitsToSingle(0x0504), StreamCommands.ReadFloat(rt, f));
    }

    [Fact] public void ReadLine_ends_at_LF_and_drops_every_CR()
    {
        PutText("l", "ab\r\ncd\nef\rgh\r\r\nlast");
        var f = Read("l");
        Assert.Equal("ab", StreamCommands.ReadLine(rt, f));
        Assert.Equal(4, FileCommands.FilePos(rt, f));
        Assert.Equal("cd", StreamCommands.ReadLine(rt, f));
        Assert.Equal("efgh", StreamCommands.ReadLine(rt, f));              // a lone CR is not a line end
        Assert.Equal(0, StreamCommands.Eof(rt, f));
        Assert.Equal("last", StreamCommands.ReadLine(rt, f));              // no final newline
        Assert.Equal(1, StreamCommands.Eof(rt, f));
        Assert.Equal("", StreamCommands.ReadLine(rt, f));
    }

    [Fact] public void A_final_newline_does_not_make_another_line()
    {
        PutText("l", "x\n");
        var f = Read("l");
        Assert.Equal("x", StreamCommands.ReadLine(rt, f));
        Assert.Equal(1, StreamCommands.Eof(rt, f));
    }

    [Fact] public void A_very_long_line_is_read_whole()
    {
        PutText("l", new string('A', 70000));
        Assert.Equal(70000, StreamCommands.ReadLine(rt, Read("l")).Length);
    }

    [Fact] public void Strings_may_hold_zero_bytes()
    {
        var f = Write("z");
        StreamCommands.WriteString(rt, f, "a\0b");
        StreamCommands.WriteLine(rt, f, "x\0y");
        Close(f);
        Assert.Equal(12, Disk("z").Length);
        f = Read("z");
        Assert.Equal("a\0b", StreamCommands.ReadString(rt, f));
        Assert.Equal("x\0y", StreamCommands.ReadLine(rt, f));
    }

    [Fact] public void ReadString_edge_cases()
    {
        Put("s", 0, 0, 0, 0, 3, 0, 0, 0, 65, 66, 67);
        var f = Read("s");
        Assert.Equal("", StreamCommands.ReadString(rt, f));
        Assert.Equal(4, FileCommands.FilePos(rt, f));
        Assert.Equal("ABC", StreamCommands.ReadString(rt, f));
        Assert.Equal(1, StreamCommands.Eof(rt, f));

        Put("neg", 255, 255, 255, 255, 97);                                // a length of -1 reads nothing
        f = Read("neg");
        Assert.Equal("", StreamCommands.ReadString(rt, f));
        Assert.Equal(4, FileCommands.FilePos(rt, f));

        Put("short", 5, 0);                                                // not even a whole length
        f = Read("short");
        Assert.Equal("", StreamCommands.ReadString(rt, f));
        Assert.Equal(2, FileCommands.FilePos(rt, f));
    }

    [Fact] public void ReadString_longer_than_the_file_returns_the_bytes_padded_to_the_length()
    {
        Put("s", 8, 0, 0, 0, 97, 98);
        var f = Read("s");
        var s = StreamCommands.ReadString(rt, f);
        Assert.Equal(8, s.Length);
        Assert.Equal("ab", s[..2]);
        Assert.Equal(6, FileCommands.FilePos(rt, f));
        Assert.Equal(1, StreamCommands.Eof(rt, f));
    }

    [Fact] public void ReadString_with_an_absurd_length_is_a_Blitz_error_not_an_allocation()
    {
        Put("s", 0x00, 0xCA, 0x9A, 0x3B, 97);                                // 1,000,000,000
        var f = Read("s");
        Assert.Throws<BlitzRuntimeException>(() => StreamCommands.ReadString(rt, f));
        Put("s2", 0xFF, 0xFF, 0xFF, 0x7F, 97);                             // int.MaxValue
        Assert.Throws<BlitzRuntimeException>(() => StreamCommands.ReadString(rt, Read("s2")));
    }

    [Fact] public void ReadString_with_an_absurd_length_says_Out_of_memory()
    {
        Put("s", 0x00, 0xCA, 0x9A, 0x3B, 97);                                // 1,000,000,000
        Assert.Equal("Out of memory", Assert.Throws<BlitzRuntimeException>(() => StreamCommands.ReadString(rt, Read("s"))).BlitzMessage);
    }

    /// <summary>A stream of the given bytes that claims to have far more left than it has, as a huge file would.</summary>
    sealed class EndlessStream(byte[] head, byte repeat) : BlitzStream
    {
        int at;
        public override int Eof => 0;
        public override long Remaining => long.MaxValue;
        public override int Read(Span<byte> buffer)
        {
            for (var i = 0; i < buffer.Length; i++)
                buffer[i] = at < head.Length ? head[at++] : repeat;
            return buffer.Length;
        }
        public override int Write(ReadOnlySpan<byte> bytes) => 0;
    }

    [Fact] public void ReadString_whose_buffer_the_CLR_cannot_allocate_says_Out_of_memory()
    {
        var stream = rt.Handles.Add(new EndlessStream([0xFF, 0xFF, 0xFF, 0x7F], 97));
        Assert.Equal("Out of memory", Assert.Throws<BlitzRuntimeException>(() => StreamCommands.ReadString(rt, stream)).BlitzMessage);
    }

    [Fact] public void ReadLine_stops_with_Out_of_memory_at_the_longest_string()
    {
        var stream = new EndlessStream([], (byte)'a');
        var ex = Assert.Throws<BlitzRuntimeException>(() => StreamCommands.ReadLineUpTo(stream, 1000));
        Assert.Equal("Out of memory", ex.BlitzMessage);
        Put("exact", 'a', 'a', 'a', 10, 'b');
        Assert.Equal("aaa", StreamCommands.ReadLineUpTo(rt.Handles.Get<BlitzStream>(Read("exact"), ""), 3));      // exactly the cap is fine
        Assert.Equal("Out of memory", Assert.Throws<BlitzRuntimeException>(() => StreamCommands.ReadLineUpTo(rt.Handles.Get<BlitzStream>(Read("exact"), ""), 2)).BlitzMessage);
    }

    // ---- seeking and positions ----

    [Fact] public void SeekFile_returns_the_position_and_FilePos_follows_it()
    {
        PutText("k", "0123456789");
        var f = Read("k");
        Assert.Equal(0, FileCommands.FilePos(rt, f));
        Assert.Equal(2, FileCommands.SeekFile(rt, f, 2));
        Assert.Equal(2, FileCommands.FilePos(rt, f));
        Assert.Equal('2', StreamCommands.ReadByte(rt, f));
        Assert.Equal(0, FileCommands.SeekFile(rt, f, 0));
        Assert.Equal('0', StreamCommands.ReadByte(rt, f));
    }

    [Fact] public void Seeking_past_the_end_makes_Eof_true_and_reads_return_0()
    {
        PutText("k", "0123456789");
        var f = Read("k");
        Assert.Equal(1000, FileCommands.SeekFile(rt, f, 1000));
        Assert.Equal(1000, FileCommands.FilePos(rt, f));
        Assert.Equal(1, StreamCommands.Eof(rt, f));
        Assert.Equal(0, StreamCommands.ReadByte(rt, f));
        Assert.Equal(1000, FileCommands.FilePos(rt, f));
    }

    [Fact] public void A_negative_seek_fails_with_minus_1_and_changes_nothing()
    {
        PutText("k", "0123456789");
        var f = Read("k");
        FileCommands.SeekFile(rt, f, 4);
        Assert.Equal(-1, FileCommands.SeekFile(rt, f, -1));
        Assert.Equal(4, FileCommands.FilePos(rt, f));
    }

    [Fact] public void Writing_after_seeking_past_the_end_pads_with_zero_bytes()
    {
        var f = Write("w");
        Assert.Equal(10, FileCommands.SeekFile(rt, f, 10));
        StreamCommands.WriteByte(rt, f, 1);
        Assert.Equal(11, FileCommands.FilePos(rt, f));
        Close(f);
        Assert.Equal(B(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1), Disk("w"));
    }

    [Fact] public void OpenFile_updates_a_file_in_place()
    {
        PutText("u", "ABCDEFGH");
        var f = Open("u");
        Assert.Equal(0, FileCommands.FilePos(rt, f));
        Assert.Equal(0, StreamCommands.Eof(rt, f));
        FileCommands.SeekFile(rt, f, 7);
        StreamCommands.WriteByte(rt, f, '1');
        StreamCommands.WriteByte(rt, f, '2');                              // extends the file
        Close(f);
        Assert.Equal("ABCDEFG12", Encoding.Latin1.GetString(Disk("u")));

        f = Open("u");
        FileCommands.SeekFile(rt, f, 20);
        StreamCommands.WriteByte(rt, f, 7);
        Close(f);
        Assert.Equal(21, Disk("u").Length);
        Assert.Equal(B(0, 0, 0, 0, 7), Disk("u")[16..]);

        f = Open("u");
        FileCommands.SeekFile(rt, f, 1);
        Assert.Equal('B', StreamCommands.ReadByte(rt, f));
        Assert.Equal(2, FileCommands.FilePos(rt, f));
        FileCommands.SeekFile(rt, f, FileCommands.FileSize(rt, "u"));
        Assert.Equal(1, StreamCommands.Eof(rt, f));
    }

    [Fact] public void A_WriteFile_stream_cannot_be_read_and_a_ReadFile_stream_cannot_be_written()
    {
        var f = Write("m");
        Assert.Equal(1, StreamCommands.Eof(rt, f));                        // Eof is always true on a write-only file
        StreamCommands.WriteByte(rt, f, 9);
        FileCommands.SeekFile(rt, f, 0);
        Assert.Equal(0, StreamCommands.ReadByte(rt, f));
        Assert.Equal(1, StreamCommands.Eof(rt, f));
        Close(f);
        Assert.Equal(B(9), Disk("m"));

        PutText("r", "ABC");
        f = Read("r");
        StreamCommands.WriteByte(rt, f, 90);                               // silently ignored
        Close(f);
        Assert.Equal("ABC", Encoding.Latin1.GetString(Disk("r")));
    }

    // ---- CopyStream ----

    [Fact] public void CopyStream_copies_from_the_source_to_the_destination_position()
    {
        PutText("src", "0123456789");
        PutText("dst", "abcdefghijklmnopqrstuvwxyz");
        int s = Read("src"), d = Open("dst");
        StreamCommands.CopyStream(rt, s, d);
        Assert.Equal(10, FileCommands.FilePos(rt, s));
        Assert.Equal(10, FileCommands.FilePos(rt, d));
        Close(s);
        Close(d);
        Assert.Equal("0123456789klmnopqrstuvwxyz", Encoding.Latin1.GetString(Disk("dst")));
    }

    [Fact] public void CopyStream_stops_at_the_end_of_the_source_and_honours_the_buffer_size()
    {
        PutText("src", "0123456789");
        PutText("dst", "abcdefghijklmnopqrstuvwxyz");
        int s = Read("src"), d = Open("dst");
        FileCommands.SeekFile(rt, s, 8);
        StreamCommands.CopyStream(rt, s, d, 4);
        Assert.Equal(2, FileCommands.FilePos(rt, d));
        FileCommands.SeekFile(rt, s, 0);
        FileCommands.SeekFile(rt, d, 0);
        StreamCommands.CopyStream(rt, s, d, 3);                            // 3, 3, 3, 1: several rounds
        Assert.Equal(10, FileCommands.FilePos(rt, d));
        Close(s);
        Close(d);
        Assert.Equal("0123456789klmnopqrstuvwxyz", Encoding.Latin1.GetString(Disk("dst")));
    }

    [Fact] public void CopyStream_copies_nothing_into_a_stream_that_is_at_its_end()
    {
        // bbstream.cpp loops while d->eof()==0, and a WriteFile stream (or one at the end of its file) is always at Eof.
        PutText("src", "0123456789");
        int s = Read("src"), d = Write("dst");
        StreamCommands.CopyStream(rt, s, d);
        Close(d);
        Assert.Empty(Disk("dst"));
        PutText("dst2", "abc");
        d = Open("dst2");
        FileCommands.SeekFile(rt, d, 3);
        StreamCommands.CopyStream(rt, s, d);
        Close(d);
        Assert.Equal("abc", Encoding.Latin1.GetString(Disk("dst2")));
    }

    [Fact] public void CopyStream_buffer_size_must_be_1_to_a_megabyte()
    {
        PutText("src", "x");
        int s = Read("src"), d = Open("src");
        foreach (var size in new[] { 0, -3, 1024 * 1024 + 1, int.MinValue, int.MaxValue })
            Assert.Throws<BlitzRuntimeException>(() => StreamCommands.CopyStream(rt, s, d, size));
        StreamCommands.CopyStream(rt, s, d, 1);
        StreamCommands.CopyStream(rt, s, d, 1024 * 1024);
    }

    // ---- file system queries and operations ----

    [Fact] public void FileType_tells_file_directory_and_nothing()
    {
        Put("File.TXT", 1);
        Directory.CreateDirectory(P("sub"));
        Assert.Equal(1, FileCommands.FileType(rt, "File.TXT"));
        Assert.Equal(2, FileCommands.FileType(rt, "sub"));
        Assert.Equal(0, FileCommands.FileType(rt, "zzz"));
        Assert.Equal(0, FileCommands.FileType(rt, ""));
        Assert.Equal(2, FileCommands.FileType(rt, "."));
        Assert.Equal(0, FileCommands.FileType(rt, "F*.TXT"));              // wildcards name nothing
        Assert.Equal(0, FileCommands.FileType(rt, "File.TX?"));
        Assert.Equal(0, FileCommands.FileType(rt, "a\0b"));
    }

    [Fact] public void FileSize_is_the_length_of_a_file_and_0_for_everything_else()
    {
        PutText("File.TXT", "12345");
        Directory.CreateDirectory(P("sub"));
        Assert.Equal(5, FileCommands.FileSize(rt, "File.TXT"));
        Assert.Equal(0, FileCommands.FileSize(rt, "zzz"));
        Assert.Equal(0, FileCommands.FileSize(rt, "sub"));
        Assert.Equal(0, FileCommands.FileSize(rt, "."));
        Assert.Equal(0, FileCommands.FileSize(rt, ""));
        Assert.Equal(5, FileCommands.FileSize(rt, "F*.TXT"));              // FindFirstFile takes wildcards
        Assert.Equal(0, FileCommands.FileSize(rt, "Q*.TXT"));
    }

    [Fact] public void Paths_as_old_programs_write_them()
    {
        Directory.CreateDirectory(P("sub"));
        PutText(Path.Combine("sub", "File.TXT"), "hello");
        var f = Read("sub\\File.TXT");                                     // backslash, as written
        Assert.True(f > 0);
        Assert.Equal("hello", Encoding.Latin1.GetString(Enumerable.Range(0, 5).Select(_ => (byte)StreamCommands.ReadByte(rt, f)).ToArray()));
        Assert.True(Read("sub/File.TXT") > 0);                             // forward slash
        Assert.True(Read("Sub\\FILE.txt") > 0);                            // other case
        Assert.True(Read(".\\sub\\File.TXT") > 0);
        Assert.True(Read("sub\\..\\sub\\File.TXT") > 0);
        Assert.True(Read(P("sub") + "\\File.TXT") > 0);                    // absolute
        Assert.Equal(5, FileCommands.FileSize(rt, "SUB\\FILE.TXT"));

        Assert.Equal(2, FileCommands.FileType(rt, "sub\\"));               // trailing separator on a directory
        Assert.Equal(2, FileCommands.FileType(rt, "sub/"));
        Assert.Equal(2, FileCommands.FileType(rt, "SUB"));
        Assert.Equal(0, FileCommands.FileType(rt, "sub\\File.TXT\\"));     // ... but not on a file
    }

    [Fact] public void A_drive_letter_is_dropped_where_there_are_no_drives()
    {
        // docs/blitz-differences.md, "File names on Linux and macOS". The mapping itself is tested on every system ...
        Assert.Equal("/games/a.png", FileNames.FromWindowsOnAnySystem("C:\\games\\a.png", '/'));
        Assert.Equal("/games/a.png", FileNames.FromWindowsOnAnySystem("d:/games\\a.png", '/'));
        Assert.Equal("a.png", FileNames.FromWindowsOnAnySystem("C:a.png", '/'));
        Assert.Equal("", FileNames.FromWindowsOnAnySystem("C:", '/'));
        Assert.Equal("media/a.png", FileNames.FromWindowsOnAnySystem("media\\a.png", '/'));
        Assert.Equal("ab:c", FileNames.FromWindowsOnAnySystem("ab:c", '/'));        // not a drive
        Assert.Equal("1:c", FileNames.FromWindowsOnAnySystem("1:c", '/'));
        // ... and its use only where there are no drives.
        if (OperatingSystem.IsWindows())
            return;
        PutText("File.TXT", "hello");
        Assert.True(Read("C:" + root.Replace('/', '\\') + "\\file.txt") > 0);
        Assert.Equal(1, FileCommands.FileType(rt, "c:" + root + "/FILE.TXT"));
        Assert.Equal(1, FileCommands.FileType(rt, "C:File.TXT"));                  // drive-relative: from the current directory
    }

    [Fact] public void A_name_in_another_case_finds_the_file_and_the_first_in_name_order_when_there_are_two()
    {
        Directory.CreateDirectory(P("Media"));
        PutText("Media\\Skin.PNG", "1");
        var found = FileNames.MatchExistingCaseOnAnySystem(P("MEDIA\\skin.png"));
        Assert.True(File.Exists(found));
        Assert.Equal(P("Media\\Skin.PNG"), found, ignoreCase: true);
        Assert.Equal(P("media\\none\\X.png"), FileNames.MatchExistingCaseOnAnySystem(P("media\\none\\X.png")), ignoreCase: true);
        Assert.EndsWith(Path.DirectorySeparatorChar.ToString(), FileNames.MatchExistingCaseOnAnySystem(P("MEDIA") + Path.DirectorySeparatorChar));
        Assert.Equal("", FileNames.MatchExistingCaseOnAnySystem(""));

        PutText("two.txt", "lower");
        PutText("TWO.txt", "upper");
        if (File.ReadAllText(P("two.txt")) != "lower")
            return;                                                                 // this file system ignores case: one file
        Assert.Equal(P("TWO.txt"), FileNames.MatchExistingCaseOnAnySystem(P("Two.TXT")));   // ordinal order: capitals first
        Assert.Equal(P("two.txt"), FileNames.MatchExistingCaseOnAnySystem(P("two.txt")));   // as written wins
    }

    [Fact] public void A_cache_gives_the_same_names_and_keeps_what_the_disk_said()
    {
        Directory.CreateDirectory(P("Media"));
        PutText("Media\\Skin.PNG", "1");
        PutText("Media\\b.png", "2");
        string[] names = [P("MEDIA\\skin.png"), P("Media\\Skin.PNG"), P("media\\B.PNG"), P("media\\none\\X.png"),
            P("Media\\missing1.png"), P("MEDIA\\missing2.png"), P("MEDIA") + Path.DirectorySeparatorChar, ""];
        var cache = new FileNameCache();
        foreach (var name in names.Concat(names))   // twice: the second time from the cache
            Assert.Equal(FileNames.MatchExistingCaseOnAnySystem(name), FileNames.MatchExistingCaseOnAnySystem(name, cache));

        var missing = FileNames.MatchExistingCaseOnAnySystem(P("Media\\later.png"), cache);
        Assert.True(FileNames.KnownMissing(missing, cache));
        Assert.False(FileNames.KnownMissing(FileNames.MatchExistingCaseOnAnySystem(P("media\\skin.png"), cache), cache));
        Assert.False(FileNames.KnownMissing(missing, null));
        // made after the cache looked: that cache still says it is missing (it lives for one burst of lookups), a new one finds it
        PutText("Media\\Later.png", "3");
        Assert.Equal(missing, FileNames.MatchExistingCaseOnAnySystem(P("Media\\later.png"), cache));
        Assert.True(File.Exists(FileNames.MatchExistingCaseOnAnySystem(P("Media\\later.png"), new FileNameCache())));
    }

    [Fact] public void BlitzPath_resolves_against_the_current_directory_of_the_run()
    {
        Assert.Equal(P("a") , BlitzPath.Resolve(rt, "a"));
        Assert.Equal(P("a") + Path.DirectorySeparatorChar, BlitzPath.Resolve(rt, "a\\"));
        Assert.Equal(P("a" + Path.DirectorySeparatorChar + "b"), BlitzPath.Resolve(rt, "a\\x\\..\\b"));
        Assert.Equal(P("a"), BlitzPath.Resolve(rt, P("a")));
        Assert.Equal("", BlitzPath.Resolve(rt, ""));
    }

    [Fact] public void CreateDir_makes_one_level_and_leaves_existing_directories_alone()
    {
        FileCommands.CreateDir(rt, "sub");
        Assert.True(Directory.Exists(P("sub")));
        Put(Path.Combine("sub", "keep"), 1);
        FileCommands.CreateDir(rt, "sub");
        Assert.True(File.Exists(P("sub\\keep")));
        FileCommands.CreateDir(rt, "a\\b\\c");                             // no parents are made
        Assert.False(Directory.Exists(P("a")));
        FileCommands.CreateDir(rt, "x1\\");
        Assert.True(Directory.Exists(P("x1")));
        Put("File.TXT", 1);
        FileCommands.CreateDir(rt, "File.TXT");                            // a file stays a file
        Assert.True(File.Exists(P("File.TXT")));
        FileCommands.CreateDir(rt, "");
        FileCommands.CreateDir(rt, "a?b");
        FileCommands.CreateDir(rt, "a\0b");
    }

    [Fact] public void DeleteDir_removes_empty_directories_only()
    {
        Directory.CreateDirectory(P("sub"));
        Put(Path.Combine("sub", "f"), 1);
        FileCommands.DeleteDir(rt, "sub");
        Assert.True(Directory.Exists(P("sub")));                           // not empty
        File.Delete(P("sub\\f"));
        FileCommands.DeleteDir(rt, "sub");
        Assert.False(Directory.Exists(P("sub")));
        Directory.CreateDirectory(P("x1"));
        FileCommands.DeleteDir(rt, "x1\\");
        Assert.False(Directory.Exists(P("x1")));
        Put("File.TXT", 1);
        FileCommands.DeleteDir(rt, "File.TXT");
        Assert.True(File.Exists(P("File.TXT")));
        FileCommands.DeleteDir(rt, "nothere");
        FileCommands.DeleteDir(rt, "");
        FileCommands.DeleteDir(rt, "a?b");
    }

    [Fact] public void CopyFile_overwrites_and_fails_quietly()
    {
        PutText("File.TXT", "12345");
        PutText("Other.txt", "ZZ");
        Directory.CreateDirectory(P("sub"));
        FileCommands.CopyFile(rt, "File.TXT", "Copy.txt");
        Assert.Equal("12345", File.ReadAllText(P("Copy.txt")));
        FileCommands.CopyFile(rt, "Other.txt", "Copy.txt");                // onto an existing file
        Assert.Equal("ZZ", File.ReadAllText(P("Copy.txt")));
        FileCommands.CopyFile(rt, "nothere", "Copy2.txt");
        Assert.False(File.Exists(P("Copy2.txt")));
        FileCommands.CopyFile(rt, "Other.txt", "sub");                     // onto a directory
        Assert.True(Directory.Exists(P("sub")));
        FileCommands.CopyFile(rt, "Other.txt", "sub\\");
        Assert.Empty(Directory.GetFileSystemEntries(P("sub")));
        FileCommands.CopyFile(rt, "Other.txt", "nodir\\x.txt");
        Assert.False(Directory.Exists(P("nodir")));
        FileCommands.CopyFile(rt, "sub", "Copy3");                         // a directory as the source
        Assert.False(Path.Exists(P("Copy3")));
        FileCommands.CopyFile(rt, "", "");
        FileCommands.CopyFile(rt, "a\0b", "c");
    }

    [Fact] public void DeleteFile_deletes_files_only_and_not_open_ones()
    {
        PutText("Copy.txt", "x");
        Directory.CreateDirectory(P("sub"));
        FileCommands.DeleteFile(rt, "COPY.TXT");                           // any case
        Assert.False(File.Exists(P("Copy.txt")));
        FileCommands.DeleteFile(rt, "nothere");
        FileCommands.DeleteFile(rt, "sub");                                // a directory is not a file
        Assert.True(Directory.Exists(P("sub")));
        FileCommands.DeleteFile(rt, "");
        FileCommands.DeleteFile(rt, "a?b");

        PutText("Other.txt", "ZZ");
        var f = Read("Other.txt");
        FileCommands.DeleteFile(rt, "Other.txt");                          // the open file is protected, as on Windows
        Assert.True(File.Exists(P("Other.txt")));
        Assert.Equal('Z', StreamCommands.ReadByte(rt, f));
        Close(f);
        FileCommands.DeleteFile(rt, "Other.txt");
        Assert.False(File.Exists(P("Other.txt")));
    }

    // ---- the current directory ----

    [Fact] public void CurrentDir_starts_at_the_working_directory_and_ends_with_a_separator()
    {
        var dir = FileCommands.CurrentDir(rt);
        Assert.Equal(root + Path.DirectorySeparatorChar, dir);
        Assert.Equal(Path.DirectorySeparatorChar, dir[^1]);
    }

    [Fact] public void CurrentDir_starts_at_the_process_directory_without_a_working_directory()
    {
        var other = new BlitzRuntime(new TestHost(), new BlitzRunOptions());
        Assert.Equal(Path.TrimEndingDirectorySeparator(Directory.GetCurrentDirectory()) + Path.DirectorySeparatorChar, FileCommands.CurrentDir(other));
    }

    [Fact] public void An_unusable_working_directory_falls_back_to_the_process_directory()
    {
        var other = new BlitzRuntime(new TestHost(), new BlitzRunOptions { WorkingDirectory = "a\0b" });
        Assert.Equal(Path.TrimEndingDirectorySeparator(Directory.GetCurrentDirectory()) + Path.DirectorySeparatorChar, FileCommands.CurrentDir(other));
    }

    [Fact] public void The_current_directory_is_good_before_any_command_has_run()
    {
        var fresh = new FileState();
        var dir = fresh.CurrentDirectory;                                  // never throws, never empty, ends with a separator
        Assert.NotEmpty(dir);
        Assert.Equal(Path.DirectorySeparatorChar, dir[^1]);
        Assert.Equal(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory) + Path.DirectorySeparatorChar, dir);

        Assert.Equal(root + Path.DirectorySeparatorChar, FileState.Of(rt).CurrentDirectory);
    }

    [Fact] public void ChangeDir_moves_the_run_only_and_relative_names_follow_it()
    {
        var process = Directory.GetCurrentDirectory();
        Directory.CreateDirectory(P("sub"));
        PutText(Path.Combine("sub", "In.txt"), "hello");
        PutText("Top.txt", "1");

        FileCommands.ChangeDir(rt, "sub");
        Assert.Equal(P("sub") + Path.DirectorySeparatorChar, FileCommands.CurrentDir(rt));
        Assert.Equal(process, Directory.GetCurrentDirectory());            // the process is untouched
        var f = Read("In.txt");
        Assert.True(f > 0);
        Assert.Equal('h', StreamCommands.ReadByte(rt, f));
        Assert.Equal(1, FileCommands.FileType(rt, "..\\Top.txt"));
        Assert.Equal(0, FileCommands.FileType(rt, "Top.txt"));
        var created = Write("New.txt");
        Close(created);
        Assert.True(File.Exists(P("sub\\New.txt")));

        FileCommands.ChangeDir(rt, "..");
        Assert.Equal(root + Path.DirectorySeparatorChar, FileCommands.CurrentDir(rt));
        Assert.Equal(1, FileCommands.FileType(rt, "Top.txt"));
        Assert.Equal(process, Directory.GetCurrentDirectory());
    }

    [Fact] public void ChangeDir_to_something_that_is_not_a_directory_changes_nothing()
    {
        var start = FileCommands.CurrentDir(rt);
        PutText("Top.txt", "1");
        foreach (var name in new[] { "nothere", "Top.txt", "", ".", "a?b", "a\0b" })
        {
            FileCommands.ChangeDir(rt, name);
            Assert.Equal(start, FileCommands.CurrentDir(rt));
        }
        Directory.CreateDirectory(P("sub"));
        FileCommands.ChangeDir(rt, "sub\\");                               // a trailing separator is fine
        Assert.Equal(P("sub") + Path.DirectorySeparatorChar, FileCommands.CurrentDir(rt));
        FileCommands.ChangeDir(rt, "..\\sub\\..");
        Assert.Equal(start, FileCommands.CurrentDir(rt));
        FileCommands.ChangeDir(rt, "SUB/");
        Assert.Equal(P("sub").ToLowerInvariant() + Path.DirectorySeparatorChar, FileCommands.CurrentDir(rt).ToLowerInvariant());
    }

    [Fact] public void Two_runs_have_separate_current_directories()
    {
        Directory.CreateDirectory(P("sub"));
        var other = new BlitzRuntime(new TestHost(), new BlitzRunOptions { WorkingDirectory = root });
        FileCommands.ChangeDir(rt, "sub");
        Assert.Equal(root + Path.DirectorySeparatorChar, FileCommands.CurrentDir(other));
    }

    // ---- directory listings ----

    [Fact] public void ReadDir_and_NextFile_list_every_entry_then_empty_strings()
    {
        Directory.CreateDirectory(P("sub"));
        PutText("sub\\b.txt", "x");
        PutText("sub\\A.txt", "x");
        Directory.CreateDirectory(P("sub\\dd"));
        var d = FileCommands.ReadDir(rt, "sub");
        Assert.True(d > 0);
        var names = new List<string>();
        for (var n = FileCommands.NextFile(rt, d); n != ""; n = FileCommands.NextFile(rt, d))
            names.Add(n);
        Assert.Equal([".", "..", "A.txt", "b.txt", "dd"], names);          // . and .. first, then by name ignoring case
        Assert.Equal("", FileCommands.NextFile(rt, d));                    // and it stays at the end
        Assert.Equal("", FileCommands.NextFile(rt, d));
        FileCommands.CloseDir(rt, d);
    }

    [Fact] public void ReadDir_lists_the_three_entries_of_a_directory_with_three_files()
    {
        Directory.CreateDirectory(P("three"));
        foreach (var n in new[] { "a", "b", "c" })
            PutText("three\\" + n, "x");
        var d = FileCommands.ReadDir(rt, "three\\");                       // trailing separator
        var names = new List<string>();
        for (var n = FileCommands.NextFile(rt, d); n != ""; n = FileCommands.NextFile(rt, d))
            names.Add(n);
        Assert.Equal([".", "..", "a", "b", "c"], names);
    }

    [Fact] public void An_empty_directory_has_only_the_dot_entries()
    {
        Directory.CreateDirectory(P("emp"));
        var d = FileCommands.ReadDir(rt, "emp");
        Assert.Equal(".", FileCommands.NextFile(rt, d));
        Assert.Equal("..", FileCommands.NextFile(rt, d));
        Assert.Equal("", FileCommands.NextFile(rt, d));
    }

    [Fact] public void ReadDir_of_a_missing_name_or_a_file_is_0()
    {
        PutText("Top.txt", "1");
        Assert.Equal(0, FileCommands.ReadDir(rt, "nothere"));
        Assert.Equal(0, FileCommands.ReadDir(rt, "Top.txt"));
        Assert.Equal(0, FileCommands.ReadDir(rt, "a?b"));
        Assert.Equal(0, FileCommands.ReadDir(rt, "a\0b"));
    }

    [Fact] public void ReadDir_accepts_dot_other_case_and_forward_slashes()
    {
        Directory.CreateDirectory(P("sub"));
        Assert.True(FileCommands.ReadDir(rt, ".") > 0);
        Assert.True(FileCommands.ReadDir(rt, "SUB") > 0);
        Assert.True(FileCommands.ReadDir(rt, "sub/") > 0);
    }

    [Fact] public void ReadDir_of_the_empty_name_is_the_root_of_the_drive_without_dot_entries()
    {
        // Blitz3D appends "\*" to "", which lists the root directory of the current drive; a root has no "." or "..".
        var d = FileCommands.ReadDir(rt, "");
        Assert.True(d > 0);
        var first = FileCommands.NextFile(rt, d);
        Assert.NotEqual(".", first);
        Assert.NotEqual("..", first);
    }

    [Fact] public void A_directory_can_be_deleted_while_it_is_open_for_listing()
    {
        Directory.CreateDirectory(P("emp"));
        var d = FileCommands.ReadDir(rt, "emp");
        FileCommands.DeleteDir(rt, "emp");
        Assert.False(Directory.Exists(P("emp")));
        FileCommands.CloseDir(rt, d);
    }

    // ---- bad handles ----

    [Fact] public void CloseFile_with_a_handle_that_is_not_an_open_file_is_a_Blitz_error()
    {
        var ex = Assert.Throws<BlitzRuntimeException>(() => Close(999));
        Assert.Equal("File does not exist", ex.BlitzMessage);
        var f = Write("x");
        Close(f);
        Assert.Equal("File does not exist", Assert.Throws<BlitzRuntimeException>(() => Close(f)).BlitzMessage);
        Assert.Equal("File does not exist", Assert.Throws<BlitzRuntimeException>(() => Close(-1)).BlitzMessage);
        var timer = SystemCommands.CreateTimer(rt, 10);                    // a handle of another kind of object
        Assert.Throws<BlitzRuntimeException>(() => Close(timer));
        var d = FileCommands.ReadDir(rt, ".");
        Assert.Throws<BlitzRuntimeException>(() => Close(d));
    }

    // A deliberate deviation from Blitz3D's debug mode, which raises "File does not exist" for CloseFile 0; this follows
    // release mode, where it deletes a null pointer and does nothing (controller ruling).
    [Fact] public void CloseFile_0_does_nothing_as_in_release_mode_unlike_debug_mode()
    {
        Close(0);
    }

    [Fact] public void Stream_commands_on_a_handle_that_is_not_an_open_stream_are_a_Blitz_error()
    {
        var f = Write("x");
        Close(f);
        var timer = SystemCommands.CreateTimer(rt, 10);
        var dir = FileCommands.ReadDir(rt, ".");
        foreach (var bad in new[] { 0, 999, -5, f, timer, dir, int.MaxValue, int.MinValue })
        {
            void Throws(Action a) => Assert.Equal("Stream does not exist", Assert.Throws<BlitzRuntimeException>(a).BlitzMessage);
            Throws(() => StreamCommands.Eof(rt, bad));
            Throws(() => StreamCommands.ReadAvail(rt, bad));
            Throws(() => StreamCommands.ReadByte(rt, bad));
            Throws(() => StreamCommands.ReadShort(rt, bad));
            Throws(() => StreamCommands.ReadInt(rt, bad));
            Throws(() => StreamCommands.ReadFloat(rt, bad));
            Throws(() => StreamCommands.ReadString(rt, bad));
            Throws(() => StreamCommands.ReadLine(rt, bad));
            Throws(() => StreamCommands.WriteByte(rt, bad, 1));
            Throws(() => StreamCommands.WriteShort(rt, bad, 1));
            Throws(() => StreamCommands.WriteInt(rt, bad, 1));
            Throws(() => StreamCommands.WriteFloat(rt, bad, 1));
            Throws(() => StreamCommands.WriteString(rt, bad, "x"));
            Throws(() => StreamCommands.WriteLine(rt, bad, "x"));
            Throws(() => StreamCommands.CopyStream(rt, bad, bad));
            Assert.Throws<BlitzRuntimeException>(() => FileCommands.FilePos(rt, bad));
            Assert.Throws<BlitzRuntimeException>(() => FileCommands.SeekFile(rt, bad, 0));
        }
        var good = Read("x");
        Assert.Throws<BlitzRuntimeException>(() => StreamCommands.CopyStream(rt, good, 999));
        Assert.Throws<BlitzRuntimeException>(() => StreamCommands.CopyStream(rt, 999, good));
    }

    [Fact] public void ReadInt_on_a_closed_handle_fails_with_the_Stream_message()
    {
        Put("x", 1, 0, 0, 0);
        var f = Read("x");
        Assert.Equal(1, StreamCommands.ReadInt(rt, f));
        Close(f);
        Assert.Equal("Stream does not exist", Assert.Throws<BlitzRuntimeException>(() => StreamCommands.ReadInt(rt, f)).BlitzMessage);
    }

    [Fact] public void NextFile_on_a_handle_that_is_not_an_open_directory_is_a_Blitz_error()
    {
        var d = FileCommands.ReadDir(rt, ".");
        FileCommands.CloseDir(rt, d);
        var f = Write("x");
        foreach (var bad in new[] { 0, 999, -1, d, f })
            Assert.Equal("Directory does not exist", Assert.Throws<BlitzRuntimeException>(() => FileCommands.NextFile(rt, bad)).BlitzMessage);
    }

    [Fact] public void CloseDir_ignores_handles_it_does_not_know()
    {
        var f = Write("x");
        FileCommands.CloseDir(rt, 0);
        FileCommands.CloseDir(rt, 999);
        FileCommands.CloseDir(rt, -1);
        FileCommands.CloseDir(rt, f);                                      // not a directory: left alone
        StreamCommands.WriteByte(rt, f, 1);
        var d = FileCommands.ReadDir(rt, ".");
        FileCommands.CloseDir(rt, d);
        FileCommands.CloseDir(rt, d);
    }

    // ---- ending the run ----

    [Fact] public void Disposing_the_runtime_closes_every_open_file_and_directory()
    {
        Put("a", 1);
        var w = Write("w");
        StreamCommands.WriteInt(rt, w, 0x01020304);
        var r = Read("a");
        var d = FileCommands.ReadDir(rt, ".");
        rt.Dispose();

        Assert.Equal(B(4, 3, 2, 1), Disk("w"));                            // buffered data was flushed
        File.Delete(P("a"));                                               // no longer held open
        File.Delete(P("w"));
        Assert.Throws<BlitzRuntimeException>(() => StreamCommands.ReadByte(rt, r));
        Assert.Throws<BlitzRuntimeException>(() => StreamCommands.WriteByte(rt, w, 1));
        Assert.Throws<BlitzRuntimeException>(() => FileCommands.NextFile(rt, d));
        rt.Dispose();                                                      // twice is fine
    }

    // ---- no CLR exception escapes ----

    [Fact] public void Odd_arguments_never_throw_a_CLR_exception()
    {
        var names = new[] { "", " ", ".", "..", "\\", "/", "C:", "C:\\", "a\0b", "a?b", "a*b", "a<b", "a|b", "a\"b", "a:b",
            new string('x', 5000), "x\\" + new string('y', 400), "a\\.\\..\\..\\..\\..", "...", "a.", "a ", "\u0100\u0101", "\u00ff" };
        foreach (var name in names)
        {
            // Anything that changes the file system is tried only on names that stay inside this test's directory.
            var full = BlitzPath.Resolve(rt, name).TrimEnd('\\', '/');
            var inside = full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal);
            Close0(FileCommands.ReadFile(rt, name));
            FileCommands.FileType(rt, name);
            FileCommands.FileSize(rt, name);
            var d = FileCommands.ReadDir(rt, name);
            if (d != 0)
                FileCommands.CloseDir(rt, d);
            if (!inside)
                continue;
            Close0(FileCommands.WriteFile(rt, name));
            Close0(FileCommands.OpenFile(rt, name));
            FileCommands.CreateDir(rt, name);
            FileCommands.DeleteDir(rt, name);
            FileCommands.DeleteFile(rt, name);
            FileCommands.CopyFile(rt, name, name);
            FileCommands.CopyFile(rt, name, "q");
            FileCommands.CopyFile(rt, "q", name);
        }
        var start = FileCommands.CurrentDir(rt);
        foreach (var name in names)
            FileCommands.ChangeDir(rt, name);
        FileCommands.ChangeDir(rt, start);
        Assert.Equal(start, FileCommands.CurrentDir(rt));
    }

    bool Close0(int handle)
    {
        if (handle != 0)
            FileCommands.CloseFile(rt, handle);
        return true;
    }

    [Fact] public void Writing_to_a_file_that_cannot_be_written_does_not_throw()
    {
        var path = P("ro.txt");
        File.WriteAllText(path, "x");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            Assert.Equal(0, Write("ro.txt"));
            Assert.Equal(0, Open("ro.txt"));
            Assert.True(Read("ro.txt") > 0);
            FileCommands.DeleteFile(rt, "ro.txt");
            FileCommands.CopyFile(rt, "ro.txt", "ro.txt");
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }
}
