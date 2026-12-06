Chooses whether `ScaleImage`, `ResizeImage`, `RotateImage`, `TFormImage` and `LoadBuffer` smooth the pixels they make.

## Parameters

- `enable`: True or 1 smooths the result, False or 0 copies the nearest pixel instead. Any value other than 0 smooths.

## Things to know

- Smoothing is on until the program turns it off.
- Smoothed pictures look better when scaled or turned by a little; the nearest-pixel setting keeps the sharp square pixels of pixel art.
- The setting is used when a transform runs, so it does not change images that were already scaled or turned.
- Smoothing blends the outer edge of the picture with the mask colour, so a scaled picture can have a dark fringe when the mask is black. Turn smoothing off to avoid it.

## See also

- `ScaleImage`
- `ResizeImage`
- `RotateImage`
- `TFormImage`
- `LoadBuffer`

## Example

```bb run
Graphics 640,480,0,2
SetBuffer BackBuffer()

orb = LoadImage("../sprites/orb.bmp")

TFormFilter False
sharp = CopyImage(orb)
ScaleImage sharp,6,6

TFormFilter True
smooth = CopyImage(orb)
ScaleImage smooth,6,6

While Not KeyHit(1)
	Cls
	DrawImage sharp,40,60
	DrawImage smooth,300,60
	Text 40,230,"TFormFilter False"
	Text 300,230,"TFormFilter True"
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```
