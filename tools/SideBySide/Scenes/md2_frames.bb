; Side-by-side scene (Milestone 3): the Blitz form of the "md2-dragon-0", "md2-dragon-10.5" and "md2-dragon-40" baselines
; of Bolt's AnimationSmokeTests, in one picture. The dragon of samples/mak/dragon (dragon.md2 and dragon.bmp, copied
; next to this program), turned as that sample turns it, three times, left to right: frame 0 as loaded; halfway between
; frames 10 and 11 (a loop at speed 10.5, one update); frame 40 (speed 0: the first frame alone).
Graphics3D 320,240,0,2
SetBuffer BackBuffer()

cam=CreateCamera()
PositionEntity cam,0,25,-150

light=CreateLight()
TurnEntity light,30,20,0

skin=LoadTexture("dragon.bmp")
Dim d(2)
For i=0 To 2
	d(i)=LoadMD2("dragon.md2")
	EntityTexture d(i),skin
	PositionEntity d(i),-100+i*100,25,0
	TurnEntity d(i),0,150,0
Next

AnimateMD2 d(1),1,10.5,0,199
UpdateWorld 1
AnimateMD2 d(2),1,0,40,199

RenderWorld
End
