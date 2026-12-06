Sets how a texture combines with the colours already on the surface, in the layer it is in.

## Parameters

- `texture`: the texture.
- `blend`: 0 the layer does nothing. 1 alpha: the colour so far is mixed with the texture's colour by the texture's own alpha, so a texture with no alpha channel replaces it. 2 multiply, which is where every texture starts: the two colours are multiplied, so the picture is shaded by the colour so far. 3 add: the texture's colour is added, which brightens. 4 dot3: each colour is stretched to -1 to 1 and the result is their dot product as a grey; it is for bump pictures and does not follow the lights. 5 multiply, then double, which brightens.

## Things to know

- The colour so far starts as the surface's own colour, which is the brush or entity colour, so with multiply (2) a texture in layer 0 is tinted by it. A red texture on a grey (100,100,100) surface gives dark red with 2, plain red with 1 and light red with 3.
- Blend 0 makes the layer disappear. A layer with a role (`TextureRole`) also works only while its blend is not 0.
- The setting belongs to the texture, not to the handle: every handle, brush and entity that shows the texture changes with it. Two `LoadTexture` calls of one file keep their own blends.
- A number outside 0 to 5 is kept as given.
- A bad texture handle stops the program with `Texture does not exist`.

## See also

- `TextureCoords`
- `TextureRole`
- `BrushBlend`
- `EntityTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -4
lamp = CreateLight()
cube = CreateCube()

stones = LoadTexture("../media/stones.png")
checker = LoadTexture("../media/checker.png")
If stones = 0 Or checker = 0 Then RuntimeError "texture not found"
ScaleTexture checker, 0.5, 0.5
EntityTexture cube, stones, 0, 0
EntityTexture cube, checker, 0, 1

n = 0
While Not KeyHit(1)
	blend = 1 + (n / 80) Mod 5     ; 1 to 5
	TextureBlend checker, blend
	TurnEntity cube, 0.2, 0.4, 0
	RenderWorld
	Text 10, 10, "Checker layer, TextureBlend " + blend + ".  Esc: quit"
	Flip
	n = n + 1
Wend
End
```
