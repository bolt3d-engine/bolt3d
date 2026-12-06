Gives the drawing buffer of one frame of a texture, so you can draw on the texture or read its pixels.

## Parameters

- `texture`: the texture.
- `frame`: which frame, counted from 0. Leave it out for frame 0.

## Returns

A buffer handle for `SetBuffer`, `ReadPixel`, `WritePixel`, `CopyRect`, `LockBuffer` and the drawing commands. A texture with an alpha channel but no colour has no buffer, and gives 0.

## Things to know

- Make the buffer current with `SetBuffer`, draw, and then go back with `SetBuffer BackBuffer()`. What you drew shows on the surfaces that use the texture at the next `RenderWorld`.
- Textures from one file loaded twice share their pixels, and so share the buffer: drawing shows in both.
- Without an alpha channel every pixel reads back opaque. With one (flag 3, or 4, which adds it), `WritePixel` keeps the alpha you write, while `Rect`, `Plot`, `Cls` and `Text` write opaque pixels.
- The buffer has the texture's size, which in the default compatibility mode is a power of two. Ask with `TextureWidth` and `TextureHeight`.
- A buffer is valid only while the texture lives. After the texture is freed and nothing else holds it, the buffer handle stops the program with `Buffer does not exist`.
- A cube map's frame 0 buffer draws into the face `SetCubeFace` chose.
- A `frame` the texture does not have stops the program with `Texture frame out of range`. The texture from `SceneTexture()` has no buffer: the program stops with `The scene texture cannot be drawn into`.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `CreateTexture`
- `SetBuffer`
- `WritePixel`
- `CopyRect`
- `SetCubeFace`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

tex = CreateTexture(128, 128)
EntityTexture cube, tex
buf = TextureBuffer(tex)

n = 0
While Not KeyHit(1)
	SetBuffer buf
	Color (n * 3) Mod 256, 120, 255 - (n * 3) Mod 256
	Oval 64 + 50 * Cos(n * 4) - 8, 64 + 50 * Sin(n * 4) - 8, 16, 16
	SetBuffer BackBuffer()
	Color 255, 255, 255
	TurnEntity cube, 0.2, 0.4, 0
	RenderWorld
	Text 10, 10, "Dots drawn into the texture buffer.  Esc: quit"
	Flip
	n = n + 1
Wend
End
```
