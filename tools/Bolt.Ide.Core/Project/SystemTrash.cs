using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.VisualBasic.FileIO;

namespace Bolt.Ide.Core;

/// <summary>Where deleted files go.</summary>
public interface ITrash
{
    /// <summary>"Trash", or "Recycle Bin" on Windows.</summary>
    string Name { get; }

    /// <summary>Moves a file or folder to the trash.</summary>
    /// <exception cref="IOException">It could not be moved there. It is still where it was.</exception>
    void Move(string path);
}

/// <summary>The system's own trash, from which the user can put things back. Never deletes: what cannot go to the trash
/// stays.</summary>
public sealed class SystemTrash : ITrash
{
    public string Name => OperatingSystem.IsWindows() ? "Recycle Bin" : "Trash";

    public void Move(string path)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path) && !Directory.Exists(path))
            throw new FileNotFoundException($"{Path.GetFileName(path)} is not there any more.");
        if (OperatingSystem.IsWindows())
            MoveOnWindows(path);
        else if (OperatingSystem.IsMacOS())
            MoveOnMac(path);
        else
            MoveOnLinux(path);
        if (File.Exists(path) || Directory.Exists(path))
            throw new IOException($"{Path.GetFileName(path)} could not be moved to the {Name}.");
    }

    [SupportedOSPlatform("windows")]
    static void MoveOnWindows(string path)
    {
        // A removable or network drive has no recycle bin, and Windows would then delete for good without a word.
        var root = Path.GetPathRoot(path) ?? "";
        if (root.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(root).DriveType != DriveType.Fixed)
            throw new IOException($"The drive of {Path.GetFileName(path)} has no Recycle Bin, so it was not deleted.");
        try
        {
            if (Directory.Exists(path))
                FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            else
                FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
        catch (Exception e) when (e is OperationCanceledException or UnauthorizedAccessException or Win32Exception)
        {
            throw new IOException($"{Path.GetFileName(path)} could not be moved to the Recycle Bin: {e.Message}", e);
        }
    }

    static void MoveOnLinux(string path)
    {
        var start = new ProcessStartInfo("gio") { RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add("trash");
        start.ArgumentList.Add("--");
        start.ArgumentList.Add(path);
        try
        {
            using var gio = Process.Start(start)!;
            var error = gio.StandardError.ReadToEnd().Trim();
            gio.WaitForExit();
            if (gio.ExitCode != 0)
                throw new IOException($"{Path.GetFileName(path)} could not be moved to the Trash: {error}");
        }
        catch (Win32Exception e)
        {
            throw new IOException($"{Path.GetFileName(path)} was not deleted: moving files to the Trash needs the gio command (package glib2 or libglib2.0-bin).", e);
        }
    }

    // ---- macOS: [[NSFileManager defaultManager] trashItemAtURL:resultingItemURL:error:] -----------------------------

    [SupportedOSPlatform("macos")]
    static void MoveOnMac(string path)
    {
        NativeLibrary.Load("/System/Library/Frameworks/Foundation.framework/Foundation");
        var pool = Send(Send(Class("NSAutoreleasePool"), Selector("alloc")), Selector("init"));
        try
        {
            var text = SendText(Class("NSString"), Selector("stringWithUTF8String:"), path);
            var url = Send(Class("NSURL"), Selector("fileURLWithPath:"), text);
            var manager = Send(Class("NSFileManager"), Selector("defaultManager"));
            if (SendTrash(manager, Selector("trashItemAtURL:resultingItemURL:error:"), url, 0, out var error) != 0)
                return;
            var reason = error == 0 ? null : Marshal.PtrToStringUTF8(Send(Send(error, Selector("localizedDescription")), Selector("UTF8String")));
            throw new IOException(reason ?? $"{Path.GetFileName(path)} could not be moved to the Trash.");
        }
        finally
        {
            Send(pool, Selector("drain"));
        }
    }

    const string ObjC = "/usr/lib/libobjc.A.dylib";

    [DllImport(ObjC, EntryPoint = "objc_getClass")]
    static extern nint Class([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjC, EntryPoint = "sel_registerName")]
    static extern nint Selector([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    static extern nint Send(nint target, nint selector);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    static extern nint Send(nint target, nint selector, nint argument);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    static extern nint SendText(nint target, nint selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string argument);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    static extern byte SendTrash(nint target, nint selector, nint url, nint resultingUrl, out nint error);
}
