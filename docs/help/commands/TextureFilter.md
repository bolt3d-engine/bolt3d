Adds texture flags to every later load whose file name contains some text.

## Parameters

- `match_text$`: the text to look for in the file name, as you wrote it in the load. Capitals do not matter. An empty string matches every file.
- `texture_flags`: the flags to add, the numbers added together, as for `LoadTexture`: 1 colour, 2 alpha channel, 4 masked, 8 mipmapped (no effect), 16 clamp U, 32 clamp V, 64 sphere map, 128 cube map. Leave it out for 0.

## Things to know

- Open a window with `Graphics3D` first, or the program stops with `3D Graphics mode not set`.
- The filter works for `LoadTexture`, `LoadAnimTexture` and `LoadBrush`, not for `CreateTexture`, and only for loads made after the call.
- Every filter that matches adds its flags, so several can apply to one file.
- A program starts with one filter that has empty text and the flags 1 and 8, which gives every loaded texture its colour. `ClearTextureFilters` removes it too, and a new `Graphics3D` brings it back.
- The match is on the name you passed, not the full path: `TextureFilter "media", 16` matches `"../media/sand.png"` but not `"sand.png"`.

## See also

- `ClearTextureFilters`
- `LoadTexture`
- `LoadAnimTexture`
- `LoadBrush`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -6
lamp = CreateLight()

TextureFilter "sand", 16 + 32          ; files with "sand" in the name do not repeat
repeating = LoadTexture("../media/stones.png")
clamped = LoadTexture("../media/sand.png")
If repeating = 0 Or clamped = 0 Then RuntimeError "texture not found"
ScaleTexture repeating, 0.5, 0.5
ScaleTexture clamped, 0.5, 0.5

a = CreateCube()
PositionEntity a, -1.6, 0, 0
EntityTexture a, repeating
b = CreateCube()
PositionEntity b, 1.6, 0, 0
EntityTexture b, clamped

While Not KeyHit(1)
	TurnEntity a, 0, 0.3, 0
	TurnEntity b, 0, 0.3, 0
	RenderWorld
	Text 10, 10, "Left: repeats twice.  Right: clamped by the filter.  Esc: quit"
	Flip
Wend
End
```
