# Tutorial 2: drawing

Here you draw shapes with the drawing commands and make one of them move. The drawing happens inside a loop that runs many times a second.

## Step 1: a window you can draw on

```bb
Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 2: drawing"
```

`SetBuffer BackBuffer()` says you will draw on a hidden picture and show it only when it is finished. That way you never see a half-drawn picture. `BackBuffer` gives that hidden picture, and `Flip` (step 3) shows it.

## Step 2: the loop

```bb
x = 0

While Not KeyHit(1)
	Cls

Wend
End
```

The lines between `While` and `Wend` run again and again until you press Esc. `KeyHit(1)` is true for the Esc key, and `Not` turns that around: the loop goes on while Esc has not been hit. `Cls` clears the hidden picture at the start of each round, so each round is drawn from nothing. The variable `x` is for the moving circle in step 4.

## Step 3: shapes and a flip

Put these lines inside the loop, after `Cls`:

```bb
	Color 40,60,120
	Rect 0,450,800,150,True
	Color 255,255,255
	Rect 50,50,200,100,False
	Color 255,200,0
	Oval 600,40,100,100,True
	Color 255,80,80
	Line 50,200,750,200
```

`Rect` draws a rectangle: its left and top corner, then its width and height. `Oval` draws an oval inside the same kind of box. A box with equal width and height gives a circle. The last number is `True` for a filled shape and `False` for an outline. `Line` goes from one point to another. The point 0,0 is the top left corner of the window, and y grows downwards.

## Step 4: something that moves

Add these lines after the shapes, still inside the loop:

```bb
	x = x + 3
	If x > 800 Then x = -60
	Color 80,220,120
	Oval x,370,60,60,True
```

Each round, `x` grows by 3, so the green circle is drawn three pixels further right every time. When it has left the window on the right, `x` jumps back to -60, just off the left edge.

## Step 5: show it

Finish the loop with a line of text and a `Flip`:

```bb
	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
```

`Text` writes words at a place you choose. `Flip` shows the hidden picture you have just drawn. Leave it out and the window stays empty.

## The whole program

```bb run
; Tutorial 2: drawing. Written for this project (Apache 2.0 licence, like the rest of the repository).
; It draws shapes again and again in a loop, and one of them moves. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 2: drawing"

x = 0

While Not KeyHit(1)
	Cls

	Color 40,60,120
	Rect 0,450,800,150,True
	Color 255,255,255
	Rect 50,50,200,100,False
	Color 255,200,0
	Oval 600,40,100,100,True
	Color 255,80,80
	Line 50,200,750,200

	x = x + 3
	If x > 800 Then x = -60
	Color 80,220,120
	Oval x,370,60,60,True

	Color 255,255,255
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```

The finished program is also in the examples pane: [02-drawing.bb](example:tutorials/02-drawing/main.bb).

## Try next

- Add a second moving circle that goes the other way.
- Draw a row of lines with a `For` loop.
- Make the circle faster, or make it bounce back from the right edge instead of starting again at the left.
- Go on to [Tutorial 3: input](03-input.md).
