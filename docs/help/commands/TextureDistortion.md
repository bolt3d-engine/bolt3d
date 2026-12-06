Sets how far a distortion texture moves the layers that are placed by screen position. It only has an effect while the texture's role is 3 (see `TextureRole`); you may set it at any time, whatever the role.

## Parameters

- `texture`: the texture, which has the distortion role.
- `amount#`: the strength. Full red moves a layer by `amount` times the picture's width, and full green by `amount` times its height. It starts at 0.02. A negative amount moves the other way, and 0 moves nothing.

## Things to know

- Where a shifted look-up leaves the shifted texture, its clamp flags (16 and 32) repeat the edge. Without them it wraps round.
- In the default compatibility mode, a texture that `RenderCamera` drew into is rounded up to a power of two, so a distortion can pull in the black band outside the drawn picture. Shift one way only, or draw the picture a little larger than the view.
- A bad texture handle stops the program with `Texture does not exist`.
- An amount that is not a finite number (NaN, or infinite) stops the program with `TextureDistortion: amount must be a number`.

## See also

- `TextureRole`
- `TextureFresnel`
- `SceneTexture`

## Example

```bb run
Graphics3D 640,480,0,2
SetBuffer BackBuffer()
cam = CreateCamera()
PositionEntity cam, 0, 2, -6
CameraClsColor cam, 110, 150, 200
ground = CreatePlane()
floorTex = LoadTexture("../media/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex
glass = CreateCube()
ScaleEntity glass, 3, 1.5, 0.05
PositionEntity glass, 0, 1.5, 0
behind = SceneTexture()
TextureCoords behind, 2
ripples = LoadTexture("../media/ripples-normal.png")
TextureRole ripples, 3              ; a distortion layer
EntityTexture glass, behind, 0, 0
EntityTexture glass, ripples, 0, 1
EntityFX glass, 1
EntityColor glass, 225, 235, 255
While Not KeyHit(1)
	t# = MilliSecs() / 1000.0
	v# = 0.03 + 0.03 * Sin(t * 90)
	TextureDistortion ripples, v
	PositionTexture ripples, t * 0.1, t * 0.07
	RenderWorld
	Text 10, 10, "TextureDistortion " + Int(v * 1000) / 1000.0 + ".  Esc: quit"
	Flip
Wend
End
```
