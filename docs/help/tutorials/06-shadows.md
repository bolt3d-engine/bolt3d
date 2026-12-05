# Tutorial 6: shadows

This is the scene of [Tutorial 5](05-first-3d.md) with a floor and a light that casts shadows. In Bolt that takes one extra command.

Run it from its example (the link at the end): it loads a file, which the Run button on this page cannot find.

## Step 1: a camera that looks down a little

```bb
camera = CreateCamera()
PositionEntity camera,0,2,-7
RotateEntity camera,12,0,0
CameraClsColor camera,20,30,60
```

The camera is higher (y 2) and further back (z -7) than before. `RotateEntity` sets how an entity faces: pitch, yaw, roll, in degrees. A pitch of 12 tips the camera to look 12 degrees downwards, so the floor comes into view.

## Step 2: a light that shines down

```bb
light = CreateLight()
RotateEntity light,50,60,0
LightShadows light,1
AmbientLight 60,60,60
```

A light shines the way it faces. Pitch 50 makes it shine steeply downwards, and yaw 60 turns it to one side, so the shadows fall to the side and not straight under the things that cast them. `LightShadows light,1` switches shadows on for this light. With it on, every shape casts a shadow and receives shadows, unless you say otherwise.

## Step 3: a floor

```bb
ground = CreatePlane()
PositionEntity ground,0,-2.5,0
floorTexture = LoadTexture("../media/checker.png")
If floorTexture = 0 Then RuntimeError "The texture was not found: run this program from its own folder"
ScaleTexture floorTexture,8,8
EntityTexture ground,floorTexture
```

`CreatePlane` makes a flat floor that goes on for ever. `PositionEntity` lowers it to y -2.5, far enough below the cube that the cube never touches it as it turns. `ScaleTexture` changes how big the squares of the texture look on the floor. The two numbers stretch the texture across and along it, and 8,8 gives a fine check, as in the larger sample shadows.bb. Try other numbers to see.

## Step 4: two things to cast shadows

```bb
cube = CreateCube()
; a second copy of the texture: the first copy is scaled for the floor
cubeTexture = LoadTexture("../media/checker.png")
EntityTexture cube,cubeTexture

ball = CreateSphere(16)
EntityColor ball,230,200,40
PositionEntity ball,-2.5,-1.5,1
```

The cube floats well above the floor, so its shadow is a little away from it. It loads the texture a second time, because the first copy has been scaled for the floor. The ball is a sphere with 16 segments and a radius of 1, painted yellow with `EntityColor`. It is set down on the floor on the left: its middle is at y -1.5, one radius above the floor at y -2.5.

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

This is the loop from Tutorial 5. You do nothing more for the shadows: `RenderWorld` draws them. Watch the shadow of the cube change its shape as the cube turns.

## The whole program

```bb run
; Tutorial 6: shadows. Written for this project (MIT licence, like the rest of the repository).
; The same scene with a floor. One command makes the light cast shadows. Esc quits.

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Tutorial 6: shadows"

camera = CreateCamera()
PositionEntity camera,0,2,-7
RotateEntity camera,12,0,0
CameraClsColor camera,20,30,60

light = CreateLight()
RotateEntity light,50,60,0
LightShadows light,1
AmbientLight 60,60,60

ground = CreatePlane()
PositionEntity ground,0,-2.5,0
floorTexture = LoadTexture("../media/checker.png")
If floorTexture = 0 Then RuntimeError "The texture was not found: run this program from its own folder"
ScaleTexture floorTexture,8,8
EntityTexture ground,floorTexture

cube = CreateCube()
; a second copy of the texture: the first copy is scaled for the floor
cubeTexture = LoadTexture("../media/checker.png")
EntityTexture cube,cubeTexture

ball = CreateSphere(16)
EntityColor ball,230,200,40
PositionEntity ball,-2.5,-1.5,1

While Not KeyHit(1)
	TurnEntity cube,0.4,0.7,0
	UpdateWorld
	RenderWorld
	Text 10,10,"Esc: quit"
	Flip
Wend
End
```

The finished program is also in the examples pane: [06-shadows.bb](example:tutorials/06-shadows.bb).

## Try next

- Change the yaw of the light (the 60 in `RotateEntity light,50,60,0`) and see where the shadows go.
- Make the cube stop casting a shadow with `EntityCastShadows cube,0`.
- Make the shadows softer with `LightShadowSoftness`.
- Turn the light slowly, as `shadows.bb` does: [shadows.bb](example:shadows.bb) is a larger scene with more to try.
