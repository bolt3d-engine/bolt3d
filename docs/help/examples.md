# Examples and demos

Open one from the examples pane to read and run it. Esc quits each of them, except the first tutorial, which ends when you press any key.

## Tutorials

Six small programs for beginners. Each has a help page that builds it step by step. The pages are listed in the [help index](index.md).

- [A first window](tutorials/01-first-window.bb): Opens a window, prints some lines and waits for a key. (help: tutorials/01-first-window)
- [Drawing](tutorials/02-drawing.bb): Shapes in a loop, with one that moves. (help: tutorials/02-drawing)
- [Input](tutorials/03-input.bb): Arrow keys move a square and the mouse moves a circle. (help: tutorials/03-input)
- [Images](tutorials/04-images.bb): Loads two pictures, draws and moves them, and finds out when they touch. (help: tutorials/04-images)
- [A first 3D scene](tutorials/05-first-3d.bb): A camera, a light and a turning textured cube. (help: tutorials/05-first-3d)
- [Shadows](tutorials/06-shadows.bb): The same scene with a floor and a light that casts shadows. (help: tutorials/06-shadows)

## Examples

- [bounce.bb](bounce.bb): Shapes, colours, text and timing.
- [sprites.bb](sprites.bb): A tiled background, an animated sprite following the mouse, masks, pixel-exact collisions and a loaded font.
- [monitor.bb](monitor.bb): A hidden camera follows a bouncing ball; its picture is shown on a monitor in the yard.
- [mirror.bb](mirror.bb): A standing wall mirror in a wooden frame.
- [lake.bb](lake.bb): A lake showing what is under the water, a reflection with fresnel and moving ripples.
- [bumps.bb](bumps.bb): Two cobblestone boxes under a circling light, the right one with a normal map.
- [shadows.bb](shadows.bb): A turning sun, casting and receiving switched off per entity, and a fence of instances.
- [effects.bb](effects.bb): A colonnade where keys 1 to 7 switch on one of the seven built-in camera effects and 0 none.
- [physics2d.bb](physics2d.bb): Bolt's 2D physics: a wall of crates, a see-saw and a ball thrown at the wall.
- [physics3d.bb](physics3d.bb): Bolt's 3D physics: a wall of crates, a bouncing ball fired at it and a sliding platform.
- [input.bb](input.bb): A live picture of the keyboard and the mouse: keys down, keys hit, buttons, wheel. (help: examples/input)
- [text.bb](text.bb): Fonts, measuring text and a column of the string commands. (help: examples/text)
- [pixels.bb](pixels.bb): A picture filled, inverted and blurred pixel by pixel, painted on with the mouse, with a magnifier. (help: examples/pixels)
- [timing.bb](timing.bb): Three balls that show why movement should follow the clock; timers and a circling dot. (help: examples/timing)
- [files.bb](files.bb): A high-score table written to a file, read back and listed with its folder. (help: examples/files)
- [banks.bb](banks.bb): A bank of bytes shown as a grid: fill, poke, peek, copy, resize, save and load. (help: examples/banks)
- [entities.bb](entities.bb): Parents and children: a small solar system of pivots. (help: examples/entities)
- [mesh.bb](mesh.bb): A pyramid and a rippling flag built vertex by vertex. (help: examples/mesh)
- [camera.bb](camera.bb): Fog, zoom, a second camera in a corner and a point projected to the screen. (help: examples/camera)
- [lights.bb](lights.bb): A sun, a bulb and a spot light, each with its colour, range and cone. (help: examples/lights)
- [collisions.bb](collisions.bb): Walking in a room with sliding collisions. (help: examples/collisions)
- [picking.bb](picking.bb): Choosing 3D objects with the mouse, and a line of sight from a turret. (help: examples/picking)
- [sound.bb](sound.bb): Six sound effects, a looping fire and music with volume, pan and pitch. (help: examples/sound)
- [sound3d.bb](sound3d.bb): A listener on the camera, a looping fire and a ball that make sounds from their own places. (help: examples/sound3d)
- [animation.bb](animation.bb): A model whose one timeline is cut into Idle, Walk, Run and Jump; modes, speed and blending. (help: examples/animation)
- [particles.bb](particles.bb): A fountain of up to 400 sprites that fall, bounce, shrink and fade. (help: examples/particles)
- [textures.bb](textures.bb): A second texture layer with blend modes, a sliding texture and a sphere dressed by a brush. (help: examples/textures)
- [terrain.bb](terrain.bb): A height-map terrain with two textures that you walk on and can dig. (help: examples/terrain)
- [sockets.bb](sockets.bb): One program is both a TCP server and its client over 127.0.0.1, sending lines each way, then one UDP message to itself. (help: examples/sockets)
- [movie.bb](movie.bb): A three-second film clip played in the middle of the screen with OpenMovie and DrawMovie.
- [netgame.bb](netgame.bb): Two or more players each move a square and every window shows all of them; run it twice, and the first hosts while the second joins.
- [level.bb](level.bb): A glide through a Quake 3 level with LoadBSP, BSPLighting and BSPAmbientLight; Space switches the lightmaps. The level is OpenArena's oa_dm1 by the OpenArena Team, GPL-2+, credited in level/CREDITS.md.

## Games

Five whole games, each with an intro, menus, settings, saved progress, music and credits, in its own folder with its own `CREDITS.md`.

- [Nimbus Roll](games/nimbus-roll/main.bb): Roll a physics ball through ten labyrinths floating above the clouds: bridges, jumps, moving platforms, teleporters and bumpers. (help: examples/nimbus-roll)
- [Emberwall](games/emberwall/main.bb): Defend the castle as the fire mage on its tower: ten battles against the Witch King's army, with spells, defenders and physics. (help: examples/emberwall)
- [TENSILE](games/tensile/main.bb): A first-person physics puzzle demo in three chambers: stack crates, break glass, and climb and swing on a tether. (help: examples/tensile)
- [Cargo Hill](games/cargo-hill/main.bb): Drive a springy cart over 2D hills and deliver fragile cargo in eight levels, with medals and a garage; Bolt's 2D physics. (help: examples/cargo-hill)
- [Dustline](games/dustline/main.bb): Run a colony on a barren planet: a rocket brings colonists every day, monorail lines carry them to domes and mines, and the cargo must pay their wages; 100 colonists by day 30. (help: examples/dustline)

## Demos

- [The island](island/island.bb): A 90-second tour of a tropical island in seven stops, then free flight with Space. (help: examples/island)
- [The dancing shark](shark/shark.bb): A hammerhead shark dances to music on a disco floor: an .obj model, VertexCoords bending its tail, and lights and tiles on the beat.
