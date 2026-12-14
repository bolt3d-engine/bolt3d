using Bolt.Export.Packaging;

namespace Bolt.Export.Tests;

/// <summary><c>export.json</c>: what the first export writes, and what every later one accepts.</summary>
public class ExportJsonTests
{
    [Theory]
    [InlineData("Cargo Hill", "cargo-hill")]
    [InlineData("  Café   Ölmühle 2 ", "cafe-olmuhle-2")]
    [InlineData("Ракета", "game")]
    [InlineData("TENSILE!", "tensile")]
    public void Ids_are_made_of_the_name(string name, string slug)
    {
        Assert.Equal(slug, ExportJson.Slug(name));
        var id = ExportJson.NewId(name);
        Assert.Matches("^" + slug + "-[a-z0-9]{4}$", id);
    }

    [Fact]
    public void The_default_is_named_after_the_folder_for_main_bb_and_after_the_file_otherwise()
    {
        using var folder = new TempFolder();
        var sub = folder.Folder("Space Race");
        Assert.Equal("Space Race", ExportJson.Default(Path.Combine(sub, "main.bb")).Settings.Name);
        Assert.Equal("rocket", ExportJson.Default(Path.Combine(sub, "rocket.bb")).Settings.Name);
        var d = ExportJson.Default(Path.Combine(sub, "main.bb"));
        Assert.Equal(("main.bb", "1.0", null, true, false, "program", 60),
            (d.Program, d.Settings.Version, d.Icon, d.Settings.Compat3D, d.Settings.PixelLighting, d.Settings.Fullscreen, d.Settings.Refresh));
    }

    [Fact]
    public void What_is_written_reads_back_the_same()
    {
        using var folder = new TempFolder();
        var file = new ExportFile("game.bb",
            new ExportSettings { Id = "a-b-1", Name = "Sœur \"Ω\"", Version = "2.1.3", Compat3D = false, PixelLighting = true, Fullscreen = "never", Refresh = 0 },
            "art/icon.png", ["shots", "*.cfg"]);
        var path = folder.File(ExportJson.FileName, ExportJson.Format(file));
        var back = ExportJson.Read(path);
        Assert.Equal(file.Settings, back.Settings);
        Assert.Equal((file.Program, file.Icon), (back.Program, back.Icon));
        Assert.Equal(file.Exclude, back.Exclude);
        Assert.Contains("Sœur", File.ReadAllText(path));   // readable, not escaped
    }

    [Theory]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "extra": 1 }""", "unknown entry \"extra\"")]
    [InlineData("""{ "id": "a", "name": "A", "version": "1.0" }""", "needs the entry \"program\"")]
    [InlineData("""{ "program": "main.bb", "name": "A", "version": "1.0" }""", "needs the entry \"id\"")]
    [InlineData("""{ "program": "main.bb", "id": "a", "version": "1.0" }""", "needs the entry \"name\"")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A" }""", "needs the entry \"version\"")]
    [InlineData("""{ "program": "main.txt", "id": "a", "name": "A", "version": "1.0" }""", "\"program\" must be")]
    [InlineData("""{ "program": "src/main.bb", "id": "a", "name": "A", "version": "1.0" }""", "\"program\" must be")]
    [InlineData("""{ "program": "main.bb", "id": "a b", "name": "A", "version": "1.0" }""", "\"id\" may have only")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "", "version": "1.0" }""", "\"name\" is empty")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "one" }""", "\"version\" must be")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": 1.0 }""", "\"version\" must be text")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "icon": "icon.ico" }""", "\"icon\" must be a .png")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "icon": "../icon.png" }""", "\"icon\" must be a file in")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "exclude": "shots" }""", "\"exclude\" must be a list")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "exclude": ["../x"] }""", "relative to the program")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "compat3d": "yes" }""", "\"compat3d\" must be true or false")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "fullscreen": "maybe" }""", "\"fullscreen\" must be")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "refresh": 5000 }""", "\"refresh\" must be")]
    [InlineData("""{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "refresh": 60.5 }""", "\"refresh\" must be")]
    [InlineData("""{ "program": "main.bb", "id": "a", "id": "b", "name": "A", "version": "1.0" }""", "\"id\" twice")]
    [InlineData("""[ "main.bb" ]""", "must be one object")]
    [InlineData("""{ "program": "main.bb", """, "is not valid JSON")]
    public void A_wrong_entry_is_named(string json, string message)
    {
        using var folder = new TempFolder();
        var path = folder.File(ExportJson.FileName, json);
        var e = Assert.Throws<ExportException>(() => ExportJson.Read(path));
        Assert.Contains(message, e.Message);
        Assert.StartsWith("export.json ", e.Message);
        Assert.Equal(1, e.ExitCode);
    }

    [Fact]
    public void The_five_games_have_an_export_json_that_leaves_their_saves_out()
    {
        var games = Path.Combine(Repo.Root, "samples", "blitz", "games");
        var ids = new HashSet<string>();
        foreach (var game in Directory.GetDirectories(games))
        {
            var file = ExportJson.Read(Path.Combine(game, ExportJson.FileName));
            Assert.Equal("main.bb", file.Program);
            Assert.True(ids.Add(file.Settings.Id));
            // Every file the game writes for itself is left out: what its .gitignore names.
            var ignored = File.ReadAllLines(Path.Combine(game, ".gitignore")).Select(l => l.Trim().TrimEnd('/')).Where(l => l.Length > 0);
            foreach (var name in ignored) Assert.Contains(name, file.Exclude);
        }
        Assert.Equal(5, ids.Count);
    }
}
