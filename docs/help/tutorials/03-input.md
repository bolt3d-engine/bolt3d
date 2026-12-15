# Tutorial 3: input

This program reacts to you. The arrow keys move a square, a circle follows the mouse, and the left mouse button changes the circle's colour.

## Step 1: the window and a place to start

```bb
Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 3: input"

x = 380
y = 280
```

This is the same start as in [Tutorial 2](02-drawing.md). The two variables `x` and `y` are where the square is. They start near the middle of the window.

## Step 2: the arrow keys

Open the loop and read the keys:

```bb
While Not KeyHit(1)
	If KeyDown(203) Then x = x - 5
	If KeyDown(205) Then x = x + 5
	If KeyDown(200) Then y = y - 5
	If KeyDown(208) Then y = y + 5
```

`KeyDown` is true for as long as a key is held. Each key has a number: 203 is the left arrow, 205 the right, 200 up and 208 down. Each round the key is held, the square moves five pixels. `KeyHit` (used for Esc) is different: it is true once per press, which suits a key that does one thing and not a held key.

## Step 3: stay inside the window

```bb
	x = Clamp(x, 0, 760)
	y = Clamp(y, 0, 560)
```

The square is 40 pixels wide, so its left edge can go no further right than 760. `Clamp(x, 0, 760)` gives `x` back when it is between 0 and 760, and otherwise the nearest of the two, so these two lines pull the square back when it would leave the window.

## Step 4: draw the square

```bb
	Cls
	Color 80,160,255
	Rect x,y,40,40,True
```

## Step 5: the mouse

```bb
	If MouseDown(1)
		Color 255,70,70
	Else
		Color 255,255,255
	EndIf
	Oval MouseX() - 15,MouseY() - 15,30,30,True
```

`MouseX` and `MouseY` give the place of the pointer. `MouseDown(1)` is true while the left button is held. The `If` block chooses the colour, red or white. The circle is 30 pixels wide, so taking 15 from each place puts its middle under the pointer.

Last come two lines of text and the `Flip` that shows the picture, then `Wend` and `End`. They are in the whole program below.

## The whole program

```bb run
; Tutorial 3: input. Written for this project (Apache 2.0 licence, like the rest of the repository).
; The arrow keys move a square. A circle follows the mouse, and the left button makes it red. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 3: input"

x = 380
y = 280

While Not KeyHit(1)
	If KeyDown(203) Then x = x - 5
	If KeyDown(205) Then x = x + 5
	If KeyDown(200) Then y = y - 5
	If KeyDown(208) Then y = y + 5

	x = Clamp(x, 0, 760)
	y = Clamp(y, 0, 560)

	Cls
	Color 80,160,255
	Rect x,y,40,40,True

	If MouseDown(1)
		Color 255,70,70
	Else
		Color 255,255,255
	EndIf
	Oval MouseX() - 15,MouseY() - 15,30,30,True

	Color 255,255,255
	Text 10,10,"Arrows: move the square   Mouse: move the circle   Left button: red   Esc: quit"
	Text 10,30,"Square at " + x + ", " + y
	Flip
Wend
End
```

The finished program is also in the examples pane: [03-input.bb](example:tutorials/03-input/main.bb).

## Try next

- Use `MouseDown(2)` for the right button and change the circle's size.
- Make the square move faster while Shift is held (the key number for the left Shift is 42).
- Print the mouse position with `Text`.
- Go on to [Tutorial 4: images](04-images.md).
