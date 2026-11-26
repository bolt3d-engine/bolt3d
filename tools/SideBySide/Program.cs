using Bolt.SideBySide;

// SideBySide capture <work-folder>
//   Draws the Milestone 2 review rows (the picture-baseline scenes and the seven samples/mak programs) on real Blitz3D and on
//   Bolt per vertex and per pixel, into a scenes folder (see Capture). Opens about 26 short windows of real Blitz3D, one at a
//   time, and 52 of Bolt. Needs real Blitz3D (BOLT_BLITZ3D) and the corpus.
// SideBySide <scenes-folder> <output-folder>
//   Every sub-folder of the scenes folder is one scene (in the order of order.txt, else by name): scene.bb (the source),
//   blitz3d.bmp, bolt-vertex.bmp, bolt-pixel.bmp (each optional) and note.txt (optional); summary.txt in the scenes folder
//   goes above the rows. Writes index.html and the PNG files into the output folder.
if (args is ["capture", var work])
    return Capture.Run(work);
if (args.Length != 2 || args[0] == "capture")
{
    Console.Error.WriteLine("usage: SideBySide capture <work-folder>\n       SideBySide <scenes-folder> <output-folder>");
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
    SideBySidePage.Write(args[1], rows, SceneFolders.Summary(args[0]));
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
Console.WriteLine($"{rows.Count} scenes written to {Path.Combine(args[1], "index.html")}");
return 0;
