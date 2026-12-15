# The island

A 99-second tour of a tropical island in seven stops: a cave, a bottle, the way out, the forest, the shallows, a disco on the sea bed and the surface. Space switches to free flight at any time, and back to the tour; when the tour ends, the program ends. It shows most of what Bolt adds to Blitz3D: water that mirrors and shows what is under it, normal and specular maps, shadows, camera effects, instances and sound that follows the camera. A loading card (a panel with a progress bar, drawn by [GuiPanel](command:GuiPanel) and [GuiProgress](command:GuiProgress)) shows what is being built for the few seconds before the first frame; the test modes (`still`, `path`, `shots`, `bench`) skip it.

Run it from its own folder (the examples pane does); the media are found by relative paths.

## Keys

- Space: free flight, and back to the tour where it was.
- Mouse: look. W, A, S, D: move. Q and E: down and up. Shift: faster.
- F1: the tweaks panel (free flight's speed and the loudness of each sound); see [Tuning with tweaks](../cookbook/tuning.md).
- Esc: quit.

## Commands to read about

- [CreateMirror](command:CreateMirror) and [CameraFogMode](command:CameraFogMode): the sea and the fog above and under water.
- [LightShadows](command:LightShadows) and [EntityCastShadows](command:EntityCastShadows): which lights cast shadows, and which entities.
- [CopyEntityInstance](command:CopyEntityInstance): the palms, shrubs and weeds are instances of a few meshes.
- [TextureBlend](command:TextureBlend) and [EntityFX](command:EntityFX): normal maps, specular maps and the effects of the surfaces.
- [CreateTerrain](command:CreateTerrain): the ground.
- [CreateLight](command:CreateLight): the torches and the sun.
- [EntityBody](command:EntityBody), [WorldGravity](command:WorldGravity) and [UpdateWorld](command:UpdateWorld): the bottle's shards, the cup and the coconut are physics bodies.
- [ChannelLowPass](command:ChannelLowPass) and [WorldReverb](command:WorldReverb): the muffled wind and disco music, and the sound under water.
- [CreateGodRays](command:CreateGodRays): the light shafts at the cave's mouth.
- [Tweak](command:Tweak): free flight's speed and the loudness of each sound, tuned without editing: `bolt run main.bb --tweak fly/speed=12`.
- [GuiPanel](command:GuiPanel), [GuiLabel](command:GuiLabel) and [GuiProgress](command:GuiProgress): the loading card shown while the island is built.
- [SmoothStep](command:SmoothStep), [Lerp](command:Lerp), [Clamp](command:Clamp) and [Dist](command:Dist): the fades between outside, cave and sea, and the sounds' loudness by distance.

## Media

The island's models, textures and sounds come from [OpenGameArt.org](https://opengameart.org/) and [Poly Pizza](https://poly.pizza/) or were made for Bolt. Its own credits, with the title, author, licence and page of every work and what was changed, are in the file `samples/blitz/island/CREDITS.md`.

43 works are credited there: 33 under CC0, 9 under CC-BY 3.0 and 1 under CC-BY 4.0. The CC-BY works ask for attribution: Keith333 (sand, rock, water and bark textures), kurt (stream sounds), AntumDeluge and Jonathan Shaw (wind loop), CorgiCabal (perlin noise), dogchicken (the disco's dance music), Poly by Google (the flying seagull) and jeremy (the lobster). The torch, the terrain and a few textures were made for Bolt; the stones are built by the program.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
