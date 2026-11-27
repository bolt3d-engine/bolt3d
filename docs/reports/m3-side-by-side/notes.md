# Milestone 3 side by side: notes

The page, [`index.html`](index.html), shows 25 rows, each as real Blitz3D 1.98 drew it next to Bolt per vertex and per
pixel. Every row has all three pictures, and every row was looked at. Nothing was fixed: the owner decides.

## How the rows were made

`dotnet run --project tools/SideBySide -- capture <work-folder> --milestone 3`, then
`dotnet run --project tools/SideBySide -- <work-folder> docs/reports/m3-side-by-side` (see `docs/testing.md`).

- **11 scenes.** Milestone 3's scene baselines are C# tests (`tests/Bolt.SmokeTests/Scene`), so each has a small Blitz
  program of the same scene in `tools/SideBySide/Scenes` (320x240): sprites per view mode, additive sprites, a plane
  with fog, a ground plane with a cloud layer, a mirror, a shaded and a textured terrain, the `anim` robot (`.x`) at
  frames 0, 10 and 25, the `dragon` MD2 at frames 0, 10.5 and 40, the skinned `bend.b3d` strip, and the manual's
  `SetCubeFace` example (already a Blitz baseline).
- **14 programs** of `samples/mak`, from copies in a temporary folder (never run inside the corpus or `Original/`). The
  copy is the same for both sides: the launcher's `Include` becomes `Graphics3D 640,480,0,2`; the main loop ends before
  its 60th `Flip` (castle and tron 120, insectoids 200, so the game is under way); `SeedRnd 1` first; `MilliSecs()` is a
  clock of 17 ms a frame plus 1 ms each time it is read (a plain frame clock left firepaint3d waiting forever in its
  first frame); the keyboard and mouse read nothing pressed and the mouse at rest at (320,240), `MoveMouse` does nothing;
  `Input` answers `20` in collide and `y` (fog) in xfighter; insectoids gets one hit of space after its first frame (to
  start a game) and firepaint3d the left button held (so it paints). Each row's note lists its changes. (Since the
  pictures were taken the tool also replaces the joystick commands, which xfighter reads, by functions that report no
  joystick; the pictures were not taken again.)
- **Silence.** In each copy every command that plays a sound (`PlaySound`, `PlayMusic`, `PlayCDTrack`, `EmitSound`) is
  replaced by a function of the program that plays nothing and returns 0; sounds are still loaded. A test checks that no
  such command is left in any of the fourteen copies. Only insectoids and castle play sound at all; the scene programs
  have no sound commands. Bolt also ran muted (`BlitzRunOptions.Mute`).

## Differences

Apart from lighting smoothness, the half-pixel offset and edge pixels, these differ, the most visible first. All five
are already described in `docs/blitz-differences.md`; nothing new was found. (After the review the pictures of castle,
xfighter, dragon and insectoids were looked at again, enlarged; their rows below and items 3 and 5 were corrected.)

1. **mak tex_render**: the render-to-texture cube is black on Blitz3D and shows the top view on Bolt. Cause:
   `CopyRect` from the back buffer into a texture made without flag 256 leaves it black on this machine's Blitz3D (a
   driver quirk); Bolt copies.
2. **mak insaner** (less visibly mak driver, mak xfighter, terrain shaded, terrain textured): the terrain's outer edge and far
   silhouette are straight and coarse on Blitz3D, jagged and full on Bolt. Cause: Blitz3D's terrain level of detail;
   Bolt always draws every cell.
3. **Far textures** (plane with fog, mirror, mak tron, the side cubes of mak insectoids, the floor and walls of mak
   castle from the middle distance on, the far water of mak xfighter, slightly plane ground and clouds): Blitz3D shows
   sharp noise, grain or moire towards the horizon and at grazing angles, Bolt fades them to their average colour.
   Cause: Bolt always filters with mipmaps (and anisotropic filtering).
4. **mak dragon**: the floor reflection is softer on Bolt, with the same brightness on average. Cause: mirrors are
   drawn at half resolution.
5. **mak insectoids, the score**: the "0" at the top centre of the game's face is a different shape. The program draws
   it with `SetFont LoadFont("arial",12,True)`. On Blitz3D it is a closed, symmetric oval with two straight sides, in a
   dim grey outline one pixel wide. On Bolt (the same in both pictures) it is narrower and brighter, its left side
   straight and its right side curved, with one grey pixel sticking out to the left at mid-height: at this size it
   reads like a "D". Cause: TrueType fonts are drawn by Bolt's own rasteriser, without hinting (in
   `docs/blitz-differences.md` under Text), which shows most at so small a size. Not changed: 2D differences are the
   owner's to decide.

## Each row

| Row | Seen |
|---|---|
| sprites view modes | Same: all four view modes face, stand and turn alike. |
| sprites additive | Same: colours add up alike; the stretched, turned and handled glows sit alike. |
| plane with fog | Same plane, scale and fog; the far checker is aliased on Blitz3D, grey on Bolt (3). |
| plane ground and clouds | Same; far textures smoother on Bolt (3). |
| mirror | Same reflection of the sphere; far floor moire on Blitz3D (3). |
| terrain shaded | Same hills and shading; far silhouette slightly coarser on Blitz3D (2). |
| terrain textured | Same checker and detail layer; far silhouette as above (2). |
| animated .x | Same poses at frames 0, 10 and 25. |
| MD2 | Same poses at frames 0, 10.5 and 40. |
| skinned .b3d | Same bent strip and straight copy. |
| cube map | Same reflections on the sphere. |
| mak anim | Same poses and text. |
| mak castle | Same frame: player, camera and castle. The floor and walls from the middle distance on are crisper and noisier on Blitz3D, smoother on Bolt (3). |
| mak collide | Same: the twenty dudes stand in the same places. |
| mak createanim | Same. |
| mak dragon | Same pose and floor; softer reflection on Bolt (4). The foot nearest the camera was checked for a difference in shading: its average colour is the same within 2 of 255 in all three pictures; Bolt shows slightly more of the skin texture's detail there, Blitz3D is a little smoother. |
| mak driver | Same car and terrain; far silhouette (2). |
| mak firepaint3d | Same sparks (same random numbers). |
| mak insaner | Same track and lighting; terrain edge straight on Blitz3D, jagged on Bolt (2). |
| mak insectoids | Same game frame; side cubes sharper on Blitz3D at grazing angles (3). The score "0" at the top centre is a round "0" on Blitz3D and reads like a "D" on Bolt (5). |
| mak pick | Same spheres and cursor. |
| mak teapot | Same. |
| mak tex_render | Differs: black cube on Blitz3D (1). |
| mak tron | Same; far grid lines kept on Bolt, broken up on Blitz3D (3). |
| mak xfighter | Same plane, terrain, water, sky and fog. The far water is grainy on Blitz3D, smooth on Bolt (3); the hills' outlines are slightly coarser on Blitz3D (2). |
