Gives the full path of the file a texture was loaded from, in lower case.

## Parameters

- `texture`: the texture.

## Returns

The full path of the file, with every letter in lower case, whatever way you wrote the name in `LoadTexture`. For a texture made by `CreateTexture` it is an empty string.

## Things to know

- Two loads of one file give the same name, even when you wrote the name in different cases or with `..` in the path.
- The empty texture that `GetBrushTexture` gives for an unused layer also has the name "".
- Because the path is in lower case, compare it with `Lower(...)` of your own text.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `LoadTexture`
- `GetBrushTexture`
- `CreateTexture`
- `TextureWidth`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

loaded = LoadTexture("../media/Stones.PNG")
If loaded = 0 Then RuntimeError "stones.png not found"
made = CreateTexture(32, 32)

While Not KeyHit(1)
	Cls
	Text 10, 10, "Loaded: " + TextureName(loaded)
	Text 10, 30, "Created: [" + TextureName(made) + "]"
	Text 10, 60, "Esc: quit"
	Flip
Wend
End
```
