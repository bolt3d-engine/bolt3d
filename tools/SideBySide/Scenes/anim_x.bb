; Side-by-side scene (Milestone 3): an animated .x model at fixed frames. The robot of samples/mak/anim
; (makbot/mak_robotic.x and its textures, copied next to this program), loaded three times and set with SetAnimTime to
; frames 0, 10 and 25 of its sequence 0, left to right, lit as the sample lights it.
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

cam=CreateCamera()
PositionEntity cam,0,0,-45

lit=CreateLight()
RotateEntity lit,45,45,0

For i=0 To 2
	m=LoadAnimMesh("mak_robotic.x")
	PositionEntity m,-22+i*22,-15,0
	If i=1 Then SetAnimTime m,10
	If i=2 Then SetAnimTime m,25
Next

RenderWorld
End
