using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The <c>.x</c> files of the Blitz3D corpus (<c>_release/samples</c>, 34 files) and of Blitz3D 1.98's 3D command
/// examples (<c>help/commands/3d_examples/media</c>, 7 files), copied to a temporary folder (nothing is read in
/// place). Sources: the corpus at <c>%LOCALAPPDATA%/Bolt/corpus/&lt;commit&gt;</c> or BOLT_CORPUS_DIR; the installation
/// named by BOLT_BLITZ3D or the first <c>Original/Blitz3D</c> walking up from the current directory. A missing source
/// skips its files, both missing skip the tests.
/// </summary>
internal static class XCorpus
{
    const string Commit = "6beb288cb5962393684a59a4a44ac11524894939";

    static readonly Lazy<IReadOnlyDictionary<string, string>> files = new(Copy);

    public static string? SkipReason =>
        Files.Count == 0
            ? "no .x files: neither the Blitz3D corpus (BOLT_CORPUS_DIR or %LOCALAPPDATA%/Bolt/corpus) nor Blitz3D's " +
              "3d_examples (BOLT_BLITZ3D or Original/Blitz3D) were found"
            : null;

    /// <summary>Relative name ("samples/mak/teapot/teapot.x", "media/room.X") to the path of the temporary copy.</summary>
    public static IReadOnlyDictionary<string, string> Files => files.Value;

    /// <summary>The corpus's <c>_release/samples</c> folder (read only: copy what a test needs), or null.</summary>
    public static string? SamplesRoot => SamplesFolder();

    /// <summary>Blitz3D's 3d_examples media folder (read-only: copy what a test needs), or null.</summary>
    public static string? MediaRoot => MediaFolder();

    public static bool HasSamples => Files.Keys.Any(k => k.StartsWith("samples/", StringComparison.Ordinal));

    public static bool HasMedia => Files.Keys.Any(k => k.StartsWith("media/", StringComparison.Ordinal));

    public static IEnumerable<object[]> Names => Files.Keys.Order(StringComparer.Ordinal).Select(n => new object[] { n });

    static string? SamplesFolder()
    {
        var env = Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR");
        var root = !string.IsNullOrWhiteSpace(env)
            ? env
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bolt", "corpus", Commit);
        var samples = Path.Combine(root, "_release", "samples");
        return Directory.Exists(samples) ? samples : null;
    }

    static string? MediaFolder()
    {
        static string? In(string blitz)
        {
            var media = Path.Combine(blitz, "help", "commands", "3d_examples", "media");
            return Directory.Exists(media) ? media : null;
        }
        var configured = Environment.GetEnvironmentVariable("BOLT_BLITZ3D");
        if (!string.IsNullOrWhiteSpace(configured))
            return In(configured);
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
            if (In(Path.Combine(dir.FullName, "Original", "Blitz3D")) is { } found)
                return found;
        return null;
    }

    static IReadOnlyDictionary<string, string> Copy()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var temp = Path.Combine(Path.GetTempPath(), "bolt-xfile-" + Environment.ProcessId);
        foreach (var (prefix, folder) in new[] { ("samples", SamplesFolder()), ("media", MediaFolder()) })
        {
            if (folder is null)
                continue;
            foreach (var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                if (!Path.GetExtension(path).Equals(".x", StringComparison.OrdinalIgnoreCase))
                    continue;
                var relative = prefix + "/" + Path.GetRelativePath(folder, path).Replace('\\', '/');
                var copy = Path.Combine(temp, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(path, copy, overwrite: true);
                result[relative] = copy;
            }
        }
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        };
        return result;
    }

    /// <summary>One line of the checked-in expectation: name, form, version, float size, data objects by template
    /// (opaque ones marked with ?), references.</summary>
    public static string Describe(string name, XFile file)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var references = 0;
        foreach (var o in file.AllObjects())
        {
            var key = o.IsOpaque ? o.Template + "?" : o.Template;
            counts[key] = counts.GetValueOrDefault(key) + 1;
            references += o.Children.Count(c => c.IsReference);
        }
        var templates = string.Join(" ", counts.Select(c => $"{c.Key}={c.Value}"));
        return $"{name} | {(file.IsBinary ? "bin" : "txt")} {file.Version} {file.FloatSize} | {templates} | references={references}";
    }
}

public sealed class XCorpusTheoryAttribute : TheoryAttribute
{
    public XCorpusTheoryAttribute()
    {
        if (XCorpus.SkipReason is { } reason)
            Skip = reason;
    }
}

public sealed class XCorpusFactAttribute : FactAttribute
{
    public XCorpusFactAttribute()
    {
        if (XCorpus.SkipReason is { } reason)
            Skip = reason;
    }
}

/// <summary>A fact that needs the corpus samples (not only Blitz3D's 3d_examples media): skipped with a reason
/// without them.</summary>
public sealed class XSamplesFactAttribute : FactAttribute
{
    public XSamplesFactAttribute()
    {
        if (!XCorpus.HasSamples)
            Skip = "the Blitz3D corpus samples (BOLT_CORPUS_DIR or %LOCALAPPDATA%/Bolt/corpus) were not found";
    }
}

/// <summary>A theory that needs the corpus samples: skipped with a reason without them.</summary>
public sealed class XSamplesTheoryAttribute : TheoryAttribute
{
    public XSamplesTheoryAttribute()
    {
        if (!XCorpus.HasSamples)
            Skip = "the Blitz3D corpus samples (BOLT_CORPUS_DIR or %LOCALAPPDATA%/Bolt/corpus) were not found";
    }
}

public sealed class XFileCorpusTests
{
    static XFile Load(string name)
    {
        var file = XFile.Parse(File.ReadAllBytes(XCorpus.Files[name]), out var error);
        Assert.True(file is not null, $"{name}: {error}");
        return file!;
    }

    [XCorpusTheory]
    [MemberData(nameof(XCorpus.Names), MemberType = typeof(XCorpus))]
    public void Every_corpus_file_parses(string name)
    {
        var file = Load(name);
        Assert.NotEmpty(file.Objects);
        Assert.DoesNotContain(file.AllObjects(), o => o.IsOpaque);
        foreach (var o in file.AllObjects())
            foreach (var c in o.Children.Where(c => c.IsReference))
                Assert.True(c.Target is not null, $"{name}: {{ {c.Name} }} in {o.Template} {o.Name} is not resolved");
    }

    [XCorpusFact]
    public void The_object_counts_match_the_checked_in_expectation()
    {
        var expectedPath = Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "xfile-corpus.txt");
        var expected = File.ReadAllLines(expectedPath)
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Where(l => l.StartsWith("samples/", StringComparison.Ordinal) ? XCorpus.HasSamples : XCorpus.HasMedia)
            .ToList();
        var actual = XCorpus.Files.Keys.Order(StringComparer.Ordinal).Select(n => XCorpus.Describe(n, Load(n))).ToList();
        if (!expected.SequenceEqual(actual))
        {
            var output = Path.Combine(Path.GetTempPath(), "xfile-corpus.actual.txt");
            File.WriteAllLines(output, actual);
            Assert.Fail($"the counts differ from {expectedPath}; the actual lines are in {output}");
        }
        Assert.Equal((XCorpus.HasSamples ? 34 : 0) + (XCorpus.HasMedia ? 7 : 0), actual.Count);
    }

    [XCorpusFact]
    public void The_built_in_templates_match_the_files_that_declare_them()
    {
        // Several exporters wrote the standard templates into their files: those declarations must agree with ours.
        var checkedNames = new HashSet<string>();
        foreach (var name in XCorpus.Files.Keys)
            foreach (var t in Load(name).Templates)
                if (XTemplate.BuiltIn.TryGetValue(t.Name, out var builtIn) && builtIn.Name == t.Name)
                {
                    Assert.True(builtIn.Describe() == t.Describe(), $"{name}: {t.Describe()} vs built-in {builtIn.Describe()}");
                    checkedNames.Add(t.Name);
                }
        Assert.True(checkedNames.Count >= 20, string.Join(", ", checkedNames));
    }

    [XSamplesFact]
    public void The_binary_teapot_has_one_mesh_of_1178_vertices_and_2256_triangles()
    {
        // Hand-checked bytes: after "Mesh {" (offset 0x104) comes INTEGER_LIST [1178], a FLOAT_LIST of 3534 = 3 x 1178
        // values, then (offset 0x3852) an INTEGER_LIST of 9025 = 1 + 2256 x (3 + 1) values starting with 2256.
        var file = Load("samples/mak/teapot/teapot.x");
        var mesh = file.AllObjects().Single(o => o.Template == "Mesh");
        Assert.Equal(1178, mesh["nVertices"].AsInt());
        Assert.Equal(1178, mesh["vertices"].Items.Count);
        Assert.Equal(2256, mesh["nFaces"].AsInt());
        Assert.Equal(2256, mesh["faces"].Items.Count);
        Assert.All(mesh["faces"].Items, f => Assert.Equal(3, f["faceVertexIndices"].Items.Count));
        Assert.All(mesh["faces"].Items, f => Assert.All(f["faceVertexIndices"].Items, i => Assert.InRange(i.AsInt(), 0, 1177)));
    }

    [XSamplesFact]
    public void The_text_car_has_its_frames_and_mesh_sizes()
    {
        // Hand-checked text: Frame CAR20_Root holds frames hlights, plights, tires, windows, body, each with one mesh
        // of 24, 24, 40, 92 and 871 vertices (names with '-', such as mesh-hlights).
        var root = Load("samples/mak/driver/car.x").Objects.Single(o => o.Template == "Frame");
        Assert.Equal("CAR20_Root", root.Name);
        var frames = root.Children.Where(c => c.Template == "Frame").ToList();
        Assert.Equal(["hlights", "plights", "tires", "windows", "body"], frames.Select(f => f.Name));
        var meshes = frames.Select(f => f.Children.Single(c => c.Template == "Mesh")).ToList();
        Assert.Equal(["mesh-hlights", "mesh-plights", "mesh-tires", "mesh-windows", "mesh-body"], meshes.Select(m => m.Name));
        Assert.Equal([24, 24, 40, 92, 871], meshes.Select(m => m["vertices"].Items.Count));
    }

    [XSamplesFact]
    public void The_text_biplane_has_its_frames_meshes_and_duplication_indices()
    {
        var file = Load("samples/mak/xfighter/biplane.x");
        Assert.Equal(["XSkinMeshHeader", "VertexDuplicationIndices", "SkinWeights"], file.Templates.Select(t => t.Name));
        var root = file.Objects.Single(o => o.Template == "Frame");
        Assert.Equal("SCENE_ROOT", root.Name);
        var plane = root.Children.First(c => c.Template == "Frame");
        Assert.Equal("airplane_b", plane.Name);
        var mesh = plane.Children.First(c => c.Template == "Mesh");
        Assert.Equal(245, mesh["vertices"].Items.Count);
        var duplication = mesh.Children.Single(c => c.Template == "VertexDuplicationIndices");
        Assert.Equal(duplication["nIndices"].AsInt(), duplication["indices"].Items.Count);
    }
}
