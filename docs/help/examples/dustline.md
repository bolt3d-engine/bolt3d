# Dustline

A small colony-economy game on a barren planet. A rocket lands every day with colonists and leaves with whatever cargo waits on the pad. Lay monorail lines from the landing pad to outposts near ice, ore and crystal, house the colonists in domes, put them to work in extractors, and haul the cargo home before lift-off. Every colonist costs a wage each day, and two paydays in debt lose the game; 100 colonists by day 30 win it. One random map per game, on one of four kinds of planet, built from the 3D models of Kenney's Space Kit. Extractors, crates, trains and colonists all move on the screen as they do in the numbers, and a sign shows over anything that has stopped.

Run it from its own folder (the examples pane does). `samples/blitz/games/dustline/README.md` tells the rules, the numbers and the test modes.

## Keys

- W, A, S, D or the arrows: move the view. Mouse wheel, + and -: zoom. Q and E: turn the view.
- 1 to 6: pick a tool (Station, Dome, Extractor, Line, Train, Demolish). Left click: use it. Right click: cancel a step. With no tool, hold the mouse over a building or a train to read what it is doing.
- Space: pause and resume. [ and ]: slower and faster.
- When the rocket lands: Left and Right choose how many colonists to take, Enter takes them.
- Esc: cancel the tool step, otherwise the pause menu. Menus: Up and Down (or the mouse) choose, Enter selects, Left and Right move a slider, Esc goes back.

## Commands to read about

- [LoadMesh](command:LoadMesh) and [PositionMesh](command:PositionMesh): the Space Kit's `.glb` models, moved back to their centre. [CopyEntityInstance](command:CopyEntityInstance): one shared copy per building, rock and track piece.
- [LightShadows](command:LightShadows), [EntityCastShadows](command:EntityCastShadows), [CreateGlow](command:CreateGlow) and [CameraFogRange](command:CameraFogRange): the sun, the lamps at night and the haze.
- [AddVertex](command:AddVertex) and [VertexColor](command:VertexColor): the land, one mesh made from the kit's cliff pieces.
- [CameraProject](command:CameraProject) and [CameraPick](command:CameraPick): which tile is under the mouse.
- [EntityColor](command:EntityColor), [EntityAlpha](command:EntityAlpha) and [EntityFX](command:EntityFX): the see-through preview of a building, the lamps and the smoke.
- [PlayMusic](command:PlayMusic), [ChannelPlaying](command:ChannelPlaying) and [ChannelVolume](command:ChannelVolume): looping music at the volume chosen in Settings.
- [GuiPanel](command:GuiPanel), [GuiButton](command:GuiButton), [GuiSlider](command:GuiSlider) and [GuiTheme](command:GuiTheme): the menus, in a theme file of the game's own look.
- [SetPref](command:SetPref), [PrefFloat](command:PrefFloat) and [PrefInt](command:PrefInt): the settings and the best result.
- [TweakInt](command:TweakInt) and [Tweak](command:Tweak): the prices, costs and wages, to try other values with the bots. Press F1 in the game to change them in a panel while it runs.
- [Clamp](command:Clamp), [Lerp](command:Lerp), [SmoothStep](command:SmoothStep) and [Dist](command:Dist): the time of day, the camera and the colonists' walks.

## Media

The 3D models, interface art and sound effects are Kenney's Space Kit, UI Pack: Sci-fi, Game Icons, Sci-fi Sounds and Interface Sounds, under CC0. The two music tracks come from [OpenGameArt.org](https://opengameart.org/), under CC0 and CC-BY 3.0. The title, author, licence and page of every work are in the game's own credits, `samples/blitz/games/dustline/CREDITS.md`, and on its credits screen. The map and the track layout are made by the program.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
