Gives the width of one frame of a texture in pixels.

## Parameters

- `texture`: the texture.

## Returns

The width in pixels. Every frame of a texture has the same width.

## Things to know

- In the default compatibility mode a texture's sides are powers of two: `CreateTexture(100,60)` gives 128, and a loaded picture is stretched up to the next power of two. With `bolt run --no-compat-3d` you get the size of the file or of the call.
- The empty texture that `GetBrushTexture` gives for an unused layer has no frames, and asking its width stops the program with `Texture has no frames`.
- For the texture from `SceneTexture()` the answer is `GraphicsWidth()`.
- A texture handle that was freed, or never made (a failed `LoadTexture` gives 0), stops the program with `Texture does not exist`.

## See also

- `TextureHeight`
- `CreateTexture`
- `LoadTexture`
- `TextureBuffer`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

made = CreateTexture(100, 60)
loaded = LoadTexture("../media/stones.png")
If loaded = 0 Then RuntimeError "stones.png not found"

While Not KeyHit(1)
	Cls
	Text 10, 10, "CreateTexture(100, 60) is " + TextureWidth(made) + " wide"
	Text 10, 30, "stones.png is " + TextureWidth(loaded) + " wide"
	Text 10, 60, "Esc: quit"
	Flip
Wend
End
```
