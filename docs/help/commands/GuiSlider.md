Shows a slider between two numbers and gives its new value when the player moves it.

## Parameters

- `text$`: the text before the slider. It is also the slider's name in its panel.
- `value#`: the value the slider shows now.
- `min#`: the value at the left end.
- `max#`: the value at the right end. Given the wrong way round, `min#` and `max#` are swapped.
- `class$`: a class for the theme, such as `"wide"` for keys like `slider.wide.fill-color`. Empty for none.

## Returns

The new value: the value given, or where the player put the slider in this frame. A value moved by the player is between `min#` and `max#`.

## Things to know

- Give it the value and keep what it gives back: `speed# = GuiSlider#("Speed", speed#, 1, 10)`. A setting kept with `SetPref` works the same way: `SetPref "volume", GuiSlider#("Volume", PrefFloat("volume", 1), 0, 1)`. `SetPref` writes the file only when the value changed.
- The player drags the slider, or clicks on its track. While it has the focus, Left and Right move it by a twentieth of the range.
- A value outside `min#` and `max#` is drawn at the nearer end and given back unchanged until the player moves the slider.
- A click does not give a slider the keyboard focus, so the arrow keys stay the game's. Only the keys and the gamepad move the focus to it.
- Outside `GuiBegin` and `GuiEnd` it stops the program with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiCheckBox`
- `GuiProgress`
- `GuiTextField`
- `SetPref`
- `PrefFloat`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
size# = 40
While Not KeyHit(1)
	Cls
	Color 230, 180, 60
	Oval 400 - size, 260 - size, size * 2, size * 2
	GuiBegin
	GuiPanel "size", 20, 20, 300, 90
		size = GuiSlider#("Size", size, 10, 150)
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
