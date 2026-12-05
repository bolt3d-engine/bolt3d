using System.IO.Compression;

namespace Bolt.Blitz.Tests;

/// <summary>The Blitz3D repository at a pinned commit, fetched once into a cache outside the repository.</summary>
public static class Corpus
{
    public const string Commit = "6beb288cb5962393684a59a4a44ac11524894939";

    static readonly Lazy<string> root = new(ResolveRoot);
    static readonly Lazy<IReadOnlyList<string>> files = new(() =>
        Directory.EnumerateFiles(Path.Combine(Root, "_release"), "*.bb", new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive })
            .Select(Path.GetFullPath)
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList());

    /// <summary>Folder containing _release, compiler, bbruntime ...</summary>
    public static string Root => root.Value;

    /// <summary>Every *.bb under Root/_release, full paths, sorted.</summary>
    public static IReadOnlyList<string> BlitzFiles => files.Value;

    static string ResolveRoot()
    {
        var env = Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR");
        if (!string.IsNullOrWhiteSpace(env))
            return env;

        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Bolt", "corpus", Commit);
        if (Directory.Exists(Path.Combine(dir, "_release")))
            return dir;

        var url = $"https://github.com/blitz-research/blitz3d/archive/{Commit}.zip";
        var parent = Path.GetDirectoryName(dir)!;
        Directory.CreateDirectory(parent);
        var tmp = Path.Combine(parent, Commit + ".tmp-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tmp);
            var zip = Path.Combine(tmp, "corpus.zip");
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
                using var stream = http.GetStreamAsync(url).GetAwaiter().GetResult();
                using var fs = File.Create(zip);
                stream.CopyTo(fs);
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(
                    $"Could not download the Blitz3D corpus from {url}: {e.Message}. " +
                    "Download and extract it yourself and set BOLT_CORPUS_DIR to the folder containing _release.", e);
            }

            var extract = Path.Combine(tmp, "x");
            ZipFile.ExtractToDirectory(zip, extract);
            var inner = Path.Combine(extract, "blitz3d-" + Commit);
            try
            {
                Directory.Move(inner, dir);
            }
            catch (IOException) when (Directory.Exists(Path.Combine(dir, "_release")))
            {
                // another process finished first
            }
            return dir;
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch (IOException) { }
        }
    }
}
