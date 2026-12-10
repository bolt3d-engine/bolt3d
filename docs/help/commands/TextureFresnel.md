Makes a texture's strength depend on the viewing angle, as a reflection on water or glass does: weak when you look straight at the surface and strong when you look along it.

## Parameters

- `texture`: the texture.
- `facing#`: the strength when seen face-on, from 0 to 1 (values outside are clamped).
- `power#`: how fast the strength rises towards full at grazing angles. The smaller the power, the faster it rises.

## Things to know

- In numbers: strength = facing + (1 - facing) * (1 - c) ^ power, where c is the cosine between the surface's normal (after any normal map) and the direction to the camera. The back of a two-sided surface counts as its front.
- A power of 0 or less switches it off. That is the default: full strength, as in Blitz3D.
- It works on cube maps too.
- A bad texture handle stops the program with `Texture does not exist`.
- A `facing` that is NaN, or a `power` that is NaN or infinite, stops the program with `TextureFresnel: facing and power must be numbers`.

## See also

- `TextureRole`
- `TextureDistortion`
- `SceneTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 0, -3
CameraClsColor cam, 110, 150, 200
light = CreateLight()
ball = CreateSphere(32)
stones = LoadTexture("../media/stones.png")
checker = LoadTexture("../media/checker.png")
TextureBlend checker, 1
TextureFresnel checker, 0, 2   ; none face-on, full at the rim
EntityTexture ball, stones, 0, 0
EntityTexture ball, checker, 0, 1
While Not KeyHit(1)
	TurnEntity ball, 0, 0.5, 0
	RenderWorld
	Text 10, 10, "The checker layer shows only towards the rim.  Esc: quit"
	Flip
Wend
End
```
