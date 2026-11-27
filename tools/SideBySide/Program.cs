using Bolt.SideBySide;

// SideBySide capture <work-folder> [--milestone 3]
//   Draws a milestone's review rows on real Blitz3D and on Bolt per vertex and per pixel, into a scenes folder (see
//   Capture). Milestone 2 (the default): the picture-baseline scenes and the seven samples/mak programs, about 26 short
//   windows of real Blitz3D, one at a time, and 52 of Bolt. Milestone 3: the Blitz forms of its scene baselines and its
//   fourteen samples/mak programs, silent, 25 windows of real Blitz3D and 50 of Bolt. Needs real Blitz3D (BOLT_BLITZ3D)
//   and the corpus.
// SideBySide <scenes-folder> <output-folder>
//   Every sub-folder of the scenes folder is one scene (in the order of order.txt, else by name): scene.bb (the source),
//   blitz3d.bmp, bolt-vertex.bmp, bolt-pixel.bmp (each optional) and note.txt (optional); summary.txt in the scenes folder
//   goes above the rows, title.txt (optional) names the page. Writes index.html and the PNG files into the output folder.
if (args is ["capture", var work])
    return Capture.Run(work, milestone: 2);
if (args is ["capture", var work3, "--milestone", "2" or "3"])
    return Capture.Run(work3, milestone: args[3] == "3" ? 3 : 2);
if (args.Length != 2 || args[0] == "capture")
{
    Console.Error.WriteLine("usage: SideBySide capture <work-folder> [--milestone 2|3]\n       SideBySide <scenes-folder> <output-folder>");
    return 2;
}
if (!Directory.Exists(args[0]))
{
    Console.Error.WriteLine($"no such folder: {args[0]}");
    return 1;
}
var rows = SceneFolders.Read(args[0]);
try
{
    SideBySidePage.Write(args[1], rows, SceneFolders.Summary(args[0]), SceneFolders.Title(args[0]));
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
Console.WriteLine($"{rows.Count} scenes written to {Path.Combine(args[1], "index.html")}");
return 0;
