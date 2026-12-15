Shows an image, or one frame of an anim image, in the GUI.

## Parameters

- `image`: the image, from `LoadImage`, `LoadAnimImage` or `CreateImage`.
- `frame`: which frame of the image to show, from 0. 0 unless given.
- `class$`: a class for the theme. Images take no theme keys yet. Empty for none.

## Things to know

- The image is shown at its own size in GUI units, from the left of its place. In a window 720 pixels high or less, that is its size in pixels.
- It only shows. A click goes through it, as through a label.
- The image is drawn at `GuiEnd`, as it is at the time of the `GuiImage` call. An image freed or drawn into after the call, before `GuiEnd`, is still shown as it was.
- A handle that is no image, or an image already freed, stops the program with `Image does not exist`. A frame the image does not have stops it with `Image frame out of range`. Outside `GuiBegin` and `GuiEnd` it stops with `Gui commands need GuiBegin first`.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiAnimImage`
- `LoadImage`
- `CreateImage`
- `GuiLabel`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
; A small picture drawn by the program, so the example needs no file.
coin = CreateImage(48, 48)
SetBuffer ImageBuffer(coin)
Color 230, 180, 60 : Oval 0, 0, 48, 48
Color 250, 220, 120 : Oval 12, 12, 24, 24
SetBuffer BackBuffer()
coins = 0
While Not KeyHit(1)
	Cls
	GuiBegin
	GuiPanel "purse", 20, 20, 200, 160
		GuiImage coin
		GuiLabel coins + " coins"
		If GuiButton("Add a coin") Then coins = coins + 1
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
