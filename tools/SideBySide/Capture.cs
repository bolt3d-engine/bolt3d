using System.Text;
using Bolt.Blitz;
using Bolt.Blitz.Oracle;

namespace Bolt.SideBySide;

/// <summary>
/// <c>SideBySide capture &lt;work-folder&gt;</c>: draws every row of the Milestone 2 review page and writes it as a folder
/// of scenes (<see cref="SceneFolders"/>), which <c>SideBySide &lt;work-folder&gt; &lt;output-folder&gt;</c> turns into
/// the page. The rows are the picture-baseline scenes of <c>tests/Bolt.Blitz.SmokeTests/Scenes</c> (by name) and the seven
/// samples/mak programs (patched by <see cref="MakPatch"/>, in copies in a temporary folder). Each source is drawn three
/// times, one run at a time: on real Blitz3D through the oracle's picture mode, and on Bolt per vertex and per pixel. Both
/// take the picture at the same moment: Bolt runs the oracle's own picture rewrite
/// (<see cref="Blitz3DOracle.PictureProgram"/>), which saves the back buffer at the program's End. A run that fails
/// leaves its picture out and says why in the row's note; a failed Blitz3D run is tried once more.
/// </summary>
static class Capture
{
    const string Corpus = "6beb288cb5962393684a59a4a44ac11524894939";

    public static int Run(string work)
    {
        if (!Blitz3DOracle.IsAvailable)
        {
            Console.Error.WriteLine("Real Blitz3D was not found: set BOLT_BLITZ3D to the Blitz3D folder.");
            return 1;
        }
        var scenes = Path.Combine(FindRepository(), "tests", "Bolt.Blitz.SmokeTests", "Scenes");
        var mak = CorpusMak();
        Directory.CreateDirectory(work);
        var order = new List<string>();
        foreach (var file in Directory.GetFiles(scenes, "*.bb").Order(StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            order.Add(name);
            Row(work, name, File.ReadAllText(file, Encoding.Latin1), files: null, notes: []);
        }
        foreach (var program in MakPatch.Programs)
        {
            var copy = Directory.CreateTempSubdirectory("bolt-sbs-mak-").FullName;
            try
            {
                foreach (var file in Directory.GetFiles(Path.Combine(mak, program)))
                    File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
                var (source, note) = MakPatch.Patch(File.ReadAllText(Path.Combine(copy, program + ".bb"), Encoding.Latin1));
                var name = "mak " + program;
                order.Add(name);
                Row(work, name, source, copy, [$"samples/mak/{program}, changed the same way for both sides:", note]);
            }
            finally
            {
                Directory.Delete(copy, recursive: true);
            }
        }
        File.WriteAllLines(Path.Combine(work, SceneFolders.Order), order);
        Console.WriteLine($"{order.Count} rows captured in {work}");
        return 0;
    }

    /// <summary>Draws one row into <c>work/name</c>. <paramref name="files"/> is the program's folder (its media), copied
    /// next to the program for each run; null for none.</summary>
    static void Row(string work, string name, string source, string? files, List<string> notes)
    {
        var dir = Path.Combine(work, name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, SceneFolders.Source), source, Encoding.Latin1);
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

    /// <summary>The picture Bolt draws, saved by the same rewrite at the same End, in a temporary folder holding a copy of
    /// <paramref name="files"/>; null (and a note) when the run fails.</summary>
    static byte[]? BoltPicture(string source, string? files, bool perPixel, List<string> notes)
    {
        var mode = perPixel ? "per pixel" : "per vertex";
        var dir = Directory.CreateTempSubdirectory("bolt-sbs-").FullName;
        try
        {
            if (files is not null)
                foreach (var file in Directory.GetFiles(files))
                    File.Copy(file, Path.Combine(dir, Path.GetFileName(file)));
            var picture = Path.Combine(dir, "bolt-picture.bmp");
            var program = Path.Combine(dir, "program.bb");
            File.WriteAllText(program, Blitz3DOracle.PictureProgram(source, picture), Encoding.Latin1);
            var options = new BlitzRunOptions { Debug = false, PixelLighting = perPixel, WorkingDirectory = dir };
            var host = new WindowHost(options) { WaitAtEnd = false, Transcript = new StringWriter() };
            options.Host = host;
            try
            {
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
