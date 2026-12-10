using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.Blitz;

/// <summary>The model loading commands of bbblitz3d.cpp: LoadMesh, LoadAnimMesh, LoadAnimSeq and LoaderMatrix. Thin: the
/// scene layer's <see cref="ModelLoader"/> reads <c>.x</c>, <c>.3ds</c>, <c>.b3d</c> and (Bolt additions) <c>.obj</c> (with its <c>.mtl</c> materials), <c>.gltf</c> and <c>.glb</c> files and
/// <see cref="Entity.LoadAnimSeq"/> adds sequences. File names follow <see cref="BlitzPath"/> (relative to the run's current
/// directory, which ChangeDir moves); a texture a model names is looked for next to the model, then as written from the
/// run's current directory, as Blitz3D does, and in compatibility mode (the default) stretched to power-of-two sides as
/// LoadTexture does. A missing, unreadable or broken file, an unknown extension or none gives 0.
/// Every entity of a loaded tree gets its handle on first use (GetChild, FindChild, GetParent), and FreeEntity of the root
/// forgets them all. Values confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests World3DLoadingTests).</summary>
[BlitzCommands]
public static class LoadingCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    static string CurrentDirectory(BlitzRuntime runtime) => FileState.Of(runtime).CurrentDirectory;

    /// <summary>LoadMesh: the file's meshes merged into one mesh, without hierarchy or animation, under the parent
    /// (checked first: debugParent); 0 when the file cannot be loaded.</summary>
    [BlitzCommand] public static int LoadMesh(BlitzRuntime runtime, string file, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(Guarded(state, nameof(LoadMesh), file,
            () => ModelLoader.Load(state.World, BlitzPath.Resolve(runtime, file), p, CurrentDirectory(runtime),
                runtime.Options.Compatibility3D), () => null));
    }

    /// <summary>LoadAnimMesh: the file's tree of entities with its animation on the root, posed at frame 0, under the
    /// parent; 0 when the file cannot be loaded.</summary>
    [BlitzCommand] public static int LoadAnimMesh(BlitzRuntime runtime, string file, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(Guarded(state, nameof(LoadAnimMesh), file,
            () => ModelLoader.LoadAnimated(state.World, BlitzPath.Resolve(runtime, file), p, CurrentDirectory(runtime),
                runtime.Options.Compatibility3D), () => null));
    }

    /// <summary>LoadAnimSeq: adds the file's sequences to the entity's animation (each entity takes the keys of the file's
    /// node of the same name) and returns the number of the last sequence (unchanged when the file cannot be read); -1
    /// when the entity has no animation (the file is not read).</summary>
    [BlitzCommand] public static int LoadAnimSeq(BlitzRuntime runtime, int entity, string file)
    {
        var state = S(runtime);
        var e = state.Entity(entity);
        return Guarded(state, nameof(LoadAnimSeq), file,
            () => e.LoadAnimSeq(BlitzPath.Resolve(runtime, file), CurrentDirectory(runtime)), () => e.AnimSeqCount - 1);
    }

    /// <summary>LoaderMatrix: the 3x3 matrix (rows: the images of the X, Y and Z axes) files of the extension are converted
    /// by. The extension is matched as bbLoaderMatrix keeps it: exactly, against the file's lower-case extension without
    /// the dot, so "X" or ".x" never applies. The matrices belong to the world: Graphics3D starts again from the defaults
    /// ("x" none, "3ds" Y and Z swapped, "obj" Z mirrored), so a call without Graphics3D has no lasting effect (Blitz3D has no check).</summary>
    [BlitzCommand] public static void LoaderMatrix(BlitzRuntime runtime, string file_ext, float xx, float xy, float xz,
        float yx, float yy, float yz, float zx, float zy, float zz)
    {
        var state = S(runtime);
        if (!state.IsOpen)
            return;
        state.World.SetLoaderMatrix(file_ext, new Matrix4x4(xx, xy, xz, 0, yx, yy, yz, 0, zx, zy, zz, 0, 0, 0, 0, 1));
    }

    /// <summary>Runs a load with the loader's unexpected-failure report (<see cref="ModelLoader.UnexpectedFailure"/>, a
    /// bug in a loader, after which the load gives nothing) written as a debug warning, once per command per run: the
    /// command then returns what the load gave (0, or the unchanged sequence number) without stopping the program. A
    /// report already set (a test's) still gets the failure. A load that runs out of memory (a file too big for the
    /// memory there is) gives <paramref name="notLoaded"/> (0, or the unchanged sequence number) with a debug warning of
    /// its own, as a file that cannot be read does: it never ends the host. So does any other exception the load lets
    /// out (LoadMD2's loader has no report of its own), with the unexpected-failure warning.
    /// <para>The sentences a format says about the file (<see cref="ModelLoader.Problem"/>) give one debug warning per
    /// command, file and run: when the load gives what <paramref name="notLoaded"/> gave before it (nothing was
    /// loaded), the last sentence, which is why the file was refused (a format says that last); otherwise the first,
    /// what was left out of the file. A report already set still gets every sentence.</para></summary>
    internal static T Guarded<T>(Blitz3DState state, string command, string file, Func<T> load, Func<T> notLoaded)
    {
        var previous = ModelLoader.UnexpectedFailure;
        ModelLoader.UnexpectedFailure = e =>
        {
            previous?.Invoke(e);
            state.WarnOnce(command,
                $"{command} could not load \"{file}\": the loader failed unexpectedly ({e.GetType().Name}: {e.Message})");
        };
        var previousProblem = ModelLoader.Problem;
        string? first = null, last = null;
        ModelLoader.Problem = sentence =>
        {
            previousProblem?.Invoke(sentence);
            first ??= sentence;
            last = sentence;
        };
        try
        {
            var unchanged = notLoaded();
            var result = load();
            if (first is not null)
                state.WarnOnce(command + "\0" + file, $"{command}: \"{file}\": "
                    + (EqualityComparer<T>.Default.Equals(result, unchanged) ? last : first));
            return result;
        }
        catch (Exception e) when (e is not (OutOfMemoryException or BlitzRuntimeException or BlitzEndException or BlitzEndSignal))
        {
            ModelLoader.UnexpectedFailure?.Invoke(e);
            return notLoaded();
        }
        catch (OutOfMemoryException)
        {
            state.WarnOnce(command + " memory", $"{command} could not load \"{file}\": out of memory");
            return notLoaded();
        }
        finally
        {
            ModelLoader.UnexpectedFailure = previous;
            ModelLoader.Problem = previousProblem;
        }
    }
}
