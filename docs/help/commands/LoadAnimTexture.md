Loads one picture file that holds a grid of equal frames as a texture with several frames.

## Parameters

- `file$`: the name of the picture file.
- `flags`: how the texture is used, the numbers added together, as for `LoadTexture`: 1 colour, 2 alpha channel, 4 masked, 8 mipmapped (no effect), 16 clamp U, 32 clamp V, 64 sphere map, 128 cube map.
- `width`: the width of one frame in pixels.
- `height`: the height of one frame in pixels.
- `first`: the number of the first frame to take, counted from 0 along the rows from the top left.
- `count`: how many frames to take.

## Returns

The texture's handle, or 0 when the file cannot be read or the frames do not fit in it.

## Things to know

- Open a window with `Graphics3D` first, or the program stops with `3D Graphics mode not set`.
- Show a frame by giving its number to `EntityTexture` or `BrushTexture`, or get its pixels with `TextureBuffer(texture, frame)`.
- A `width` or `height` of 0 or less, a `first` below 0, or a `count` of 0 or less loads the whole file as one frame.
- A frame size that is larger than the file, or frames that run past its end, give 0. Using that 0 stops the program with `Texture does not exist`.
- All frames have the same size, and in the default compatibility mode it is rounded up to a power of two.
- The texture filters and the file cache work as they do for `LoadTexture`.
- Free the texture with `FreeTexture`.

## See also

- `LoadTexture`
- `EntityTexture`
- `BrushTexture`
- `TextureBuffer`
- `FreeTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

; stones.png is 128 x 128: four frames of 64 x 64
tiles = LoadAnimTexture("../media/stones.png", 1, 64, 64, 0, 4)
If tiles = 0 Then RuntimeError "stones.png not found"

n = 0
While Not KeyHit(1)
	frame = (n / 40) Mod 4
	EntityTexture cube, tiles, frame
	TurnEntity cube, 0.2, 0.4, 0
	RenderWorld
	Text 10, 10, "Frame " + frame + " of 4.  Esc: quit"
	Flip
	n = n + 1
Wend
End
```
