Gives the number of textures that exist at the moment.

## Returns

The count of textures made with `CreateTexture` and the `Load` commands that have not been freed. It is 0 when there are none, and also before `Graphics3D`.

## Things to know

- `CreateTexture` adds one each time. `LoadTexture` of the same file with the same flags counts once.
- `FreeTexture` takes one away. A texture that a brush or an entity still holds is counted until that goes too.
- `ClearWorld` frees every texture, so the count falls to 0. `ClearWorld 1,1,0` keeps them.
- A texture whose file was not found draws as plain white and is not counted. In Blitz3D it is.
- Use it to find textures a program forgets to free.

## See also

- `CreateTexture`
- `LoadTexture`
- `FreeTexture`
- `ClearWorld`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()

Dim tex(7)
count = 0
While Not KeyHit(1)
	If KeyHit(200) And count < 8 Then
		tex(count) = CreateTexture(32, 32)
		count = count + 1
	EndIf
	If KeyHit(208) And count > 0 Then
		count = count - 1
		FreeTexture tex(count)
	EndIf
	Cls
	Text 10, 10, "Textures: " + ActiveTextures()
	Text 10, 30, "Up: make one.  Down: free one.  Esc: quit"
	Flip
Wend
End
```
