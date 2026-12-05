# Tutorial 4: images

Here you load two small pictures, move them and find out when they touch. The pictures are in the `sprites` folder, beside the folder with the tutorials.

Because the program loads files, run it from its example (the link at the end). The Run button on this page runs a copy that is not next to the pictures, so it cannot find them.

## Step 1: load the pictures

```bb
rover = LoadImage("../sprites/rover.bmp")
orb = LoadImage("../sprites/orb.bmp")
If rover = 0 Or orb = 0 Then RuntimeError "The pictures were not found: run this program from its own folder"
MidHandle rover
MidHandle orb
```

`LoadImage` reads a picture from a file and gives back a number that stands for it. The path starts with `../`, which means one folder up, because the program sits in `tutorials` and the pictures sit in `sprites`. If the file is not found, the number is 0, and the `If` line stops the program with a message that says what went wrong.

Each picture has a handle, the point that you place when you draw it. It starts at the top left corner. `MidHandle` moves it to the middle, so that a picture drawn at a place is centred on that place.

## Step 2: where the orb is, and which way it goes

```bb
orbX = 400
orbY = 300
dx = 3
dy = 2
```

The orb drifts about by itself. `dx` and `dy` are how far it moves each round across and down.

## Step 3: move the orb

Inside the loop (the same loop as in the earlier tutorials):

```bb
	orbX = orbX + dx
	orbY = orbY + dy
	If orbX < 12 Or orbX > 788 Then dx = -dx
	If orbY < 12 Or orbY > 588 Then dy = -dy
```

When the orb gets near an edge, turning its step around (`-dx`) sends it back.

## Step 4: draw the pictures

```bb
	Cls
	DrawImage orb,orbX,orbY
	DrawImage rover,MouseX(),MouseY()
```

`DrawImage` draws a picture at a place. The rover goes where the mouse pointer is.

## Step 5: did they touch?

```bb
	If ImagesCollide(rover,MouseX(),MouseY(),0,orb,orbX,orbY,0)
		Text 10,10,"Touching!"
	Else
		Text 10,10,"Move the mouse to catch the orb. Esc: quit"
	EndIf
```

`ImagesCollide` is true when a drawn part of one picture lies on a drawn part of the other. It looks at the real pixels, not at the boxes round the pictures, so the rover and the orb must touch each other and not just come near. The 0 after each place is the frame to use. A picture with one frame, like these two, has only frame 0. Black counts as see-through in these pictures, which is why they are not drawn as boxes.

## The whole program

```bb run
; Tutorial 4: images. Written for this project (MIT licence, like the rest of the repository).
; The rover follows the mouse. The orb drifts about. When the two touch, the screen says so. Esc quits.

Graphics 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 4: images"

rover = LoadImage("../sprites/rover.bmp")
orb = LoadImage("../sprites/orb.bmp")
If rover = 0 Or orb = 0 Then RuntimeError "The pictures were not found: run this program from its own folder"
MidHandle rover
MidHandle orb

orbX = 400
orbY = 300
dx = 3
dy = 2

While Not KeyHit(1)
	orbX = orbX + dx
	orbY = orbY + dy
	If orbX < 12 Or orbX > 788 Then dx = -dx
	If orbY < 12 Or orbY > 588 Then dy = -dy

	Cls
	DrawImage orb,orbX,orbY
	DrawImage rover,MouseX(),MouseY()

	Color 255,255,255
	If ImagesCollide(rover,MouseX(),MouseY(),0,orb,orbX,orbY,0)
		Text 10,10,"Touching!"
	Else
		Text 10,10,"Move the mouse to catch the orb. Esc: quit"
	EndIf
	Flip
Wend
End
```

The finished program is also in the examples pane: [04-images.bb](example:tutorials/04-images.bb). Open it from there and run it.

## Try next

- Draw a second orb, with its own `orbX2` and `orbY2`, and test both.
- Change `dx` and `dy` for a faster orb.
- Count how many frames the two are touching and show the count with `Text`.
- Go on to [Tutorial 5: a first 3D scene](05-first-3d.md).
