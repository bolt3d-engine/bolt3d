namespace Bolt.Blitz.Tests.Commands;

/// <summary>The save rule of an exported game (<see cref="BlitzRunOptions.SaveFolder"/>, docs/blitz-differences.md "How an
/// exported game saves"), one test or more for each row of its table. The game folder is made read-only, as an installed
/// app's is, so a command that wrote into it would fail; the save folder does not exist until something is written.</summary>
public sealed class SaveFolderTests : IDisposable
{
    readonly string top = Path.Combine(Path.GetTempPath(), "bolt-saves-" + Guid.NewGuid().ToString("N"));
    readonly string game, saves;
    readonly BlitzRuntime rt;

    public SaveFolderTests()
    {
        game = Path.Combine(top, "game");
        saves = Path.Combine(top, "saves");
        Directory.CreateDirectory(Path.Combine(game, "media"));
        File.WriteAllText(Path.Combine(game, "save.dat"), "packed");
        File.WriteAllText(Path.Combine(game, "media", "level.txt"), "level 1");
        File.WriteAllBytes(Path.Combine(game, "media", "pic.bmp"), Bmp(4, 2));
        ReadOnly(game, true);
        rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions { WorkingDirectory = game, SaveFolder = saves });
    }

    public void Dispose()
    {
        rt.Dispose();
        ReadOnly(game, false);
        Directory.Delete(top, true);
    }

    /// <summary>Makes the folder and everything in it read-only (or writable again).</summary>
    static void ReadOnly(string folder, bool on)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            SetReadOnly(file, on, directory: false);
        foreach (var directory in Directory.EnumerateDirectories(folder, "*", SearchOption.AllDirectories).Prepend(folder))
            SetReadOnly(directory, on, directory: true);
    }

    static void SetReadOnly(string path, bool on, bool directory)
    {
        if (OperatingSystem.IsWindows())
        {
            if (!directory)
                File.SetAttributes(path, on ? FileAttributes.ReadOnly : FileAttributes.Normal);
            return;
        }
        var mode = UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
        if (directory)
            mode |= UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        if (!on)
            mode |= UnixFileMode.UserWrite;
        File.SetUnixFileMode(path, mode);
    }

    static byte[] Bmp(int width, int height) =>
        BmpWriter.Encode(new Bolt.Color[width * height], width, height);

    string G(string name) => Path.Combine(game, name.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar));
    string S(string name) => Path.Combine(saves, name.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar));

    int WriteText(string name, string text)
    {
        var f = FileCommands.WriteFile(rt, name);
        if (f == 0)
            return 0;
        StreamCommands.WriteLine(rt, f, text);
        FileCommands.CloseFile(rt, f);
        return 1;
    }

    string? ReadText(string name)
    {
        var f = FileCommands.ReadFile(rt, name);
        if (f == 0)
            return null;
        var line = StreamCommands.ReadLine(rt, f);
        FileCommands.CloseFile(rt, f);
        return line;
    }

    List<string> List(string dir)
    {
        var d = FileCommands.ReadDir(rt, dir);
        Assert.NotEqual(0, d);
        var names = new List<string>();
        for (var name = FileCommands.NextFile(rt, d); name.Length > 0; name = FileCommands.NextFile(rt, d))
            names.Add(name);
        FileCommands.CloseDir(rt, d);
        return names;
    }

    [Fact] public void The_game_folder_is_really_read_only()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
            return;
        Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(G("probe"), "x"));
    }

    // ---- ReadFile, LoadImage and all other loading, FileType, FileSize: the saved file if there is one, else the packed one ----

    [Fact] public void Reading_finds_the_packed_file_until_one_is_saved()
    {
        Assert.Equal("packed", ReadText("save.dat"));
        Assert.Equal(1, WriteText("save.dat", "saved"));
        Assert.Equal("saved", ReadText("save.dat"));
        Assert.Equal("packed", File.ReadAllText(G("save.dat")));
        Assert.Equal("saved\r\n", File.ReadAllText(S("save.dat")));
    }

    [Fact] public void FileType_and_FileSize_see_both_folders()
    {
        Assert.Equal(1, FileCommands.FileType(rt, "save.dat"));
        Assert.Equal(2, FileCommands.FileType(rt, "media"));
        Assert.Equal(6, FileCommands.FileSize(rt, "save.dat"));
        Assert.Equal(1, WriteText("save.dat", "a much longer saved line"));
        Assert.Equal(26, FileCommands.FileSize(rt, "save.dat"));
        Assert.Equal(1, WriteText("only-saved.dat", "x"));
        Assert.Equal(1, FileCommands.FileType(rt, "only-saved.dat"));
        Assert.Equal(3, FileCommands.FileSize(rt, "ONLY-SAVED.DAT"));
        Assert.Equal(26, FileCommands.FileSize(rt, "save.*"));          // a wildcard: the saved folder's match first
        Assert.Equal(7, FileCommands.FileSize(rt, "media\\*.txt"));     // only the game folder has one
    }

    // LoadImage, LoadTexture, LoadMesh and LoadSound in a window: Bolt.Blitz.SmokeTests SaveFolderTests

    [Fact] public void Loading_commands_take_the_reading_form()
    {
        Assert.Equal(G("media/level.txt"), BlitzPath.ResolveForReading(rt, "media\\level.txt"));
        Directory.CreateDirectory(S("media"));
        File.WriteAllText(S("media/level.txt"), "level 2");
        Assert.Equal(S("media/level.txt"), BlitzPath.ResolveForReading(rt, "media\\level.txt"));
        Assert.Equal(G("media/other.txt"), BlitzPath.ResolveForReading(rt, "media\\other.txt"));   // missing in both: the game's name
    }

    [Fact] public void Files_named_inside_models_follow_the_reading_rule()
    {
        var lookup = BlitzPath.ModelFileLookup(rt);
        Assert.NotNull(lookup);
        Assert.Equal(G("media/level.txt"), lookup(G("media/level.txt")));
        Assert.Equal(G("media/level.txt"), lookup(S("media/level.txt")));     // a model read from the save folder names a file beside it
        Directory.CreateDirectory(S("media"));
        File.WriteAllText(S("media/level.txt"), "level 2");
        Assert.Equal(S("media/level.txt"), lookup(G("media/level.txt")));
        var elsewhere = Path.Combine(top, "elsewhere.png");
        Assert.Equal(elsewhere, lookup(elsewhere));
    }

    // ---- WriteFile, SaveBuffer, SaveImage, CreateDir: in the save folder; folders the game has are made there when needed ----

    [Fact] public void Writing_goes_to_the_save_folder_which_is_made_on_the_first_write()
    {
        Assert.False(Directory.Exists(saves));
        Assert.Equal(1, WriteText("new.dat", "hello"));
        Assert.True(File.Exists(S("new.dat")));
        Assert.False(File.Exists(G("new.dat")));
    }

    [Fact] public void Writing_into_a_folder_of_the_game_makes_it_in_the_save_folder()
    {
        Assert.Equal(1, WriteText("Media\\progress.txt", "3"));
        Assert.True(File.Exists(S("media/progress.txt")));
        Assert.Equal("3", ReadText("media/progress.txt"));
    }

    [Fact] public void Writing_into_a_folder_neither_has_fails_as_without_a_save_folder()
    {
        Assert.Equal(0, FileCommands.WriteFile(rt, "nowhere\\x.dat"));
        Assert.False(Directory.Exists(S("nowhere")));
    }

    [Fact] public void SaveBuffer_and_SaveImage_write_to_the_save_folder()
    {
        Assert.Equal(1, PixelCommands.Save(rt, new Bolt.Color[6], 3, 2, "shot.bmp"));
        Assert.Equal(1, PixelCommands.Save(rt, new Bolt.Color[6], 3, 2, "media\\pic.bmp"));
        Assert.True(File.Exists(S("shot.bmp")));
        Assert.True(File.Exists(S("media/pic.bmp")));
        Assert.Equal(Bmp(3, 2), File.ReadAllBytes(BlitzPath.ResolveForReading(rt, "media/pic.bmp")));   // the saved one now
        Assert.Equal(Bmp(4, 2), File.ReadAllBytes(G("media/pic.bmp")));
    }

    [Fact] public void CreateDir_makes_the_folder_in_the_save_folder_and_files_can_be_written_into_it()
    {
        FileCommands.CreateDir(rt, "profiles");
        Assert.True(Directory.Exists(S("profiles")));
        Assert.Equal(2, FileCommands.FileType(rt, "profiles"));
        Assert.Equal(1, WriteText("profiles\\ann.dat", "ann"));
        FileCommands.CreateDir(rt, "media\\saves");                     // below a folder only the game has
        Assert.True(Directory.Exists(S("media/saves")));
        FileCommands.CreateDir(rt, "no\\such");                         // one level only, as before
        Assert.False(Directory.Exists(S("no")));
    }

    // ---- OpenFile: a packed file is copied to the save folder first ----

    [Fact] public void OpenFile_copies_the_packed_file_and_changes_only_the_copy()
    {
        var f = FileCommands.OpenFile(rt, "media\\level.txt");
        Assert.NotEqual(0, f);
        Assert.Equal("level 1", StreamCommands.ReadLine(rt, f));
        FileCommands.SeekFile(rt, f, 6);
        StreamCommands.WriteByte(rt, f, '9');
        FileCommands.CloseFile(rt, f);
        Assert.Equal("level 9", File.ReadAllText(S("media/level.txt")));
        Assert.Equal("level 1", File.ReadAllText(G("media/level.txt")));
        Assert.Equal("level 9", ReadText("media/level.txt"));
        Assert.Equal(0, FileCommands.OpenFile(rt, "missing.dat"));     // still not made
        Assert.False(File.Exists(S("missing.dat")));
    }

    [Fact] public void OpenFile_of_a_saved_file_opens_it_as_it_is()
    {
        Assert.Equal(1, WriteText("save.dat", "mine"));
        var f = FileCommands.OpenFile(rt, "save.dat");
        Assert.Equal("mine", StreamCommands.ReadLine(rt, f));
        FileCommands.CloseFile(rt, f);
    }

    // ---- CopyFile: reads by the first rule, writes by the second ----

    [Fact] public void CopyFile_reads_by_the_reading_rule_and_writes_to_the_save_folder()
    {
        FileCommands.CopyFile(rt, "save.dat", "backup.dat");
        Assert.Equal("packed", File.ReadAllText(S("backup.dat")));
        Assert.Equal(1, WriteText("save.dat", "saved"));
        FileCommands.CopyFile(rt, "save.dat", "media\\backup.dat");
        Assert.Equal("saved\r\n", File.ReadAllText(S("media/backup.dat")));
        FileCommands.CopyFile(rt, "media\\level.txt", "media\\level.txt");   // onto itself: the game's to the save folder
        Assert.Equal("level 1", File.ReadAllText(S("media/level.txt")));
    }

    // ---- ReadDir: both folders together, each name once ----

    [Fact] public void ReadDir_lists_both_folders_each_name_once()
    {
        Assert.Equal([".", "..", "media", "save.dat"], List("."));
        Assert.Equal(1, WriteText("save.dat", "saved"));
        Assert.Equal(1, WriteText("zz.dat", "z"));
        Assert.Equal(1, WriteText("Media\\a.txt", "a"));
        Assert.Equal([".", "..", "media", "save.dat", "zz.dat"], List("."));
        Assert.Equal([".", "..", "a.txt", "level.txt", "pic.bmp"], List("media"));
        FileCommands.CreateDir(rt, "profiles");
        Assert.Equal([".", ".."], List("profiles"));                   // a folder only the save folder has
        Assert.Equal(0, FileCommands.ReadDir(rt, "nowhere"));
    }

    // ---- DeleteFile, DeleteDir: only in the save folder; a packed file stays ----

    [Fact] public void DeleteFile_removes_the_saved_file_and_the_packed_one_comes_back()
    {
        Assert.Equal(1, WriteText("save.dat", "saved"));
        FileCommands.DeleteFile(rt, "save.dat");
        Assert.False(File.Exists(S("save.dat")));
        Assert.Equal("packed", ReadText("save.dat"));
        FileCommands.DeleteFile(rt, "save.dat");                        // only the packed one: it stays
        Assert.True(File.Exists(G("save.dat")));
        Assert.Equal(1, FileCommands.FileType(rt, "save.dat"));
    }

    [Fact] public void DeleteDir_removes_only_a_folder_of_the_save_folder()
    {
        FileCommands.CreateDir(rt, "profiles");
        FileCommands.DeleteDir(rt, "profiles");
        Assert.False(Directory.Exists(S("profiles")));
        Assert.Equal(0, FileCommands.FileType(rt, "profiles"));
        FileCommands.CreateDir(rt, "empty");
        FileCommands.DeleteDir(rt, "media");                            // the game's: stays
        Assert.True(Directory.Exists(G("media")));
        Assert.Equal(2, FileCommands.FileType(rt, "media"));
    }

    // ---- CurrentDir, ChangeDir, SystemProperty("appdir"): the packed game folder; full paths into it follow the rules ----

    [Fact] public void CurrentDir_and_appdir_are_the_game_folder()
    {
        var withSeparator = game + Path.DirectorySeparatorChar;
        Assert.Equal(withSeparator, FileCommands.CurrentDir(rt));
        Assert.Equal(withSeparator.Replace('/', '\\'), SystemCommands.SystemProperty(rt, "appdir"));
    }

    [Fact] public void ChangeDir_moves_about_the_game_folder_and_the_rules_still_hold()
    {
        FileCommands.ChangeDir(rt, "media");
        Assert.Equal(G("media") + Path.DirectorySeparatorChar, FileCommands.CurrentDir(rt));
        Assert.Equal("level 1", ReadText("level.txt"));
        Assert.Equal(1, WriteText("here.txt", "h"));
        Assert.True(File.Exists(S("media/here.txt")));
        FileCommands.ChangeDir(rt, "..");
        FileCommands.CreateDir(rt, "profiles");
        FileCommands.ChangeDir(rt, "profiles");                         // a folder only the save folder has
        Assert.Equal(G("profiles") + Path.DirectorySeparatorChar, FileCommands.CurrentDir(rt));
        Assert.Equal(1, WriteText("ann.dat", "ann"));
        Assert.True(File.Exists(S("profiles/ann.dat")));
    }

    [Fact] public void A_full_path_into_the_game_folder_follows_the_rules()
    {
        Assert.Equal(1, WriteText(G("save.dat"), "saved"));
        Assert.Equal("saved\r\n", File.ReadAllText(S("save.dat")));
        Assert.Equal("saved", ReadText(G("save.dat").Replace('/', '\\')));
        Assert.Equal("packed", File.ReadAllText(G("save.dat")));
    }

    // ---- a full path elsewhere: untouched ----

    [Fact] public void A_full_path_elsewhere_is_untouched()
    {
        var other = Path.Combine(top, "other");
        Directory.CreateDirectory(other);
        var file = Path.Combine(other, "settings.ini");
        Assert.Equal(1, WriteText(file, "volume=3"));
        Assert.True(File.Exists(file));
        Assert.Equal("volume=3", ReadText(file));
        FileCommands.DeleteFile(rt, file);
        Assert.False(File.Exists(file));
        Assert.False(Directory.Exists(saves));                          // nothing went to the save folder
    }

    [Fact] public void A_full_path_into_the_save_folder_is_untouched()
    {
        Assert.Equal(1, WriteText("save.dat", "saved"));
        Assert.Equal("saved", ReadText(S("save.dat")));
        Assert.Equal(S("save.dat"), BlitzPath.ResolveForWriting(rt, S("save.dat")));
    }

    // ---- without a save folder, as before ----

    [Fact] public void Without_a_save_folder_files_are_read_and_written_beside_the_program()
    {
        var beside = Path.Combine(top, "beside");
        Directory.CreateDirectory(beside);
        using var plain = new BlitzRuntime(new TestHost(), new BlitzRunOptions { WorkingDirectory = beside });
        var f = FileCommands.WriteFile(plain, "save.dat");
        Assert.NotEqual(0, f);
        FileCommands.CloseFile(plain, f);
        Assert.True(File.Exists(Path.Combine(beside, "save.dat")));
        Assert.Null(BlitzPath.ModelFileLookup(plain));
        Assert.Equal(BlitzPath.Resolve(plain, "a\\b"), BlitzPath.ResolveForReading(plain, "a\\b"));
        Assert.Equal(BlitzPath.Resolve(plain, "a\\b"), BlitzPath.ResolveForWriting(plain, "a\\b"));
        Assert.False(Directory.Exists(saves));
    }
}
