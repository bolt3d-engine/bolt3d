Loads a picture file as a texture you can put on 3D models.

## Parameters

- `file$`: the name of the picture file.
- `flags`: how the texture is used, the numbers added together: 1 colour, 2 alpha channel, 4 masked (black is see-through), 8 mipmapped (every texture is mipmapped anyway, so it changes nothing), 16 clamp U (no repeat sideways), 32 clamp V (no repeat up and down), 64 sphere map, 128 cube map. Leave it out for 1.

## Returns

The texture's handle, or 0 when the file is missing or cannot be read.

## Things to know

- Open a window with `Graphics3D` first, or the program stops with `3D Graphics mode not set`.
- A 0 result is not an error by itself, but using it afterwards stops the program with `Texture does not exist`. Test it before you go on.
- Every load also gets the flags of each `TextureFilter` whose text is in the file name (any case). The built-in filter adds colour, so a plain load always has colour.
- Loading one file twice gives two handles with their own settings (scale, blend and the like) over the same pixels. Drawing into one's `TextureBuffer` shows in the other. `TextureName` gives the same name for both.
- In the default compatibility mode a picture whose sides are not powers of two is stretched up to the next ones. Ask with `TextureWidth` and `TextureHeight`.
- A cube map (128) must be six squares side by side in one row; any other layout gives 0.
- Free the texture with `FreeTexture` when you are done.

## See also

- `LoadAnimTexture`
- `CreateTexture`
- `EntityTexture`
- `TextureFilter`
- `FreeTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

tex = LoadTexture("../media/stones.png")
If tex = 0 Then RuntimeError "stones.png not found"
EntityTexture cube, tex

While Not KeyHit(1)
	TurnEntity cube, 0.4, 0.6, 0
	RenderWorld
	Text 10, 10, "stones.png, " + TextureWidth(tex) + " x " + TextureHeight(tex) + " pixels.  Esc: quit"
	Flip
Wend
End
```
