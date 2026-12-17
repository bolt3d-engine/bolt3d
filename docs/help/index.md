# Bolt help

Welcome to Bolt. This is the help library of the Bolt editor. Pick a command or a keyword in your program and press F1 to read about it here, or search the library from the help pane.

## Where to start

- [Examples and demos](examples.md): programs to open and run, each with a line about what it shows.

## Tutorials

Eight short tutorials for beginners. Each builds a small program in a few steps, and the finished program is in the examples pane.

- [A first window](tutorials/01-first-window.md): `Graphics`, `Print`, `WaitKey`.
- [Drawing](tutorials/02-drawing.md): `Cls`, `Color`, `Rect`, `Oval`, `Line`, `Flip`.
- [Input](tutorials/03-input.md): `KeyDown`, `MouseX`, `MouseY`, `MouseDown`.
- [Images](tutorials/04-images.md): `LoadImage`, `DrawImage`, `ImagesCollide`.
- [A first 3D scene](tutorials/05-first-3d.md): `CreateCamera`, `CreateLight`, `CreateCube`, `TurnEntity`.
- [Shadows](tutorials/06-shadows.md): `LightShadows` and a floor.
- [Your game as an app](tutorials/07-your-game-as-an-app.md): a small game, then File > Export.
- [Your own theme](tutorials/08-your-own-theme.md): a theme file that gives a menu its own colours, fonts and a framed panel.

## Guides

- [Exporting a game as an app](guides/export.md): the two kinds of app, the tools, what goes in, saves, signing and licences.
- [Menus and settings](guides/menus-and-settings.md): a menu, an options screen saved with preferences, a HUD, Escape and text fields, and themes.
- [Theme keys](guides/theme-keys.md): every key a GUI theme can set, with its value in the dark and the light look.

## Cookbook

Short recipes that combine a few commands into something most games need, each with a program you can run.

- [Frame time](cookbook/frame-time.md): the same speed at any frame rate, with `MilliSecs`.
- [Camera shake](cookbook/camera-shake.md): a smooth shake that grows with each hit and dies away, with `Noise`.
- [Smooth follow](cookbook/smooth-follow.md): a camera that catches up with the player, with `Damp`.
- [Menus that slide in](cookbook/tweening.md): movement that slows down or bounces as it arrives, with `Ease` and `Lerp`.
- [Tuning with tweaks](cookbook/tuning.md): numbers that decide how the game feels, changed without editing the code, with `Tweak`.
- [Levels of detail](cookbook/level-of-detail.md): simpler models far away, switched without a pop, with `EntityDistance` and `EntityAlpha`.

## The language

Short pages on how the Blitz language works in Bolt, each with small programs you can run.

- [Variables and constants](language/variables.md): names, types, `Global`, `Local`, `Const`, `True`, `False`, `Pi`, `Int`, `Float`, `Str`.
- [Operators](language/operators.md): arithmetic, comparisons, `And`, `Or`, `Xor`, `Not`, the shifts, `Abs`, `Sgn`.
- [If and Select](language/conditions.md): choosing what to do.
- [Loops](language/loops.md): `For`, `While`, `Repeat` and `Exit`.
- [Functions](language/functions.md): `Function`, `Return` and what a function can see.
- [Type and objects](language/types.md): `Type`, `Field`, `New`, `Delete`, `Each`, `First`, `Last`, `Before`, `After`, `Insert`, `Handle`.
- [Arrays](language/arrays.md): `Dim` and arrays with a fixed size.
- [Data, Read and Restore](language/data.md): values kept inside the program.
- [Include](language/include.md): a program in several files.
- [Goto and Gosub](language/goto.md): jumps and subroutines.

## Commands by category

Bolt adds 175 commands that Blitz3D does not have, and the categories marked (Bolt's own) hold only those: a program that uses them does not run on real Blitz3D. Every command has a page, with its signature and its category; press F1 on it in your program, or pick its category here.

- [3D world](category:3d-world): Cameras, lights, shapes, and updating and drawing the 3D scene.
- [Animation](category:animation): Playing and cutting the animations of a model.
- [Audio](category:audio): Sounds, music and channels.
- [Bank](category:bank): Blocks of memory that you fill and read yourself.
- [Brush](category:brush): Looks that you lay over a mesh or a surface in one go.
- [BSP](category:bsp): Whole levels in the Quake 3 format, with their light maps.
- [Camera](category:camera): Range, view, fog and projection of a camera.
- [Camera effects](category:camera-effects): Glow, blur, depth of field and other effects on a camera's picture (Bolt's own).
- [Collision](category:collision): Making entities bump into each other, and reading what they hit.
- [Console](category:console): Text in and out: `Print`, `Write`, `Input`.
- [Draw](category:draw): Dots, lines, rectangles and ovals.
- [Entity](category:entity): Placing, moving and naming what is in a 3D scene.
- [File](category:file): Files and folders on the disk.
- [Graphics](category:graphics): Opening the window, colours, clearing and showing the picture.
- [GUI](category:gui): Menus, options screens and HUDs with buttons, check boxes, sliders and text fields (Bolt's own).
- [Image](category:image): Loading, drawing and changing pictures.
- [Input](category:input): Keyboard, mouse and joysticks.
- [Light](category:light): Colour, range and cone of a light.
- [Loading](category:loading): Loading 3D models from files.
- [Maths](category:maths): Angles, roots, rounding and random numbers.
- [MD2](category:md2): Models in the MD2 format and their animation.
- [Mesh](category:mesh): Building and changing the shape of a model.
- [Movie](category:movie): Playing film clips on the graphics screen.
- [NetGame](category:netgame): Games for several players over the network: hosting, joining, players and messages.
- [Physics 2D](category:physics-2d): Bodies, joints and a step for a flat world (Bolt's own).
- [Physics 3D](category:physics-3d): Bodies, gravity, pushes and joints for 3D entities (Bolt's own).
- [Pick](category:pick): Finding what is under a point or along a line.
- [Pixel](category:pixel): Reading and writing single pixels.
- [Placement](category:placement): Mirrors, cube maps and many copies of one mesh (Bolt's own).
- [Platform](category:platform): Which system the program runs on (Bolt's own).
- [Preferences](category:preferences): Settings and other values a game keeps from one run to the next (Bolt's own).
- [Render](category:render): Lighting, drawing into textures and clipping for mirrors and water (Bolt's own).
- [Shadow](category:shadow): Shadows of lights, and what casts and receives them (Bolt's own).
- [Socket](category:socket): Sending and receiving data over the network with TCP and UDP.
- [Sprite](category:sprite): Flat pictures in the 3D world, planes and mirrors.
- [Stream](category:stream): Reading and writing values in files and streams.
- [String](category:string): Cutting, searching and converting text.
- [Surface](category:surface): What a texture does on a surface, and plants that sway (Bolt's own).
- [System](category:system): The clock, timers, delays and the program itself.
- [Terrain](category:terrain): Landscapes drawn from a height map.
- [Text](category:text): Writing text on the graphics screen.
- [Texture](category:texture): Pictures wrapped on 3D models.
- [Tweak](category:tweak): Values tuned while the game is made, changed without editing the code (Bolt's own).
- [Not implemented](category:not-implemented): Blitz3D commands that Bolt does not provide.
