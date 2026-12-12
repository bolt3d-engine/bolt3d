namespace Bolt.SideBySide;

/// <summary>One scene row of Milestone 3's page: a small Blitz program (repository path) that opens
/// <c>Graphics3D 320,240,0,2</c> and ends by itself, the files it loads (a repository path, or <c>mak/...</c> in the
/// corpus's samples/mak; a folder stands for its contents), copied next to it for each run, and the row's note.</summary>
public sealed record SceneSource(string Name, string Source, string[] Files, string Note);

/// <summary>Milestone 3's scene rows: the Blitz forms of the scene baselines added in Milestone 3 (those are C# tests in
/// <c>tests/Bolt.SmokeTests/Scene</c>; the programs in <c>tools/SideBySide/Scenes</c> build the same scenes with Blitz
/// commands), and a reflection drawn into a cube map, which is a Blitz baseline already.</summary>
public static class Milestone3Scenes
{
    const string Dir = "tools/SideBySide/Scenes/";

    public static readonly SceneSource[] All =
    [
        new("sprites view modes", Dir + "sprites_view_modes.bb", [], "Blitz form of the sprites-view-modes baseline (SpriteSmokeTests)."),
        new("sprites additive", Dir + "sprites_additive.bb", [], "Blitz form of the sprites-additive baseline (SpriteSmokeTests)."),
        new("plane with fog", Dir + "plane_fog.bb", [], "Blitz form of the plane-checker-fog baseline (PlaneSmokeTests)."),
        new("plane ground and clouds", Dir + "plane_clouds.bb", [], "Blitz form of the plane-ground-and-clouds baseline (PlaneSmokeTests)."),
        new("mirror", Dir + "mirror.bb", [], "Blitz form of the mirror-sphere-floor baseline (MirrorSmokeTests)."),
        new("terrain shaded", Dir + "terrain_shaded.bb", [], "Blitz form of the terrain-shaded baseline (TerrainSmokeTests)."),
        new("terrain textured", Dir + "terrain_textured.bb", [], "Blitz form of the terrain-textured baseline (TerrainSmokeTests)."),
        new("animated .x", Dir + "anim_x.bb", ["mak/anim/makbot"], "mak_robotic.x of samples/mak/anim at frames 0, 10 and 25."),
        new("MD2", Dir + "md2_frames.bb", ["mak/dragon/model/dragon.md2", "mak/dragon/model/dragon.bmp"],
            "Blitz form of the md2-dragon-0, -10.5 and -40 baselines (AnimationSmokeTests), in one picture."),
        new("skinned .b3d", Dir + "skin_b3d.bb", ["tests/Bolt.Tests/Scene/Loading/Oracle/b3d/bend.b3d"],
            "Blitz form of the skin-bend baseline (AnimationSmokeTests)."),
        new("cube map", "tests/Bolt.Blitz.SmokeTests/World3DCubeMap/cubemap_reflection.bb", [],
            "A reflection drawn into a cube map face by face, Bolt's cubemap-reflection baseline (World3DCubeMapTests)."),
    ];
}
