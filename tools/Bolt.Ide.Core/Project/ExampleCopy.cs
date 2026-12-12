namespace Bolt.Ide.Core;

/// <summary>A copy of a built-in example for the user to change: the program's whole folder, with its sources and media.</summary>
public static class ExampleCopy
{
    /// <summary>The folder of the program the file belongs to: the nearest one, from the file's own upwards, with a
    /// <c>main.bb</c>; the file's own when there is none.</summary>
    public static string ProgramFolder(string file)
    {
        var own = Path.GetDirectoryName(Path.GetFullPath(file))!;
        for (var folder = own; folder is not null; folder = Path.GetDirectoryName(folder))
            if (File.Exists(Path.Combine(folder, "main.bb")))
                return folder;
        return own;
    }

    /// <summary>The folder's name in <paramref name="place"/>, or <c>name-2</c>, <c>name-3</c>… when that is taken.</summary>
    public static string FreeTarget(string folder, string place)
    {
        var first = Path.Combine(Path.GetFullPath(place), Path.GetFileName(folder));
        var target = first;
        for (var n = 2; Path.Exists(target); n++)
            target = $"{first}-{n}";
        return target;
    }

    /// <summary>Copies all the folder holds to <paramref name="target"/>, which must not exist yet. A copy that fails is
    /// taken away again, and the error goes on to the caller. The copies can be written to, even when an installed
    /// example cannot.</summary>
    public static void Copy(string folder, string target)
    {
        Directory.CreateDirectory(target);
        try
        {
            foreach (var sub in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(folder, sub)));
            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                var copy = new FileInfo(Path.Combine(target, Path.GetRelativePath(folder, file)));
                File.Copy(file, copy.FullName);
                copy.IsReadOnly = false;
            }
        }
        catch
        {
            try { Directory.Delete(target, recursive: true); }
            catch (Exception e) when (ProjectFolder.IsFileError(e)) { }    // the first error is the one to tell
            throw;
        }
    }
}
