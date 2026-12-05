# Tutorial 5: a first 3D scene

A 3D scene needs three things: a camera to look, a light to see by, and something to look at. Here the something is a cube with a chequered texture, and it turns slowly.

Like Tutorial 4, this program loads a file. Run it from its example (the link at the end), not from the Run button on this page.

## Step 1: a 3D window

```bb
Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 5: a first 3D scene"
```

`Graphics3D` is `Graphics` for programs that draw 3D. Its numbers mean the same.

## Step 2: the camera

```bb
camera = CreateCamera()
PositionEntity camera,0,0,-5
CameraClsColor camera,20,30,60
```

Everything in a 3D world is an entity, and `CreateCamera` makes one that sees. It starts at the middle of the world, looking along the z axis, which is straight ahead into the screen. `PositionEntity` takes it to x 0, y 0, z -5: five steps back, so the middle of the world is in front of it. `CameraClsColor` is the colour the camera paints the window before it draws.

## Step 3: a light

```bb
light = CreateLight()
AmbientLight 70,70,70
```

`CreateLight` makes a light that shines along the z axis, as the camera looks. Since the camera is behind the cube, the light falls on the side of the cube that the camera sees. `AmbientLight` adds a little light that comes from nowhere, so the side that faces away from the light is dim and not black.

## Step 4: the cube and its texture

```bb
cube = CreateCube()
texture = LoadTexture("../media/checker.png")
If texture = 0 Then RuntimeError "The texture was not found: run this program from its own folder"
EntityTexture cube,texture
```

`CreateCube` makes a cube two units wide, at the middle of the world. A texture is a picture that is wrapped on a surface. `LoadTexture` loads one from a file, and `EntityTexture` puts it on the cube.

## Step 5: the loop

```bb
While Not KeyHit(1)
	TurnEntity cube,0.4,0.7,0
	UpdateWorld
	RenderWorld
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```

`TurnEntity` turns the cube a little more each round: 0.4 degrees about the sideways axis (pitch) and 0.7 about the upright axis (yaw). `UpdateWorld` moves what moves by itself, and `RenderWorld` draws everything the camera sees. After that, `Text` and `Flip` work as they did in 2D.

## The whole program

```bb run
; Tutorial 5: a first 3D scene. Written for this project (MIT licence, like the rest of the repository).
; A cube with a chequered texture turns slowly in front of a camera. Esc quits.

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 5: a first 3D scene"

camera = CreateCamera()
PositionEntity camera,0,0,-5
CameraClsColor camera,20,30,60

light = CreateLight()
AmbientLight 70,70,70

cube = CreateCube()
texture = LoadTexture("../media/checker.png")
If texture = 0 Then RuntimeError "The texture was not found: run this program from its own folder"
EntityTexture cube,texture

While Not KeyHit(1)
	TurnEntity cube,0.4,0.7,0
	UpdateWorld
	RenderWorld
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```

The finished program is also in the examples pane: [05-first-3d.bb](example:tutorials/05-first-3d.bb).

## Try next

- Give the cube a colour of its own with `EntityColor`.
- Change the numbers in `TurnEntity` to turn it another way.
- Move the camera nearer, to z = -3.
- Use `CreateSphere(16)` in place of `CreateCube`.
- Go on to [Tutorial 6: shadows](06-shadows.md).
