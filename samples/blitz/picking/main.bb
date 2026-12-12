; picking - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: choosing 3D objects with the mouse. Each frame CameraPick looks along a line from the camera through the pixel
; under the pointer and says which entity is the first one on it (an entity must be given a pick mode with
; EntityPickMode first). The Picked commands tell where it hit, which way the surface faces, how far away and which
; triangle. A click or Space chooses the entity. A small turret on the left uses LinePick to see whether it has a clear
; line to the spot you point at, or whether something stands in the way.
; Keys: the mouse points; the left mouse button or Space chooses; C clears the choice; Esc quits. No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/picking/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt picking example"

Const KEY_ESC = 1, KEY_C = 46, KEY_SPACE = 57
Const COUNT = 6

AmbientLight 90, 90, 100
sun = CreateLight()
RotateEntity sun, 50, 25, 0

cam = CreateCamera()
PositionEntity cam, 0, 6.5, -6.5
RotateEntity cam, 32, 0, 0
CameraClsColor cam, 150, 180, 220

ground = CreatePlane()
EntityColor ground, 110, 150, 110
EntityPickMode ground, 2                     ; 2: tested by its triangles. A new entity starts with 0: it cannot be picked.
NameEntity ground, "the ground"

; Six things to point at, each with its own colour (kept so that we can put it back after we highlight it).
Dim things(COUNT - 1)
Dim red(COUNT - 1), green(COUNT - 1), blue(COUNT - 1)
For i = 0 To COUNT - 1
	Select i Mod 4
		Case 0 : e = CreateCube()
		Case 1 : e = CreateSphere(16)
		Case 2 : e = CreateCone(16)
		Case 3 : e = CreateCylinder(16)
	End Select
	PositionEntity e, -4.5 + i * 2.2, 1, 2 + (i Mod 2) * 3
	red(i) = 90 + i * 25 : green(i) = 200 - i * 25 : blue(i) = 120 + (i Mod 3) * 50
	EntityColor e, red(i), green(i), blue(i)
	EntityPickMode e, 2
	Select i Mod 4
		Case 0 : NameEntity e, "cube " + i
		Case 1 : NameEntity e, "sphere " + i
		Case 2 : NameEntity e, "cone " + i
		Case 3 : NameEntity e, "cylinder " + i
	End Select
	things(i) = e
Next

; A wall in front of the first two things, between them and the turret.
wall = CreateCube()
ScaleEntity wall, 0.3, 2, 1.6
PositionEntity wall, -6.2, 2, 3.5
EntityColor wall, 180, 90, 60
EntityPickMode wall, 2
NameEntity wall, "the wall"

; The turret: a cone on the left, 1.5 above the ground. It is not pickable itself.
turret = CreateCone(12)
ScaleEntity turret, 0.5, 0.7, 0.5
PositionEntity turret, -8.5, 0.7, 3.5
EntityColor turret, 60, 60, 80

; A marker for the exact spot that was hit.
spotMark = CreateSphere(8)
ScaleEntity spotMark, 0.15, 0.15, 0.15
EntityColor spotMark, 255, 40, 40
EntityFX spotMark, 1
HideEntity spotMark

chosen = 0                                   ; the entity that was chosen, or 0

While Not KeyHit(KEY_ESC)
	If KeyHit(KEY_C) Then chosen = 0
	mx = MouseX() : my = MouseY()

	; Put the colours back, then pick: which entity is under the pointer?
	For i = 0 To COUNT - 1
		EntityColor things(i), red(i), green(i), blue(i)
	Next
	hovered = CameraPick(cam, mx, my)

	; The result stays valid until the next pick: read everything about it now.
	If hovered <> 0
		px# = PickedX() : py# = PickedY() : pz# = PickedZ()
		nx# = PickedNX() : ny# = PickedNY() : nz# = PickedNZ()
		fraction# = PickedTime()             ; how far along the pick line, from 0 (the camera) to 1 (its far end)
		distance# = Sqr((px - EntityX(cam)) ^ 2 + (py - EntityY(cam)) ^ 2 + (pz - EntityZ(cam)) ^ 2)
		PositionEntity spotMark, px, py, pz
		ShowEntity spotMark
		For i = 0 To COUNT - 1
			If things(i) = hovered Then EntityColor hovered, 255, 255, 80     ; yellow under the pointer
		Next
		If MouseHit(1) Or KeyHit(KEY_SPACE) Then chosen = hovered
	Else
		HideEntity spotMark
		If MouseHit(1) Or KeyHit(KEY_SPACE) Then chosen = 0
	EndIf
	If chosen <> 0 And chosen <> ground And chosen <> wall And chosen <> hovered Then EntityColor chosen, 255, 140, 40

	; The turret's line to the spot: LinePick starts at a place and goes by a distance along each axis. It finds the first
	; thing on the way. If that is not the thing we point at, something blocks the view.
	lineText$ = "Point at something to see whether the turret can see it."
	If hovered <> 0
		blocker = LinePick(EntityX(turret), 1.5, EntityZ(turret), (px - EntityX(turret)) * 1.02, (py - 1.5) * 1.02, (pz - EntityZ(turret)) * 1.02)
		If blocker = hovered Or blocker = 0
			lineText = "The turret has a clear line to the spot."
		Else
			lineText = "Blocked: " + EntityName(blocker) + " is in the way."
		EndIf
	EndIf

	RenderWorld
	Color 255, 255, 255
	Text 20, 12, "Picking: what is under the mouse?"
	Text 20, 32, "Mouse: point   Left button or Space: choose   C: clear the choice   Esc: quit"
	; A cross where the pointer is, so you see what is pointed at.
	Color 255, 255, 255
	Line mx - 10, my, mx + 10, my
	Line mx, my - 10, mx, my + 10

	If hovered <> 0
		Color 255, 255, 120
		Text 20, 62, "Under the pointer: " + EntityName(hovered)
		Text 20, 82, "Hit at x " + Left(Str(px), 6) + "  y " + Left(Str(py), 6) + "  z " + Left(Str(pz), 6) + "   " + Int(distance) + " units from the camera (PickedTime " + Left(Str(fraction), 6) + ")"
		Text 20, 102, "The surface faces: " + Left(Str(nx), 5) + ", " + Left(Str(ny), 5) + ", " + Left(Str(nz), 5) + "   triangle " + PickedTriangle()
	Else
		Color 255, 255, 120
		Text 20, 62, "Under the pointer: nothing"
	EndIf
	Color 255, 180, 100
	If chosen <> 0 Then Text 20, 132, "Chosen: " + EntityName(chosen) Else Text 20, 132, "Chosen: nothing"
	Color 200, 255, 200
	Text 20, 152, lineText

	Flip
Wend
End
