; entities - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: parents and children. A small solar system is built from pivots: an entity that has a parent is placed and turned
; in the parent's own space, so turning one pivot carries everything under it. The orbit pivots are turned directly, not as children of the sun; each
; planet sits in a pivot of its own; the moon's pivot is under the Earth's pivot, so the moon goes round the Earth while the
; Earth goes round the sun. EntityParent with its global option moves the moon to a different parent without it jumping.
; Labels are put on the screen with CameraProject and the name of each entity (NameEntity, EntityName).
; Keys: Space stops and starts the turning; Up and Down change the speed; M changes the moon's parent (the Earth's pivot
; or the sun's orbit pivot); Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/entities/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt entities example"

Const KEY_ESC = 1, KEY_M = 50, KEY_SPACE = 57, KEY_UP = 200, KEY_DOWN = 208

AmbientLight 40, 40, 55
cam = CreateCamera()
CameraClsColor cam, 0, 0, 20
PositionEntity cam, 0, 13, -17
RotateEntity cam, 40, 0, 0

; The sun is a bright sphere with a point light at its centre. The light is made as the sun's child (the second
; parameter), so it goes wherever the sun goes.
sun = CreateSphere(24)
ScaleEntity sun, 2.2, 2.2, 2.2
EntityColor sun, 255, 200, 60
EntityFX sun, 1                             ; full bright: the sun does not need to be lit
NameEntity sun, "Sun"
lamp = CreateLight(2, sun)
LightRange lamp, 5                          ; a point light fades with distance; this one reaches the planets gently

; Earth: a pivot turns once round the sun; Earth's own pivot sits 8 units out on it; the sphere is under that pivot.
earthOrbit = CreatePivot()
earthSpot = CreatePivot(earthOrbit)
PositionEntity earthSpot, 8, 0, 0           ; 8 units from the parent's centre, in the parent's own space
earth = CreateSphere(16, earthSpot)
ScaleEntity earth, 0.9, 0.9, 0.9
EntityColor earth, 60, 120, 230
NameEntity earth, "Earth"

; The moon: its own pivot is under the Earth's pivot (not under the sphere, so the moon does not shrink with it).
moonOrbit = CreatePivot(earthSpot)
moon = CreateSphere(12, moonOrbit)
PositionEntity moon, 2, 0, 0
ScaleEntity moon, 0.3, 0.3, 0.3
EntityColor moon, 200, 200, 200
NameEntity moon, "Moon"

; Mars: further out, slower, with a tilted ring that is a flat cylinder under the planet.
marsOrbit = CreatePivot()
marsSpot = CreatePivot(marsOrbit)
PositionEntity marsSpot, 13, 0, 0
RotateEntity marsOrbit, 0, 120, 0           ; start a third of the way round
mars = CreateSphere(16, marsSpot)
EntityColor mars, 220, 90, 50
NameEntity mars, "Mars"
ring = CreateCylinder(24, 1, mars)
ScaleEntity ring, 2.2, 0.03, 2.2
RotateEntity ring, 20, 0, 0
EntityColor ring, 230, 200, 160
NameEntity ring, "Ring"

moonParent = moonOrbit
running = True
speed# = 1.0
lastTime = MilliSecs()

; Writes a name beside an entity on the screen: where is it in the world, then where does the camera show it.
Function Label(camera, entity)
	CameraProject camera, EntityX(entity, True), EntityY(entity, True), EntityZ(entity, True)
	If ProjectedZ() > 0
		Color 255, 255, 255
		Text ProjectedX() + 12, ProjectedY() - 6, EntityName(entity)
	EndIf
End Function

While Not KeyHit(KEY_ESC)
	; Time passed since the last frame, in seconds, so that the speed is the same on any computer.
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0
	lastTime = now

	If KeyHit(KEY_SPACE) Then running = Not running
	If KeyHit(KEY_UP) Then speed = speed * 1.5
	If KeyHit(KEY_DOWN) Then speed = speed / 1.5
	If KeyHit(KEY_M)
		; The last parameter 1 means: keep the moon where it is in the world; its numbers change to fit the new parent.
		If moonParent = moonOrbit Then moonParent = earthOrbit Else moonParent = moonOrbit
		EntityParent moon, moonParent, 1
	EndIf

	If running
		; Turning a parent turns everything under it. Each line turns one pivot or sphere about its own y axis.
		TurnEntity earthOrbit, 0, 20 * speed * dt, 0
		TurnEntity marsOrbit, 0, 10 * speed * dt, 0
		TurnEntity moonOrbit, 0, 120 * speed * dt, 0
		TurnEntity earth, 0, 200 * speed * dt, 0
		TurnEntity sun, 0, 10 * speed * dt, 0
	EndIf

	RenderWorld

	Color 255, 255, 255
	Text 20, 12, "Parents and children: a solar system of pivots"
	Text 20, 32, "Space: stop / go   Up, Down: speed (" + Left(Str(speed), 4) + ")   M: change the moon's parent   Esc: quit"
	If moonParent = moonOrbit
		Text 20, 52, "The moon's parent is a pivot under the Earth's pivot, so it circles the Earth."
	Else
		Text 20, 52, "The moon's parent is the sun's pivot for the Earth's orbit: it keeps its place beside the Earth but no longer circles it."
	EndIf
	Text 20, 72, "The moon is " + Int(EntityDistance(moon, earth)) + " units from the Earth. Its own x, in its parent's space, is " + Left(Str(EntityX(moon)), 5) + "."
	Label cam, sun
	Label cam, earth
	Label cam, moon
	Label cam, mars

	Flip
Wend
End
