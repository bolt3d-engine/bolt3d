using System.Globalization;
using System.Text.Json;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The 3D scene described for <c>bolt run --dump-scene</c>: every entity of the world, parents before
/// children, with its handle (0 for one the program never got a handle for, such as a child of a loaded model), name,
/// class, global position and rotation, the velocity and mass of its body, whether it is hidden or culled, and its
/// parent's handle. As text, a header line and one line per entity; as JSON, one object on one line.</summary>
internal static class SceneDump
{
    internal static void Write(BlitzRuntime runtime, int frame, TextWriter to, bool json)
    {
        var state = Blitz3DState.Of(runtime);
        var world = state.WorldOrNull;
        var entities = world?.Entities ?? [];
        var rows = entities.Select(e => Describe(state, world!, e)).ToList();
        if (json)
        {
            to.WriteLine(Json(frame, world is not null, rows));
        }
        else if (world is null)
            to.WriteLine($"scene at frame {frame}: no 3D world (Graphics3D not in effect)");
        else
        {
            to.WriteLine($"scene at frame {frame}: {rows.Count} entities");
            foreach (var r in rows)
            {
                var line = $"  #{r.Handle} {r.Class}{(r.Name.Length > 0 ? " \"" + r.Name + "\"" : "")} pos {F(r.X)},{F(r.Y)},{F(r.Z)} rot {F(r.Pitch)},{F(r.Yaw)},{F(r.Roll)}";
                if (r.Body is { } b) line += $" body mass {F(b.Mass)} vel {F(b.Velocity.X)},{F(b.Velocity.Y)},{F(b.Velocity.Z)}{(b.Asleep ? " asleep" : "")}";
                if (!r.Visible) line += " hidden";
                if (r.Parent != 0 || r.HasParent) line += $" parent #{r.Parent}";
                to.WriteLine(line);
            }
        }
        to.Flush();
    }

    sealed record Row(int Handle, string Name, string Class, float X, float Y, float Z, float Pitch, float Yaw, float Roll,
        (float Mass, System.Numerics.Vector3 Velocity, bool Asleep)? Body, bool Visible, int Parent, bool HasParent);

    static Row Describe(Blitz3DState state, World world, Entity e) => new(
        state.ExistingHandle(e), e.Name, EntityCommands.ClassOf(e),
        e.GetX(true), e.GetY(true), e.GetZ(true), e.Pitch(true), e.Yaw(true), e.Roll(true),
        PhysicsBridge.BodyInfo(world, e), e.IsVisible,
        e.Parent is { } p ? state.ExistingHandle(p) : 0, e.Parent is not null);

    static string F(float v) => (MathF.Abs(v) < 0.00005f ? 0f : v).ToString("0.####", CultureInfo.InvariantCulture);

    static string Json(int frame, bool open, List<Row> rows)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream))
        {
            w.WriteStartObject();
            w.WriteString("scene", "dump");
            w.WriteNumber("frame", frame);
            w.WriteBoolean("world", open);
            w.WriteStartArray("entities");
            foreach (var r in rows)
            {
                w.WriteStartObject();
                w.WriteNumber("handle", r.Handle);
                w.WriteString("name", r.Name);
                w.WriteString("class", r.Class);
                Triple(w, "position", r.X, r.Y, r.Z);
                Triple(w, "rotation", r.Pitch, r.Yaw, r.Roll);
                if (r.Body is { } b)
                {
                    w.WriteNumber("mass", Round(b.Mass));
                    Triple(w, "velocity", b.Velocity.X, b.Velocity.Y, b.Velocity.Z);
                    w.WriteBoolean("asleep", b.Asleep);
                }
                w.WriteBoolean("visible", r.Visible);
                if (r.HasParent) w.WriteNumber("parent", r.Parent);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    static double Round(float v) => Math.Round(MathF.Abs(v) < 0.00005f ? 0 : v, 4);

    static void Triple(Utf8JsonWriter w, string name, float a, float b, float c)
    {
        w.WriteStartArray(name);
        w.WriteNumberValue(Round(a));
        w.WriteNumberValue(Round(b));
        w.WriteNumberValue(Round(c));
        w.WriteEndArray();
    }
}
