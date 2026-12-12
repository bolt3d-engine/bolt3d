; collisions - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: walking in a room without going through the walls. The player has a collision type (EntityType) and a size
; (EntityRadius); the walls and the pillars have another type; Collisions says what the player does when it meets them.
; With the response 2 it slides along a wall, with 1 it stops dead (try both with the R key). After each UpdateWorld,
; CountCollisions, CollisionEntity, CollisionX, CollisionY, CollisionZ and CollisionNX, CollisionNZ say what was hit,
; where and which way the wall faces; a red ball marks the spot.
; Keys: Up and Down walk; Left and Right turn; R changes stop / slide; Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/collisions/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt collisions example"

Const KEY_ESC = 1, KEY_R = 19
Const KEY_UP = 200, KEY_LEFT = 203, KEY_RIGHT = 205, KEY_DOWN = 208
Const TYPE_PLAYER = 1, TYPE_WALL = 2

AmbientLight 80, 80, 90
sun = CreateLight()
RotateEntity sun, 55, 20, 0

; The ground has no collision type: the player stays at one height and never meets it.
ground = CreatePlane()
EntityColor ground, 90, 110, 90

; Makes a box of a given size in a given place, a wall for the collisions, and gives it a name.
Function Wall(label$, x#, z#, w#, d#, yaw#)
	b = CreateCube()
	ScaleEntity b, w / 2, 1.5, d / 2              ; a cube is 2 across at scale 1
	PositionEntity b, x, 1.5, z
	RotateEntity b, 0, yaw, 0
	EntityColor b, 200, 180, 150
	EntityType b, TYPE_WALL
	NameEntity b, label
	Return b
End Function

; The room, 20 across, and a few things inside it.
Wall "north wall", 0, 10.5, 22, 1, 0
Wall "south wall", 0, -10.5, 22, 1, 0
Wall "east wall", 10.5, 0, 1, 20, 0
Wall "west wall", -10.5, 0, 1, 20, 0
Wall "pillar", -4, 4, 2, 2, 0
Wall "pillar", 4, -4, 2, 2, 0
Wall "long wall", 3, 4, 8, 0.6, 30                  ; a wall at an angle, to slide along
Wall "pillar", -5, -5, 1.5, 1.5, 45

; The player is a pivot (which turns and moves) with a ball and a nose for its looks. The chase camera is its child,
; so it always looks over the player's shoulder.
player = CreatePivot()
PositionEntity player, 0, 0.5, 0
EntityType player, TYPE_PLAYER
EntityRadius player, 0.5
body = CreateSphere(16, player)
ScaleEntity body, 0.5, 0.5, 0.5
EntityColor body, 60, 120, 230
nose = CreateCube(player)
ScaleEntity nose, 0.12, 0.12, 0.25
PositionEntity nose, 0, 0, 0.55
EntityColor nose, 255, 255, 255
cam = CreateCamera(player)
PositionEntity cam, 0, 8, -9
RotateEntity cam, 40, 0, 0
CameraClsColor cam, 140, 170, 210

; A marker that shows the place of the last hit.
mark = CreateSphere(8)
ScaleEntity mark, 0.2, 0.2, 0.2
EntityColor mark, 255, 40, 40
EntityFX mark, 1
HideEntity mark

response = 2
Collisions TYPE_PLAYER, TYPE_WALL, 2, response     ; method 2: the walls' triangles; the response: 2 slide, 1 stop
hits = 0 : touching = False
lastTime = MilliSecs()

While Not KeyHit(KEY_ESC)
	now = MilliSecs()
	dt# = (now - lastTime) / 1000.0
	lastTime = now

	If KeyHit(KEY_R)
		; A rule that exists is not changed by a second Collisions, so clear the rules and make the other one.
		If response = 2 Then response = 1 Else response = 2
		ClearCollisions
		Collisions TYPE_PLAYER, TYPE_WALL, 2, response
	EndIf
	If KeyDown(KEY_LEFT) Then TurnEntity player, 0, -120 * dt, 0
	If KeyDown(KEY_RIGHT) Then TurnEntity player, 0, 120 * dt, 0
	If KeyDown(KEY_UP) Then MoveEntity player, 0, 0, 6 * dt
	If KeyDown(KEY_DOWN) Then MoveEntity player, 0, 0, -4 * dt

	UpdateWorld                                     ; the collisions are worked out here

	; What did the player touch? Record 1 is the first thing it hit in this update.
	n = CountCollisions(player)
	If n > 0
		hit = CollisionEntity(player, 1)
		hitName$ = EntityName(hit)
		PositionEntity mark, CollisionX(player, 1), CollisionY(player, 1), CollisionZ(player, 1)
		ShowEntity mark
		nx# = CollisionNX(player, 1) : nz# = CollisionNZ(player, 1)
		If Not touching Then hits = hits + 1
		touching = True
	Else
		HideEntity mark
		touching = False
	EndIf

	RenderWorld
	Color 255, 255, 255
	Text 20, 12, "Walking in a room: collisions"
	Text 20, 32, "Up, Down: walk   Left, Right: turn   R: stop / slide   Esc: quit"
	If response = 2 Then Text 20, 52, "Response 2: the player slides along what it hits." Else Text 20, 52, "Response 1: the player stops where it hits."
	Text 20, 72, "Walls touched since the start: " + hits
	If n > 0
		Color 255, 200, 100
		Text 20, 92, "Touching now: " + hitName + "  (" + n + " collision records)"
		Text 20, 112, "The wall faces: " + Left(Str(nx), 5) + ", " + Left(Str(nz), 5) + "  (x, z; a length of 1 in all)"
	Else
		Text 20, 92, "Touching nothing."
	EndIf
	Flip
Wend
End
