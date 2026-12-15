Starts the GUI's frame. The panels and controls that follow, up to `GuiEnd`, make the menu or the HUD shown in this frame.

## Things to know

- Each frame that shows a GUI calls `GuiBegin`, then the panels and controls, then `GuiEnd`, then `Flip`. There are no handles to keep and nothing to free. A frame without these calls shows no GUI, so call them in every frame the GUI is on the screen.
- Call it after the frame's own drawing (`Cls`, `RenderWorld`, images and text). The GUI is drawn over what the back buffer holds.
- A GUI that has just appeared takes no clicks, key presses or typing in its first frame. That is the first `GuiBegin` of the run, and the first after a frame without one. So the Escape that opens a pause menu is not that menu's `GuiBack`, and the click that opened a menu does not press a button in it. Keys and buttons held down, and the pointer's place, still count.
- A second `GuiBegin` before `GuiEnd`, or a `Flip` between them, stops the program with `GuiBegin without GuiEnd`.
- `GuiBegin` ... `GuiEnd` runs once per frame. A second pair in the same frame gets no clicks, key presses or typing (the first took them); keys and buttons held down, and the pointer's place, still count.
- The mouse is where `MouseX` and `MouseY` say. The GUI reads the keys, the mouse and the first gamepad, but it takes nothing away: `KeyHit`, `GetKey`, `MouseHit` and the others give the program the same results as without it.
- Sizes and places in the Gui commands are GUI units: pixels of a picture 720 pixels high. In a taller window the GUI grows with `GraphicsHeight()`. In a smaller one it keeps its size, so the text stays readable.
- `bolt run --input` drives the GUI too: `key` lines move between controls and press them, `type` lines type into the text field that has the keys, and `mouse` lines click.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D. The [menus and settings guide](../guides/menus-and-settings.md) shows whole programs.

## See also

- `GuiEnd`
- `GuiPanel`
- `GuiButton`
- `GuiTheme`
- `GuiKeys`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
clicks = 0
While Not KeyHit(1)
	Cls
	Text 10, 10, "The game draws first; the GUI goes on top."
	GuiBegin
	GuiPanel "menu", 0, 0, 260, 150, "center"
		GuiLabel "Clicked " + clicks + " times"
		If GuiButton("Click me", "primary") Then clicks = clicks + 1
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
