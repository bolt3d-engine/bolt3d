using System.Text;
using Bolt.Blitz;
using Bolt.Blitz.Oracle;

namespace Bolt.SideBySide;

/// <summary>
/// <c>SideBySide capture &lt;work-folder&gt; [--milestone 3]</c>: draws every row of a milestone's review page and writes
/// it as a folder of scenes (<see cref="SceneFolders"/>), which <c>SideBySide &lt;work-folder&gt; &lt;output-folder&gt;</c>
/// turns into the page. Milestone 2's rows are the picture-baseline scenes of <c>tests/Bolt.Blitz.SmokeTests/Scenes</c>
/// (by name) and its seven samples/mak programs; Milestone 3's are the Blitz forms of its scene baselines
/// (<see cref="Milestone3Scenes"/>) and its fourteen samples/mak programs (<see cref="MakPatch.Milestone3"/>). The
/// programs are patched by <see cref="MakPatch"/>, in copies in a temporary folder. Each source is drawn three times, one
/// run at a time: on real Blitz3D through the oracle's picture mode, and on Bolt per vertex and per pixel (muted). Both
/// take the picture at the same moment: Bolt runs the oracle's own picture rewrite
/// (<see cref="Blitz3DOracle.PictureProgram"/>), which saves the back buffer at the program's End. A run that fails
/// leaves its picture out and says why in the row's note; a failed Blitz3D run is tried once more.
/// </summary>
static class Capture
{
    const string Corpus = "6beb288cb5962393684a59a4a44ac11524894939";

    /// <summary>How long one Bolt run may take (a Blitz3D run gets 30 s from the oracle). The longest row, 200 frames at 60
    /// a second, takes about 4 s.</summary>
    static readonly TimeSpan BoltLimit = TimeSpan.FromSeconds(60);

    /// <summary>The Quake 3 level scenes in the same folder (<c>bsp-*.bb</c>) are not Milestone 2's: they need the
    /// generated level beside them, and their pictures are in docs/reports/bsp-side-by-side (see docs/reports/bsp.md).</summary>
    const string LevelScenePrefix = "bsp-";

    public static int Run(string work, int milestone)
    {
        if (!Blitz3DOracle.IsAvailable)
        {
            Console.Error.WriteLine("Real Blitz3D was not found: set BOLT_BLITZ3D to the Blitz3D folder.");
            return 1;
        }
        var repository = FindRepository();
        var mak = CorpusMak();
        Directory.CreateDirectory(work);
        var order = new List<string>();
        if (milestone == 2)
        {
            var scenes = Path.Combine(repository, "tests", "Bolt.Blitz.SmokeTests", "Scenes");
            foreach (var file in Directory.GetFiles(scenes, "*.bb").Order(StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (name.StartsWith(LevelScenePrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                order.Add(name);
                Row(work, name, File.ReadAllText(file, Encoding.Latin1), files: null, notes: []);
            }
            foreach (var program in MakPatch.Programs)
                MakRow(work, mak, program, order, MakPatch.Patch);
        }
        else
        {
            foreach (var scene in Milestone3Scenes.All)
            {
                var files = Directory.CreateTempSubdirectory("bolt-sbs-files-").FullName;
                try
                {
                    foreach (var item in scene.Files)
                        CopyItem(item.StartsWith("mak/") ? Path.Combine(mak, item["mak/".Length..]) : Path.Combine(repository, item), files);
                    order.Add(scene.Name);
                    var notes = new List<string> { scene.Note };
                    Row(work, scene.Name, File.ReadAllText(Path.Combine(repository, scene.Source), Encoding.Latin1),
                        scene.Files.Length > 0 ? files : null, notes);
                }
                finally
                {
                    Directory.Delete(files, recursive: true);
                }
            }
            foreach (var program in MakPatch.Milestone3)
                MakRow(work, mak, program.Name, order, source => MakPatch.Patch(source, program));
        }
        Finish(work, order, milestone);
        Console.WriteLine($"{order.Count} rows captured in {work}");
        return 0;
    }

    /// <summary>What ends a capture: the order of the rows, and for Milestone 3 the page's title (Milestone 2's page has
    /// the default title, so a title left in the work folder is removed).</summary>
    internal static void Finish(string work, List<string> order, int milestone)
    {
        File.WriteAllLines(Path.Combine(work, SceneFolders.Order), order);
        var title = Path.Combine(work, SceneFolders.TitleFile);
        if (milestone == 3) File.WriteAllText(title, SideBySidePage.DefaultTitle + ": Milestone 3\n");
        else File.Delete(title);
    }

    /// <summary>One samples/mak program's row, from a copy of its folder (subfolders included). The patched copy is
    /// checked once more here, where it is sent (<see cref="MakPatch.Refusal"/>): one that still starts a sound or
    /// includes a file is not run on either side; its row has the source and a note saying why, and no picture.</summary>
    internal static void MakRow(string work, string mak, string program, List<string> order, Func<string, (string Source, string Note)> patch)
    {
        var copy = Directory.CreateTempSubdirectory("bolt-sbs-mak-").FullName;
        try
        {
            CopyItem(Path.Combine(mak, program), copy);
            var (source, note) = patch(File.ReadAllText(Path.Combine(copy, program + ".bb"), Encoding.Latin1));
            var name = "mak " + program;
            order.Add(name);
            if (MakPatch.Refusal(source) is { } reason)
            {
                Console.Error.WriteLine($"{name}: not run: {reason}");
                var dir = Path.Combine(work, name);
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, SceneFolders.Source), source, Encoding.Latin1);
                foreach (var picture in new[] { SceneFolders.Blitz3D, SceneFolders.BoltVertex, SceneFolders.BoltPixel })
                    File.Delete(Path.Combine(dir, picture));
                File.WriteAllText(Path.Combine(dir, SceneFolders.Note), $"samples/mak/{program}. Not run on either side: {reason}.\n");
                return;
            }
            Row(work, name, source, copy, [$"samples/mak/{program}, changed the same way for both sides:", note]);
        }
        finally
        {
            Directory.Delete(copy, recursive: true);
        }
    }

    /// <summary>Copies a file into <paramref name="to"/>, or a folder's files and subfolders.</summary>
    static void CopyItem(string from, string to)
    {
        if (File.Exists(from))
        {
            File.Copy(from, Path.Combine(to, Path.GetFileName(from)));
            return;
        }
        foreach (var file in Directory.GetFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var dir in Directory.GetDirectories(from))
        {
            var sub = Path.Combine(to, Path.GetFileName(dir));
            Directory.CreateDirectory(sub);
            CopyItem(dir, sub);
        }
    }

    /// <summary>Draws one row into <c>work/name</c>. <paramref name="files"/> is the program's folder (its media), copied
    /// next to the program for each run; null for none. A program that still starts a sound or includes a file
    /// (<see cref="MakPatch.Refusal"/>) is not run on either side: its row has the source and a note, no picture.</summary>
    internal static void Row(string work, string name, string source, string? files, List<string> notes)
    {
        var dir = Path.Combine(work, name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, SceneFolders.Source), source, Encoding.Latin1);
        if (MakPatch.Refusal(source) is { } reason)   // every program is sent from here: the scenes' too
        {
            Console.Error.WriteLine($"{name}: not run: {reason}");
            foreach (var picture in new[] { SceneFolders.Blitz3D, SceneFolders.BoltVertex, SceneFolders.BoltPixel })
                File.Delete(Path.Combine(dir, picture));
            File.WriteAllText(Path.Combine(dir, SceneFolders.Note), $"Not run on either side: {reason}.\n");
            return;
        }
        Console.WriteLine($"{name}: Blitz3D");
        Save(dir, SceneFolders.Blitz3D, Blitz3DPicture(source, files, notes));
        Console.WriteLine($"{name}: Bolt per vertex");
        Save(dir, SceneFolders.BoltVertex, BoltPicture(source, files, perPixel: false, notes));
        Console.WriteLine($"{name}: Bolt per pixel");
        Save(dir, SceneFolders.BoltPixel, BoltPicture(source, files, perPixel: true, notes));
        var note = Path.Combine(dir, SceneFolders.Note);
        if (notes.Count > 0) File.WriteAllText(note, string.Join('\n', notes) + "\n");
        else File.Delete(note);
    }

    static void Save(string dir, string file, byte[]? bmp)
    {
        var path = Path.Combine(dir, file);
        if (bmp is null) File.Delete(path);
        else File.WriteAllBytes(path, bmp);
    }

    static byte[]? Blitz3DPicture(string source, string? files, List<string> notes)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return Blitz3DOracle.RunPicture(source, timeoutMs: 30000, files: files);
            }
            catch (OracleException e)
            {
                var refused = e.ProcessId == 0;
                if (refused || attempt == 2)
                {
                    notes.Add($"Blitz3D: no picture ({(refused ? "refused" : $"failed twice")}): {e.Message}");
                    return null;
                }
                Console.Error.WriteLine($"  Blitz3D run failed, trying once more: {e.Message}");
            }
        }
    }

    /// <summary>The picture Bolt draws, muted, saved by the same rewrite at the same End, in a temporary folder holding a
    /// copy of <paramref name="files"/>; null (and a note) when the run fails. A run still going after
    /// <see cref="BoltLimit"/> (a hung program) cannot be stopped from outside the program's thread, so this process, the
    /// capture itself, then exits with code 3, taking the run's window with it; the rows already captured stay in the work
    /// folder. Nothing but this process is ever ended.</summary>
    static byte[]? BoltPicture(string source, string? files, bool perPixel, List<string> notes)
    {
        var mode = perPixel ? "per pixel" : "per vertex";
        var dir = Directory.CreateTempSubdirectory("bolt-sbs-").FullName;
        try
        {
            if (files is not null)
                CopyItem(files, dir);
            var picture = Path.Combine(dir, "bolt-picture.bmp");
            var program = Path.Combine(dir, "program.bb");
            File.WriteAllText(program, Blitz3DOracle.PictureProgram(source, picture), Encoding.Latin1);
            var options = new BlitzRunOptions { Debug = false, PixelLighting = perPixel, WorkingDirectory = dir, Mute = true, Fullscreen = FullscreenChoice.Never };
            var host = new WindowHost(options) { WaitAtEnd = false, Transcript = new StringWriter() };
            options.Host = host;
            try
            {
                using var limit = new RunLimit(BoltLimit, () =>
                {
                    Console.Error.WriteLine($"Bolt {mode}: the run did not end within {BoltLimit.TotalSeconds:0} s. The capture stops here (exit code 3).");
                    Environment.Exit(3);
                });
                BlitzProgram.Load(program, options).Run();
            }
            finally
            {
                host.Dispose();
            }
            if (File.Exists(picture))
                return File.ReadAllBytes(picture);
            notes.Add($"Bolt {mode}: no picture (the program ended without saving one).");
        }
        catch (Exception e) when (e is BlitzRuntimeException or BlitzCompileException)
        {
            notes.Add($"Bolt {mode}: no picture: {e.Message}");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
        return null;
    }

    static string FindRepository()
    {
        foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "Bolt.sln")))
                    return dir.FullName;
        throw new InvalidOperationException("Run from inside the Bolt repository (Bolt.sln was not found above this folder).");
    }

    static string CorpusMak()
    {
        var root = Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR");
        if (string.IsNullOrWhiteSpace(root))
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bolt", "corpus", Corpus);
        var mak = Path.Combine(root, "_release", "samples", "mak");
        return Directory.Exists(mak)
            ? mak
            : throw new InvalidOperationException($"The corpus is not at {root}: run the Bolt.Blitz tests once, or set BOLT_CORPUS_DIR.");
    }
}
