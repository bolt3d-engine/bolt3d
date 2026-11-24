using System.Diagnostics;
using Bolt.Blitz;

namespace BlitzBench;

/// <summary>Load time (parse, bind, build trees, emit types, compile delegates) of one program. Run once per fresh process:
/// the first load in the process is the cold one; then seven warm loads, median.</summary>
static class CompileTimes
{
    static readonly string Corpus = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Bolt", "corpus", "6beb288cb5962393684a59a4a44ac11524894939", "_release");

    public static int Run(string what)
    {
        Func<BlitzRunOptions, BlitzProgram> load;
        string label;
        if (what == "synthetic")
        {
            var source = Sources.Synthetic(5000);
            label = $"synthetic, {source.Split('\n').Length} lines";
            load = o => BlitzProgram.LoadFromText("synthetic.bb", source, o);
        }
        else
        {
            var path = Path.Combine(Corpus, what);
            label = what;
            load = o => BlitzProgram.Load(path, o);
        }
        foreach (var debug in new[] { false, true })
        {
            var options = () => new BlitzRunOptions { Debug = debug, Host = new TestHost() };
            var sw = Stopwatch.StartNew();
            load(options());
            var first = sw.Elapsed.TotalMilliseconds;
            var warm = new List<double>();
            for (int i = 0; i < 7; i++)
            {
                sw.Restart();
                load(options());
                warm.Add(sw.Elapsed.TotalMilliseconds);
            }
            warm.Sort();
            Console.WriteLine($"{label,-60} {(debug ? "debug  " : "release")} first-in-process {first,8:F1} ms   warm median {warm[3],8:F1} ms");
        }
        return 0;
    }
}
