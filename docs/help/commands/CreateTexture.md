Makes a new texture of the given size, with one or more frames, that starts out opaque black and that you can draw into.

## Parameters

- `width`: the width of a frame in pixels.
- `height`: the height of a frame in pixels.
- `flags`: how the texture is used, the numbers added together: 1 colour, 2 alpha channel, 4 masked (pixels with an alpha of 0 are not drawn; in a loaded file black pixels get that alpha, but on a made texture black stays solid unless you write alpha 0 with `WritePixel`), 8 mipmapped (every texture is mipmapped anyway, so it changes nothing), 16 clamp U (no repeat sideways), 32 clamp V (no repeat up and down), 64 sphere map, 128 cube map. 256 and 512 are accepted and do nothing. Leave it out for 0.
- `frames`: how many frames the texture has. Leave it out for 1.

## Returns

The texture's handle.

## Things to know

- Open a window with `Graphics3D` first, or the program stops with `3D Graphics mode not set`.
- In the default compatibility mode each side is rounded up to the next power of two, so `CreateTexture(100,60)` is 128 by 64 pixels. Ask with `TextureWidth` and `TextureHeight`. `bolt run --no-compat-3d` keeps the size you asked for.
- To draw on it, make `TextureBuffer(texture)` the current buffer with `SetBuffer`, draw as on any buffer, then return to `BackBuffer()`. What you draw shows on the surfaces at the next `RenderWorld`.
- Pixels written with `Rect`, `Plot` or `Cls` are opaque. For see-through pixels use flag 2 or 4 and write them with `WritePixel`.
- A texture with the alpha flag (2) but not the colour flag (1) has no buffer: `TextureBuffer` gives 0.
- A cube map (128) must come out square or the program stops with `Illegal texture size`.
- `frames` below 1 stops the program with `Illegal number of texture frames`. A side below 1, or larger than the graphics card allows, stops it with `Illegal texture size`. Too many frames for the memory stops it with `Out of memory`.
- Free the texture with `FreeTexture` when you are done.

## See also

- `LoadTexture`
- `TextureBuffer`
- `EntityTexture`
- `FreeTexture`
- `SetBuffer`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

tex = CreateTexture(128, 128)
SetBuffer TextureBuffer(tex)
Color 230, 230, 230
Rect 0, 0, 128, 128
Color 200, 40, 40
Rect 0, 0, 64, 64
Rect 64, 64, 64, 64
Color 20, 20, 120
Oval 32, 32, 64, 64, False
SetBuffer BackBuffer()
Color 255, 255, 255
EntityTexture cube, tex

While Not KeyHit(1)
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "A texture drawn with Rect and Oval.  Esc: quit"
	Flip
Wend
End
```
