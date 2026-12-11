# Dustline

A small colony-economy game on a barren planet. A rocket lands every day with colonists and leaves with whatever cargo waits on the pad. Lay monorail lines from the landing pad to outposts near ice, ore and crystal, house the colonists in domes, put them to work in extractors, and haul the cargo home before lift-off. Every colonist costs a wage each day, and two paydays in debt lose the game; 100 colonists by day 30 win it. One random map per game, built from the 3D models of Kenney's Space Kit.

Run it from its own folder (the examples pane does). `samples/blitz/games/dustline/README.md` tells the rules, the numbers and the test modes.

## Keys

- W, A, S, D or the arrows: move the view. Mouse wheel: zoom. Q and E: turn the view.
- 1 to 6: pick a tool (Station, Dome, Extractor, Line, Train, Demolish). Left click: use it. Right click: cancel a step.
- Space: pause and resume. [ and ]: slower and faster.
- When the rocket lands: Left and Right choose how many colonists to take, Enter takes them.
- Esc: cancel the tool step, otherwise the pause menu. Menus: the arrows choose, Enter selects, Esc goes back.

## Commands to read about

- [LoadMesh](command:LoadMesh) and [PositionMesh](command:PositionMesh): the Space Kit's `.glb` models, moved back to their centre. [CopyEntity](command:CopyEntity): one copy per building, rock and track piece.
- [CameraProject](command:CameraProject) and [CameraPick](command:CameraPick): which tile is under the mouse.
- [EntityColor](command:EntityColor), [EntityAlpha](command:EntityAlpha) and [EntityFX](command:EntityFX): the build ghosts, the glass domes and the glowing crystal.
- [PlayMusic](command:PlayMusic), [ChannelPlaying](command:ChannelPlaying) and [ChannelVolume](command:ChannelVolume): looping music at the volume chosen in Settings.
- [WriteFile](command:WriteFile) and [ReadFile](command:ReadFile): the settings and the best result.

## Media

The 3D models and sound effects are Kenney's Space Kit, Sci-fi Sounds and Interface Sounds, under CC0. The two music tracks come from [OpenGameArt.org](https://opengameart.org/), under CC0 and CC-BY 3.0. The title, author, licence and page of every work are in the game's own credits, `samples/blitz/games/dustline/CREDITS.md`, and on its credits screen. The map, the track layout and the interface are made by the program.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
