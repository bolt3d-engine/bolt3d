# TENSILE

A first-person physics puzzle demo in three clean white test chambers, with one amber tether. Carry and stack crates into staircases, hold buttons down, break glass with a charged pulse, climb a rope, swing over pits, pull crates off shelves and knock down towers of blocks. Everything moves by physics, and the chambers are lit with Bolt's shadows, glow and edge smoothing. It is a whole game: intro cards, menus, chamber select, settings, saved best times, music and credits.

Run it from its own folder (the examples pane does). `samples/blitz/games/tensile/README.md` tells what each chamber teaches, and the test modes.

## Keys

- W, A, S, D or the arrows: move. Mouse: look. Space: jump.
- Left button: fire the tether at an amber anchor plate or an object; again to let go. While carrying: throw.
- Right button: hold to charge a pulse, let go to push; a full charge breaks glass.
- E: carry or put down a crate.
- On the rope: Space, Q or the mouse wheel up climbs, the left Ctrl or C lowers, R lets go with a jump.
- Esc: pause.

## Commands to read about

- [EntityBody](command:EntityBody), [PushEntity](command:PushEntity), [ForceEntity](command:ForceEntity) and [EntityVelocity](command:EntityVelocity): the player, the crates, the tether's pull and the pulse.
- [LightShadows](command:LightShadows), [CreateGlow](command:CreateGlow) and [CreateEdgeSmoothing](command:CreateEdgeSmoothing): the look of the chambers.

## Media

The music and sounds come from [OpenGameArt.org](https://opengameart.org/), under CC0 and CC-BY 3.0. The title, author, licence and page of every work are in the game's own credits, `samples/blitz/games/tensile/CREDITS.md`, and on its credits screen. Every texture and model is drawn by the program.

The media belongs to its authors and is not covered by the code's licence; see `samples/blitz/MEDIA-LICENCE.md`.
