using System.Globalization;

namespace Bolt.Blitz.Tests.Commands;

public class BuiltInSignatureTests
{
    static string Describe(CommandSignature s) =>
        $"{s.Name} -> {s.ReturnTag}({string.Join(", ", s.Parameters.Select(p => $"{p.Tag} {p.Name}" + (p.DefaultText is null ? "" : $" = {p.DefaultText}")))})";

    /// <summary>Defaults compared as values: 0 equals 0.0, "" equals "".</summary>
    static bool SameDefault(string? a, string? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            && double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
            return x == y;
        return a == b;
    }

    static bool SameSignature(CommandSignature a, CommandSignature b) =>
        a.ReturnTag == b.ReturnTag
        && a.Parameters.Count == b.Parameters.Count
        && a.Parameters.Zip(b.Parameters).All(p => p.First.Tag == p.Second.Tag && SameDefault(p.First.DefaultText, p.Second.DefaultText));

    /// <summary>Bolt's own commands, which real Blitz3D does not have, declared outside the extension classes (the physics
    /// commands, docs/blitz-differences.md "Added commands: physics (3D)", CollisionForce with the collision commands and
    /// GetCameraZoom with the camera commands), with the signatures they are meant to have.</summary>
    static readonly Dictionary<string, string> BoltOwn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EntityBody"] = "EntityBody -> %(% entity, # mass, % shape = 0)",
        ["ExitCode"] = "ExitCode -> %(% code)",
        ["FreeEntityBody"] = "FreeEntityBody -> %(% entity)",
        ["WorldGravity"] = "WorldGravity -> %(# x, # y, # z)",
        ["PhysicsRate"] = "PhysicsRate -> %(# updates_per_second)",
        ["PushEntity"] = "PushEntity -> %(% entity, # x, # y, # z, # px = NaN, # py = NaN, # pz = NaN)",
        ["ForceEntity"] = "ForceEntity -> %(% entity, # x, # y, # z, # px = NaN, # py = NaN, # pz = NaN)",
        ["TwistEntity"] = "TwistEntity -> %(% entity, # x, # y, # z)",
        ["EntityVelocity"] = "EntityVelocity -> %(% entity, # x, # y, # z)",
        ["EntityVelocityX"] = "EntityVelocityX -> #(% entity)",
        ["EntityVelocityY"] = "EntityVelocityY -> #(% entity)",
        ["EntityVelocityZ"] = "EntityVelocityZ -> #(% entity)",
        ["EntitySpin"] = "EntitySpin -> %(% entity, # pitch, # yaw, # roll)",
        ["EntityFriction"] = "EntityFriction -> %(% entity, # friction)",
        ["EntityBounce"] = "EntityBounce -> %(% entity, # bounce)",
        ["EntityAsleep"] = "EntityAsleep -> %(% entity)",
        ["WakeEntity"] = "WakeEntity -> %(% entity)",
        ["CollisionForce"] = "CollisionForce -> #(% entity, % collision_index)",
        ["CreateBallJoint"] = "CreateBallJoint -> %(% entity1, % entity2, # x, # y, # z)",
        ["CreateHingeJoint"] = "CreateHingeJoint -> %(% entity1, % entity2, # x, # y, # z, # ax, # ay, # az)",
        ["CreateFixedJoint"] = "CreateFixedJoint -> %(% entity1, % entity2)",
        ["CreateSpringJoint"] = "CreateSpringJoint -> %(% entity1, % entity2, # length, # frequency, # damping)",
        ["JointLimits"] = "JointLimits -> %(% joint, # min, # max)",
        ["FreeJoint"] = "FreeJoint -> %(% joint)",
        // physics (2D): docs/blitz-differences.md "Added commands: physics (2D)"
        ["CreateBody"] = "CreateBody -> %(% image, # mass, % shape = 3)",
        ["CreateBoxBody"] = "CreateBoxBody -> %(# width, # height, # mass)",
        ["CreateCircleBody"] = "CreateCircleBody -> %(# radius, # mass)",
        ["CreateLineBody"] = "CreateLineBody -> %(# x1, # y1, # x2, # y2)",
        ["FreeBody"] = "FreeBody -> %(% body)",
        ["PositionBody"] = "PositionBody -> %(% body, # x, # y)",
        ["RotateBody"] = "RotateBody -> %(% body, # angle)",
        ["BodyX"] = "BodyX -> #(% body)",
        ["BodyY"] = "BodyY -> #(% body)",
        ["BodyAngle"] = "BodyAngle -> #(% body)",
        ["UpdateBodies"] = "UpdateBodies -> %(# elapsed = 1)",
        ["BodyGravity"] = "BodyGravity -> %(# x, # y)",
        ["PushBody"] = "PushBody -> %(% body, # x, # y, # px = NaN, # py = NaN)",
        ["ForceBody"] = "ForceBody -> %(% body, # x, # y, # px = NaN, # py = NaN)",
        ["BodyVelocity"] = "BodyVelocity -> %(% body, # x, # y)",
        ["BodyVelocityX"] = "BodyVelocityX -> #(% body)",
        ["BodyVelocityY"] = "BodyVelocityY -> #(% body)",
        ["SpinBody"] = "SpinBody -> %(% body, # degrees_per_second)",
        ["BodySpin"] = "BodySpin -> #(% body)",
        ["BodyFriction"] = "BodyFriction -> %(% body, # friction)",
        ["BodyBounce"] = "BodyBounce -> %(% body, # bounce)",
        ["BodyBullet"] = "BodyBullet -> %(% body, % enable)",
        ["BodyAsleep"] = "BodyAsleep -> %(% body)",
        ["WakeBody"] = "WakeBody -> %(% body)",
        ["PixelsPerUnit"] = "PixelsPerUnit -> %(# pixels)",
        ["DrawBody"] = "DrawBody -> %(% body, % frame = 0)",
        ["CountBodyCollisions"] = "CountBodyCollisions -> %(% body)",
        ["BodyCollisionBody"] = "BodyCollisionBody -> %(% body, % index)",
        ["BodyCollisionX"] = "BodyCollisionX -> #(% body, % index)",
        ["BodyCollisionY"] = "BodyCollisionY -> #(% body, % index)",
        ["BodyPick"] = "BodyPick -> %(# x1, # y1, # x2, # y2)",
        ["BodyPickX"] = "BodyPickX -> #()",
        ["BodyPickY"] = "BodyPickY -> #()",
        ["CreateBodyPin"] = "CreateBodyPin -> %(% body1, % body2, # x, # y)",
        ["CreateBodyWeld"] = "CreateBodyWeld -> %(% body1, % body2)",
        ["CreateBodySpring"] = "CreateBodySpring -> %(% body1, % body2, # length, # frequency, # damping)",
        ["BodyJointLimits"] = "BodyJointLimits -> %(% joint, # min, # max)",
        ["FreeBodyJoint"] = "FreeBodyJoint -> %(% joint)",
        // camera: docs/blitz-differences.md "Reading a camera's settings" (decision 2 of docs/reports/m5.md)
        ["GetCameraZoom"] = "GetCameraZoom -> #(% camera)",
    };

    /// <summary>Blitz3D commands that Bolt extends with trailing optional parameters, with the reason. A program written for
    /// Blitz3D passes none of them, so it runs as before.</summary>
    static readonly Dictionary<string, string> ExtendedSignatures = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MoveEntity"] = "Milestone 5: an optional origin entity; the point is measured from the origin's position along its axes (0, the default, is the entity itself).",
    };

    /// <summary>Ours keeps every parameter of theirs as it is and adds only optional ones after them.</summary>
    static bool ExtendsSignature(CommandSignature ours, CommandSignature theirs) =>
        ours.ReturnTag == theirs.ReturnTag
        && ours.Parameters.Count > theirs.Parameters.Count
        && SameSignature(theirs, ours with { Parameters = ours.Parameters.Take(theirs.Parameters.Count).ToList() })
        && ours.Parameters.Skip(theirs.Parameters.Count).All(p => p.DefaultText is not null);

    /// <summary>Every built-in command except the extension commands (which Blitz3D does not have, see
    /// ExtensionCommandTests) is a Blitz3D command with Blitz3D's signature, or one listed in
    /// <see cref="ExtendedSignatures"/> with optional parameters added at its end.</summary>
    [Fact] public void Every_built_in_command_matches_its_Blitz3D_signature()
    {
        var problems = new List<string>();
        var registry = new CommandRegistry(CommandRegistry.BuiltInClasses);
        foreach (var command in registry.All.Where(c => !c.IsExtension))
        {
            var ours = command.Signature;
            if (BoltOwn.TryGetValue(ours.Name, out var meant))
            {
                if (CommandTable.Blitz3D.TryGet(ours.Name, out _))
                    problems.Add($"{ours.Name}: listed as Bolt's own but Blitz3D has it");
                else if (Describe(ours) != meant)
                    problems.Add($"{ours.Name}: implemented as {Describe(ours)} but meant as {meant}");
            }
            else if (!CommandTable.Blitz3D.TryGet(ours.Name, out var theirs))
                problems.Add($"{ours.Name}: not a Blitz3D command; implemented as {Describe(ours)}");
            else if (ExtendedSignatures.ContainsKey(ours.Name) ? !ExtendsSignature(ours, theirs) : !SameSignature(ours, theirs))
                problems.Add($"{ours.Name}: implemented as {Describe(ours)} but Blitz3D declares {Describe(theirs)}");
        }
        foreach (var name in BoltOwn.Keys)
            if (!registry.TryGet(name, out _))
                problems.Add($"{name}: listed as Bolt's own but not implemented");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact] public void Every_extended_signature_is_a_Blitz3D_command() =>
        Assert.DoesNotContain(ExtendedSignatures.Keys, n => !CommandTable.Blitz3D.TryGet(n, out _));

    [Fact] public void An_extended_signature_adds_only_optional_parameters_at_the_end()
    {
        var blitz = RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z");
        Assert.True(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z%origin=0"), blitz));
        Assert.True(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z%origin=0%more=1"), blitz));
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z"), blitz));            // nothing added
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z%origin"), blitz));     // not optional
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y%z%origin=0"), blitz));   // a type changed
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("MoveEntity%entity#x#y#z=0%origin=0"), blitz)); // a default added
        Assert.False(ExtendsSignature(RuntimeSymbolReader.Parse("#MoveEntity%entity#x#y#z%origin=0"), blitz));  // the result changed
    }

    [Fact] public void Comparison_looks_at_values_not_spelling()
    {
        Assert.False(SameSignature(RuntimeSymbolReader.Parse("%Rand%from%to=2"), RuntimeSymbolReader.Parse("%Rand%from%to=1")));
        Assert.False(SameSignature(RuntimeSymbolReader.Parse("%Rand%from%to"), RuntimeSymbolReader.Parse("%Rand%from%to=1")));
        Assert.False(SameSignature(RuntimeSymbolReader.Parse("#Rand%from%to"), RuntimeSymbolReader.Parse("%Rand%from%to")));
        Assert.True(SameSignature(RuntimeSymbolReader.Parse("#Rnd#from#to=0"), RuntimeSymbolReader.Parse("#Rnd#a#b=0.0")));
        Assert.True(SameSignature(RuntimeSymbolReader.Parse("Print$t=\"\""), RuntimeSymbolReader.Parse("Print$text=\"\"")));
    }
}
