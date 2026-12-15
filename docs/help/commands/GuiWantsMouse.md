Tells whether the GUI is using the mouse, so that the game leaves it alone.

## Returns

1 when, at the last `GuiEnd`, the pointer was over a panel, a button, a check box, a slider, a text field or a scroll region, or the player held a press that started on a control. Otherwise 0.

## Things to know

- Ask it before the game takes a click: `If MouseHit(1) And GuiWantsMouse() = 0 Then Shoot()`. Then a click on a button does not also fire in the game.
- Labels, progress bars, images and spinners outside a panel do not count: a click goes through them. A HUD made of them leaves the mouse to the game.
- It answers for the last `GuiEnd`, so it can be asked anywhere in the frame, even before `GuiBegin`. Before the first `GuiEnd` it is 0. It counts only while that `GuiEnd` was in this frame or the last (since the `Flip` before last): once a frame without `GuiBegin` has passed, it is 0, and a GUI shown again gives 0 until its first `GuiEnd`.
- Draw a GUI every frame while it is shown, between every two `Flip`s. A frame without `GuiBegin` counts as the GUI hidden: a GUI drawn only every other frame gets 0 here before its `GuiBegin` on the frames it is drawn, and loses the clicks and keys of the frames it is not.
- Blitz3D does not have this command, so a program that uses it does not run on real Blitz3D.

## See also

- `GuiWantsKeys`
- `GuiEnd`
- `MouseHit`
- `MouseDown`

## Example

```bb run
Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
Dim dotX(200), dotY(200)
dots = 0
While Not KeyHit(1)
	; A click on the panel is the GUI's; a click elsewhere puts a dot.
	If MouseHit(1) And GuiWantsMouse() = 0 And dots < 200
		dots = dots + 1 : dotX(dots) = MouseX() : dotY(dots) = MouseY()
	EndIf
	Cls
	Color 230, 180, 60
	For i = 1 To dots : Oval dotX(i) - 5, dotY(i) - 5, 10, 10 : Next
	GuiBegin
	GuiPanel "tools", 10, 10, 200, 110
		GuiLabel dots + " dots"
		If GuiButton("Clear") Then dots = 0
	GuiEndPanel
	GuiEnd
	Flip
Wend
```
