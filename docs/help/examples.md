# Examples and demos

Open one from the examples pane to read and run it. Esc quits each of them, except the first tutorial, which ends when you press any key.

## Tutorials

Seven small programs for beginners. Each has a help page that builds it step by step. The pages are listed in the [help index](index.md).

- [A first window](tutorials/01-first-window/main.bb): Opens a window, prints some lines and waits for a key. (help: tutorials/01-first-window)
- [Drawing](tutorials/02-drawing/main.bb): Shapes in a loop, with one that moves. (help: tutorials/02-drawing)
- [Input](tutorials/03-input/main.bb): Arrow keys move a square and the mouse moves a circle. (help: tutorials/03-input)
- [Images](tutorials/04-images/main.bb): Loads two pictures, draws and moves them, and finds out when they touch. (help: tutorials/04-images)
- [A first 3D scene](tutorials/05-first-3d/main.bb): A camera, a light and a turning textured cube. (help: tutorials/05-first-3d)
- [Shadows](tutorials/06-shadows/main.bb): The same scene with a floor and a light that casts shadows. (help: tutorials/06-shadows)
- [Your game as an app](tutorials/07-your-game-as-an-app/main.bb): Star Catch, a small game to export as an app that plays without Bolt. (help: tutorials/07-your-game-as-an-app)
- [Your own theme](tutorials/08-your-own-theme/main.bb): A title menu in a look of its own, from a theme file that can be changed while it runs. (help: tutorials/08-your-own-theme)

## Examples

- [bounce](bounce/main.bb): Shapes, colours, text and timing.
- [sprites](sprites/main.bb): A tiled background, an animated sprite following the mouse, masks, pixel-exact collisions and a loaded font.
- [monitor](monitor/main.bb): A hidden camera follows a bouncing ball; its picture is shown on a monitor in the yard.
- [mirror](mirror/main.bb): A standing wall mirror in a wooden frame.
- [lake](lake/main.bb): A lake showing what is under the water, a reflection with fresnel and moving ripples.
- [bumps](bumps/main.bb): Two cobblestone boxes under a circling light, the right one with a normal map.
- [shadows](shadows/main.bb): A turning sun, casting and receiving switched off per entity, and a fence of instances.
- [effects](effects/main.bb): A colonnade where keys 1 to 7 switch on one of the seven built-in camera effects and 0 none.
- [physics2d](physics2d/main.bb): Bolt's 2D physics: a wall of crates, a see-saw and a ball thrown at the wall.
- [physics3d](physics3d/main.bb): Bolt's 3D physics: a wall of crates, a bouncing ball fired at it and a sliding platform.
- [input](input/main.bb): A live picture of the keyboard and the mouse: keys down, keys hit, buttons, wheel. (help: examples/input)
- [text](text/main.bb): Fonts, measuring text and a column of the string commands. (help: examples/text)
- [pixels](pixels/main.bb): A picture filled, inverted and blurred pixel by pixel, painted on with the mouse, with a magnifier. (help: examples/pixels)
- [timing](timing/main.bb): Three balls that show why movement should follow the clock; timers and a circling dot. (help: examples/timing)
- [easing](easing/main.bb): Bolt's maths commands at work: easing curves, two ways of chasing the mouse, a turret that turns the short way, and hills made of noise. (help: examples/easing)
- [tweaks](tweaks/main.bb): A throw at a hoop whose power, angle, gravity and bounce are tweaks, changed without editing the code; an autotest mode for comparing values. (help: examples/tweaks)
- [files](files/main.bb): A high-score table written to a file, read back and listed with its folder. (help: examples/files)
- [gui](gui/main.bb): A title screen, options kept as preferences for the next run, and a HUD with a pause button over a small 3D game; Bolt's GUI commands. (help: guides/menus-and-settings)
- [banks](banks/main.bb): A bank of bytes shown as a grid: fill, poke, peek, copy, resize, save and load. (help: examples/banks)
- [entities](entities/main.bb): Parents and children: a small solar system of pivots. (help: examples/entities)
- [mesh](mesh/main.bb): A pyramid and a rippling flag built vertex by vertex. (help: examples/mesh)
- [camera](camera/main.bb): Fog, zoom, a second camera in a corner and a point projected to the screen. (help: examples/camera)
- [lights](lights/main.bb): A sun, a bulb and a spot light, each with its colour, range and cone. (help: examples/lights)
- [collisions](collisions/main.bb): Walking in a room with sliding collisions. (help: examples/collisions)
- [picking](picking/main.bb): Choosing 3D objects with the mouse, and a line of sight from a turret. (help: examples/picking)
- [sound](sound/main.bb): Six sound effects, a looping fire and music with volume, pan and pitch. (help: examples/sound)
- [sound3d](sound3d/main.bb): A listener on the camera, a looping fire and a ball that make sounds from their own places. (help: examples/sound3d)
- [soundfx](soundfx/main.bb): Muffle and thin music and put everything in a cave, a hall or under water. (help: examples/soundfx)
- [animation](animation/main.bb): A model whose one timeline is cut into Idle, Walk, Run and Jump; modes, speed and blending. (help: examples/animation)
- [particles](particles/main.bb): A fountain of up to 400 sprites that fall, bounce, shrink and fade. (help: examples/particles)
- [textures](textures/main.bb): A second texture layer with blend modes, a sliding texture and a sphere dressed by a brush. (help: examples/textures)
- [terrain](terrain/main.bb): A height-map terrain with two textures that you walk on and can dig. (help: examples/terrain)
- [sockets](sockets/main.bb): One program is both a TCP server and its client over 127.0.0.1, sending lines each way, then one UDP message to itself. (help: examples/sockets)
- [movie](movie/main.bb): A three-second film clip played in the middle of the screen with OpenMovie and DrawMovie.
- [netgame](netgame/main.bb): Two or more players each move a square and every window shows all of them; run it twice, and the first hosts while the second joins.
- [level](level/main.bb): A glide through a Quake 3 level with LoadBSP, BSPLighting and BSPAmbientLight; Space switches the lightmaps. The level is OpenArena's oa_dm1 by the OpenArena Team, GPL-2+, credited in level/CREDITS.md.

## Games

Six whole games, each with an intro, menus, settings, saved progress, music and credits, in its own folder with its own `CREDITS.md`. They are also the longest examples of Bolt's GUI (menus in each game's own `theme.txt`), preferences (settings and progress) and tweaks (the numbers to tune): see the [Gui](category:gui), [Preferences](category:preferences) and [Tweak](category:tweak) pages.

- [Nimbus Roll](games/nimbus-roll/main.bb): Roll a physics ball through ten labyrinths floating above the clouds: bridges, jumps, moving platforms, teleporters and bumpers. (help: examples/nimbus-roll)
- [Emberwall](games/emberwall/main.bb): Defend the castle as the fire mage on its tower: ten battles against the Witch King's army, with spells, defenders and physics. (help: examples/emberwall)
- [TENSILE](games/tensile/main.bb): A first-person physics puzzle demo in three chambers: stack crates, break glass, and climb and swing on a tether. (help: examples/tensile)
- [Cargo Hill](games/cargo-hill/main.bb): Drive a springy cart over 2D hills and deliver fragile cargo in eight levels, with medals and a garage; Bolt's 2D physics. (help: examples/cargo-hill)
- [Dustline](games/dustline/main.bb): Run a colony on a barren planet: a rocket brings colonists every day, monorail lines carry them to domes and mines, and the cargo must pay their wages; 100 colonists by day 30. (help: examples/dustline)
- [Fuse Alley](games/fuse-alley/main.bb): A bomb maze for 2 to 4 players: break crates, collect power-ups, be the last one standing, against bots or over the local network with Blitz's net game commands; the mazes are Data lines. (help: examples/fuse-alley)

## Demos

- [The island](island/main.bb): A 99-second tour of a tropical island in seven stops; Space switches to free flight and back. It shows a loading card while it builds. (help: examples/island)
- [The dancing shark](shark/main.bb): A hammerhead shark dances to music on a disco floor: an .obj model, VertexCoords bending its tail, and lights and tiles on the beat.
