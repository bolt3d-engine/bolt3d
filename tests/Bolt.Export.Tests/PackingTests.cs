using System.Diagnostics;
using Bolt.Export.Packaging;
using Bolt.Export.Packing;

namespace Bolt.Export.Tests;

/// <summary>Packing: what goes into an app, what is left out, links, limits and odd names.</summary>
public class PackingTests
{
    static List<string> Names(PackResult pack) => pack.Files.Select(f => f.Name).ToList();

    static PackResult Collect(TempFolder folder, PackOptions? options = null) =>
        MediaPacker.Collect(folder.Path, (options ?? new PackOptions()) with { AskGit = options?.AskGit ?? false });

    [Fact]
    public void Everything_but_sources_hidden_files_export_json_and_the_export_folder_is_packed()
    {
        using var folder = new TempFolder();
        folder.File("main.bb");
        folder.File("src/player.BB");
        folder.File("media/ship.png", "12345");
        folder.File("media/.DS_Store");
        folder.File(".git/config");
        folder.File(".hidden");
        folder.File("export.json", "{}");
        folder.File("export/macos-arm64/Old.app/x");
        folder.File("levels/export/kept.txt");   // only the program's own export folder is left out
        folder.File("README.md");
        var pack = Collect(folder);
        Assert.Equal(["README.md", "levels/export/kept.txt", "media/ship.png"], Names(pack));
        Assert.Equal(1 + 1 + 5, pack.Size);
        Assert.Empty(pack.Warnings);
    }

    [Fact]
    public void A_preferences_file_beside_the_program_is_not_packed()
    {
        using var folder = new TempFolder();
        folder.File("main.bb");
        folder.File(".prefs", "volume = 0.6\n");
        Assert.DoesNotContain(".prefs", Names(Collect(folder)));
    }

    [Fact]
    public void Tweaks_cfg_is_packed_so_the_tuned_values_ship_with_the_game()
    {
        using var folder = new TempFolder();
        folder.File("main.bb");
        folder.File("tweaks.cfg", "player/jump = 9\n");
        Assert.Contains("tweaks.cfg", Names(Collect(folder)));
    }

    [Fact]
    public void Exclude_takes_names_relative_to_the_program_with_stars()
    {
        using var folder = new TempFolder();
        folder.File("shots/a.bmp");
        folder.File("shots/deep/b.bmp");
        folder.File("progress.cfg");
        folder.File("media/notes.cfg");
        folder.File("media/Draft-1.png");
        folder.File("media/final.png");
        folder.File("Settings.CFG");
        var pack = Collect(folder, new PackOptions { Exclude = ["shots", "*.cfg", "media/draft-*", "./nothing/"] });
        Assert.Equal(["media/final.png", "media/notes.cfg"], Names(pack));
    }

    [Fact]
    public void The_out_folder_inside_the_program_is_left_out()
    {
        using var folder = new TempFolder();
        folder.File("dist/old/app");
        folder.File("media/a.png");
        var pack = Collect(folder, new PackOptions { ExcludeFolders = [Path.Combine(folder.Path, "dist")] });
        Assert.Equal(["media/a.png"], Names(pack));
    }

    [Fact]
    public void Odd_names_with_spaces_and_accents_are_packed_as_they_are()
    {
        using var folder = new TempFolder();
        folder.File("média/Été à l'île (1).ogg", "ogg");
        folder.File("my levels/level #1 & 2.txt", "lvl");
        folder.File("ракета.png", "png");
        var pack = Collect(folder);
        Assert.Equal(3, pack.Files.Count);
        using var target = new TempFolder();
        MediaPacker.CopyTo(pack, target.Path);
        foreach (var file in pack.Files)
            Assert.Equal(File.ReadAllText(file.Source), File.ReadAllText(Path.Combine(target.Path, file.Name)));
        Assert.Contains(pack.Files, f => f.Name.Normalize() == "média/Été à l'île (1).ogg".Normalize());
    }

    [Fact]
    public void Names_that_look_private_are_named_in_a_warning()
    {
        using var folder = new TempFolder();
        folder.File("save1.dat");
        folder.File("game.SAV");
        folder.File("progress.cfg");
        folder.File("settings.ini");
        folder.File("data/highscores.txt");
        folder.File("keys/server.key");
        folder.File("keys/cert.pem");
        folder.File("media/ship.png");
        var warning = Assert.Single(Collect(folder).Warnings);
        foreach (var name in new[] { "save1.dat", "game.SAV", "progress.cfg", "settings.ini", "data/highscores.txt", "keys/server.key", "keys/cert.pem" })
            Assert.Contains(name, warning);
        Assert.DoesNotContain("ship.png", warning);
        Assert.Contains("\"exclude\"", warning);
    }

    [Fact]
    public void Files_git_ignores_are_named_in_a_warning()
    {
        using var folder = new TempFolder();
        if (!Git(folder.Path, "init", "-q")) return;   // no git here
        folder.File(".gitignore", "*.log\nscratch/\n");
        folder.File("debug.log");
        folder.File("scratch/notes.txt");
        folder.File("media/ship.png");
        var pack = Collect(folder, new PackOptions { AskGit = true });
        var warning = Assert.Single(pack.Warnings);
        Assert.Contains("Git ignores these", warning);
        Assert.Contains("debug.log", warning);
        Assert.Contains("scratch/notes.txt", warning);
        Assert.DoesNotContain("ship.png", warning);
        Assert.Equal(3, pack.Files.Count);   // named, still packed
    }

    [Fact]
    public void Links_are_packed_only_when_they_stay_inside()
    {
        if (OperatingSystem.IsWindows()) return;   // making links needs extra rights there
        using var outside = new TempFolder();
        var secret = outside.File("secret.txt", "secret");
        using var folder = new TempFolder();
        folder.File("media/real.png", "png");
        File.CreateSymbolicLink(Path.Combine(folder.Path, "same.png"), Path.Combine("media", "real.png"));
        Directory.CreateSymbolicLink(Path.Combine(folder.Path, "art"), Path.Combine(folder.Path, "media"));
        File.CreateSymbolicLink(Path.Combine(folder.Path, "stolen.txt"), secret);
        Directory.CreateSymbolicLink(Path.Combine(folder.Path, "outside"), outside.Path);
        File.CreateSymbolicLink(Path.Combine(folder.Path, "broken.png"), Path.Combine(folder.Path, "nothing.png"));
        Directory.CreateSymbolicLink(Path.Combine(folder.Path, "media", "loop"), folder.Path);
        var pack = Collect(folder);
        Assert.Equal(["art/real.png", "media/real.png", "same.png"], Names(pack));
        Assert.Equal("png", File.ReadAllText(pack.Files.Single(f => f.Name == "same.png").Source));
        Assert.Contains(pack.Warnings, w => w.Contains("stolen.txt") && w.Contains("outside the program's folder"));
        Assert.Contains(pack.Warnings, w => w.Contains("link outside ") && w.Contains("outside the program's folder"));
        Assert.Contains(pack.Warnings, w => w.Contains("broken.png") && w.Contains("leads nowhere"));
        Assert.Contains(pack.Warnings, w => w.Contains("media/loop") && w.Contains("leads back"));
    }

    [Fact]
    public void A_program_reached_through_a_link_packs_the_same()
    {
        if (OperatingSystem.IsWindows()) return;
        using var folder = new TempFolder();
        var real = folder.Folder("real");
        File.WriteAllText(Path.Combine(real, "a.png"), "a");
        var link = Path.Combine(folder.Path, "via");
        Directory.CreateSymbolicLink(link, real);
        Assert.Equal(["a.png"], Names(MediaPacker.Collect(link, new PackOptions { AskGit = false })));
    }

    [Fact]
    public void More_files_or_bytes_than_the_limits_stop_unless_allowed()
    {
        using var folder = new TempFolder();
        for (var i = 0; i < 6; i++) folder.File($"media/{i}.txt", "0123456789");
        var files = Assert.Throws<ExportException>(() => Collect(folder, new PackOptions { MaxFiles = 5 }));
        Assert.Contains("more than 5 files", files.Message);
        Assert.Contains("--allow-large", files.Message);
        Assert.Equal(1, files.ExitCode);
        var bytes = Assert.Throws<ExportException>(() => Collect(folder, new PackOptions { MaxBytes = 50 }));
        Assert.Contains("more than 50 bytes", bytes.Message);
        Assert.Equal(6, Collect(folder, new PackOptions { MaxFiles = 5, MaxBytes = 50, AllowLarge = true }).Files.Count);
        Assert.Equal(20_000, new PackOptions().MaxFiles);
        Assert.Equal(1L << 30, new PackOptions().MaxBytes);
    }

    [Fact]
    public void A_home_folder_a_folder_above_it_and_a_root_are_refused()
    {
        using var folder = new TempFolder();
        var home = folder.Folder("Users/me");
        Assert.Contains("your home folder", Assert.Throws<ExportException>(() =>
            MediaPacker.Collect(home, new PackOptions { HomeFolder = home, AskGit = false })).Message);
        Assert.Contains("above your home folder", Assert.Throws<ExportException>(() =>
            MediaPacker.Collect(Path.Combine(folder.Path, "Users"), new PackOptions { HomeFolder = home, AskGit = false })).Message);
        Assert.Contains("root of a disk", Assert.Throws<ExportException>(() =>
            MediaPacker.Collect(Path.GetPathRoot(folder.Path)!, new PackOptions { HomeFolder = home, AskGit = false })).Message);
        folder.File("Users/me/game/a.png");
        Assert.Single(MediaPacker.Collect(Path.Combine(home, "game"), new PackOptions { HomeFolder = home, AskGit = false }).Files);
    }

    [Theory]
    [InlineData("../shared/a.png", true)]
    [InlineData("..\\shared\\a.png", true)]
    [InlineData("/Users/me/a.png", true)]
    [InlineData("\\media\\a.png", true)]
    [InlineData("C:\\Games\\a.png", true)]
    [InlineData("d:/a.png", true)]
    [InlineData("\\\\server\\share", true)]
    [InlineData("\\Windows\\x.png", true)]
    [InlineData("..\\media\\a.png", true)]
    [InlineData("C:\\Program Files\\My Game\\a.png", true)]
    [InlineData("\\ZXCVBNM,./", false)]
    [InlineData("/what?", false)]
    [InlineData("\\Score: 10", false)]
    [InlineData("media/a.png", false)]
    [InlineData("/", false)]
    [InlineData("..", false)]
    [InlineData(".", false)]
    [InlineData("A:", false)]
    [InlineData("Score: ", false)]
    public void Fixed_paths_are_told_from_other_strings(string text, bool isFixed) => Assert.Equal(isFixed, FixedPaths.IsFixed(text));

    [Theory]
    [InlineData(0, "0 bytes")]
    [InlineData(1, "1 byte")]
    [InlineData(1500, "1 KB")]
    [InlineData(9_017_753, "8.6 MB")]
    [InlineData(1_288_490_189, "1.2 GB")]
    public void Sizes_read_plainly(long bytes, string text) => Assert.Equal(text, Sizes.Format(bytes));

    static bool Git(string folder, params string[] args)
    {
        try
        {
            var start = new ProcessStartInfo("git") { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args) start.ArgumentList.Add(a);
            using var git = Process.Start(start)!;
            git.WaitForExit();
            return git.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }
}
