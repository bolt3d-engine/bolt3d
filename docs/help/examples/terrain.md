# Terrain: ground from a height map

You walk over hills that were read from a grey picture: the brighter a pixel, the higher the ground. Two textures cover the terrain, a grass that repeats finely and a rock that repeats coarsely over it. Your eyes stay 1.7 units above the ground because the program asks for the height under your feet each frame. Hold E or Q to raise or lower the ground in front of you.

Run it from its own folder (the examples pane does); the picture and textures are found by relative paths.

## Keys

- Up and Down: walk. Left and Right: turn.
- E: raise the ground in front of you. Q: lower it.
- T: the rock layer on or off. L: slope lighting on or off. W: wire frame on or off.
- Esc: quit.

## Commands to read about

- [LoadTerrain](command:LoadTerrain): makes a terrain from a height map picture.
- [ScaleEntity](command:ScaleEntity): sets its width and how tall the hills are.
- [TerrainSize](command:TerrainSize): the number of squares on a side.
- [TerrainY](command:TerrainY): the height of the ground at a place in the world.
- [TerrainHeight](command:TerrainHeight): the height stored at one grid point.
- [ModifyTerrain](command:ModifyTerrain): changes a grid point's height.
- [TerrainShading](command:TerrainShading): lights the slopes.
- [EntityTexture](command:EntityTexture): puts the grass and the rock on it.
- [ScaleTexture](command:ScaleTexture): sets how often each repeats.
- [CameraFogMode](command:CameraFogMode): fog that hides the far edge.
- [TFormPoint](command:TFormPoint): turns a point in front of you into a place in the world.
- [WireFrame](command:WireFrame): draws the outlines only.

## Media

The two textures are from [OpenGameArt.org](https://opengameart.org/) and were converted to JPG for Bolt. The height map was made for Bolt by the script `samples/blitz/media/terrain/make-terrain.py`. The full table is `samples/blitz/CREDITS.md`, and the notice on how the media may be used is `samples/blitz/MEDIA-LICENCE.md`.

- [Wall, grass, rock, stone, wood and dirt (480) (grass2 and rock 1)](https://opengameart.org/content/wall-grass-rock-stone-wood-and-dirt-480), by West (submitted by qubodup), licence CC0
