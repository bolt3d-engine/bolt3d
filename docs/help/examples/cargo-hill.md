# Cargo Hill

A side-view delivery game, and the demo of Bolt's 2D side. A little red cart on springy swing arms carries loose crates, barrels and a fragile glass box over hills, jumps, sagging plank bridges, see-saws and rolling logs, by day, at sunset and at night, in eight levels. Medals reward speed and cargo kept, and coins buy better wheels, suspension and engine in the garage, each changing the physics. No 3D at all: images, 2D drawing and Bolt's 2D physics.

Run it from its own folder (the examples pane does). `samples/blitz/games/cargo-hill/README.md` tells the rules, the levels and the test modes.

## Keys

- Right or D: drive; in the air, lift the nose.
- Left or A: brake, then reverse; in the air, lower the nose.
- Up or W: boost.
- R: restart the level. Esc or P: pause.
- Menus: Up and Down choose, Enter selects, Esc goes back; Left and Right move a volume slider. The mouse works too.

## Commands to read about

- [CreateBodyPin](command:CreateBodyPin) and [BodyJointLimits](command:BodyJointLimits): the wheels on their swing arms.
- [CreateBodySpring](command:CreateBodySpring): the suspension. [CreateBodyWeld](command:CreateBodyWeld): the cab and tail board.
- [CreateLineBody](command:CreateLineBody): the ground. [BodyFriction](command:BodyFriction): the tyres' grip.
- [ForceBody](command:ForceBody): the engine. [DrawBody](command:DrawBody) and [UpdateBodies](command:UpdateBodies): each frame.
- [GuiPanel](command:GuiPanel), [GuiButton](command:GuiButton), [GuiGrid](command:GuiGrid) and [GuiTheme](command:GuiTheme): the menus, in the game's own look (`theme.txt`).
- [SetPref](command:SetPref) and [PrefInt](command:PrefInt): the settings and progress. [Tweak](command:Tweak): the cart's numbers, to tune. Press F1 in the game to change them in a panel while it runs.

## Media

The music, sounds and some pictures come from [OpenGameArt.org](https://opengameart.org/), all under CC0. The title, author and page of every work are in the game's own credits, `samples/blitz/games/cargo-hill/CREDITS.md`, and on its credits screen. The cart, the level pieces, the hills and the night are drawn by the program.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
