# Nimbus Roll

A ball rolls through labyrinths floating high above the clouds, in ten levels from a gentle first island to the Sky Citadel: narrow bridges, ramps and jumps, drifting platforms, turning bridges and sweeping arms, teleporters, bumpers and pistons, crumbling tiles, switches and gates, fans, and a light and a heavy ball. The ball is a real physics body, and so are the platforms, gates and bumpers. It is a whole game: intro, menus, level select, settings, saved progress, music and credits.

Run it from its own folder (the examples pane does); the media and levels are found by relative paths. `samples/blitz/games/nimbus-roll/README.md` tells the rest: the levels, the score and the test modes.

## Keys

- W, A, S, D or the arrows: roll, relative to the camera. Space: jump.
- Mouse, or Q and E: turn the camera.
- R: back to the last checkpoint (costs a life).
- Esc or P: pause. F12: a screenshot.
- Menus: Up and Down or the mouse choose, Enter picks, Left and Right move a slider, Esc goes back.

## Commands to read about

- [EntityBody](command:EntityBody) and [WorldGravity](command:WorldGravity): the ball, the platforms and the gates are bodies.
- [ForceEntity](command:ForceEntity): rolling the ball.
- [UpdateWorld](command:UpdateWorld): one step of physics each frame.
- [LightShadows](command:LightShadows) and [CreateGlow](command:CreateGlow): the higher graphics settings.
- [GuiPanel](command:GuiPanel) and [GuiTheme](command:GuiTheme): the menus, in the game's own look from `theme.txt`.
- [SetPref](command:SetPref) and [PrefInt](command:PrefInt): the settings and the progress, kept between runs.
- [Tweak](command:Tweak): the ball's speeds and jumps, gravity and the camera, tunable without editing the code. Press F1 in the game to change them in a panel while it runs.

## Media

The music, sounds and textures come from [OpenGameArt.org](https://opengameart.org/), under CC0 and CC-BY 3.0. The title, author, licence and page of every work are in the game's own credits, `samples/blitz/games/nimbus-roll/CREDITS.md`, and on its credits screen. The levels and models are made for Bolt.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
