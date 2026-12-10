# The keyboard and the mouse, live

A little keyboard on the screen that lights each key you hold, a list of the keys you have just pressed, and the mouse: its place, how far it moved, its three buttons, the clicks counted and the wheel. Game pads do not work in Bolt yet, so the program does not read one.

Run it from its own folder (the examples pane does). It needs no files of its own.

## Keys

- The keys drawn on the little keyboard: each lights while held and is added to the list when pressed.
- Mouse: move, click and turn the wheel.
- Space: clear the counters.
- Esc: quit.

## Commands to read about

- [KeyDown](command:KeyDown): true for as long as a key is held; this lights the keys.
- [KeyHit](command:KeyHit): counts a press once; this fills the list.
- [MouseX](command:MouseX): where the pointer is (with [MouseY](command:MouseY)).
- [MouseXSpeed](command:MouseXSpeed): how far the mouse moved since the last time it was asked.
- [MouseDown](command:MouseDown): a button held now.
- [MouseHit](command:MouseHit): a button pressed since the last time it was asked.
- [MouseZ](command:MouseZ): the position of the wheel.
