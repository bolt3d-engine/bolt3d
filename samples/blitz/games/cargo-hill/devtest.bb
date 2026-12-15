; devtest.bb - a harness for tuning levels and the cart: plays one level with the bot and traces it to stderr.
; Words after --: level frames shotEvery upgrade (0-3); the pictures go to shots/. Level 50: the upgrade bench; 51:
; the springs at rest.
Include "src/globals.bb"
Include "src/audio.bb"
Include "src/gfx.bb"
Include "src/cart.bb"
Include "src/world.bb"
Include "src/play.bb"
Include "src/levels.bb"
Graphics GW, GH, 0, 2
SetBuffer BackBuffer()
FontMed = LoadFont("Helvetica", 22, True) : FontTiny = LoadFont("Helvetica", 13, False)
MakeImages()
AutoTest = True
lv = Int(Word(CommandLine(),1)) : If lv = 0 Then lv = 1
If lv = 50 Then UpgradeBench() : End
If lv = 51
	SpringBase = Float(Word(CommandLine(),2))
	For up = 0 To 3
		UpSprings = up : StartLevel(1)
		For f = 1 To 120 : PlayStep(False) : Next
		Print "springs " + up + ": rear arm " + (BodyAngle(CartArmR) - BodyAngle(CartFloor) - ATan2(WHEEL_Y - PIVOT_Y, -(WHEEL_X - PIVOT_X))) + " front arm " + (BodyAngle(CartArmF) - BodyAngle(CartFloor) - ATan2(WHEEL_Y - PIVOT_Y, WHEEL_X - PIVOT_X)) + " floor y above ground " + (GroundYAt(BodyX(CartFloor)) - BodyY(CartFloor))
		EndLevel()
	Next
	End
EndIf
frames = Int(Word(CommandLine(),2)) : If frames = 0 Then frames = 3000
every = Int(Word(CommandLine(),3)) : If every = 0 Then every = 600
up = Int(Word(CommandLine(),4)) : UpWheels = up : UpSprings = up : UpEngine = up
StartLevel(lv)
For f = 1 To 60 : PlayStep(False) : Next
UpdateCamera(True)
For f = 1 To frames
	PlayStep(True)
	UpdateCamera(False)
	If f Mod 10 = 0 Then DebugLog "f" + f + " x=" + Int(BodyX(CartFloor)) + " y=" + Int(BodyY(CartFloor)) + " v=" + Int(CartSpeed()) + " a=" + Int(BodyAngle(CartFloor)) + " air=" + CartAirFrames + " kept=" + CargoKept + " glassdv=" + Int(MaxGlassDv)
	If f Mod every = 0
		DrawLevel(f) : DrawHud()
		If FileType("shots") <> 2 Then CreateDir "shots"
		SaveBuffer BackBuffer(), "shots/dev-l" + lv + "_" + f + ".bmp"
	EndIf
	If PlayResult <> 0 Then Exit
Next
Print "level " + lv + " result " + PlayResult + " " + FailReason + " frames " + LevelFrames + " kept " + CargoKept + "/" + CargoTotal + " x " + Int(BodyX(CartFloor)) + " finish " + Int(LvlFinishX) + " coins " + CoinsGot + " maxglassdv " + Int(MaxGlassDv) + " medal " + MedalFor(LevelFrames / 60.0, CargoKept, CargoTotal)
End
Function Word$(s$, n)
	s = Trim(s) + " "
	For i = 1 To n - 1
		p = Instr(s, " ") : If p = 0 Then Return ""
		s = Trim(Mid(s, p + 1)) + " "
	Next
	p = Instr(s, " ")
	Return Trim(Left(s, p - 1))
End Function
