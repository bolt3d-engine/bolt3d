; autopilot.bb - plays a chamber through the same virtual input the player uses, from a script per chamber.
; It proves each chamber can be finished with the real physics (the "autotest" switch runs all three), and in debug
; mode F9 starts it for the current chamber.
;
; Commands (one per line; x y z in world units, s in seconds):
;   goto x z [tol]      walk to the point (turning toward it)
;   leap x z d          run toward the point and jump once it is closer than d
;   look x y z          turn the view to the point
;   grab / fire / jump  press E / the left button / Space once
;   pulse s             hold the right button for s, then let go
;   climb s / lower s   hold Space / Ctrl for s (on a rope)
;   walk s              hold W for s
;   wait s              do nothing for s
;   carry / nocarry / rope / norope / ground    checks: stop with a failure if not true

Function AutoStart(n)
	gAutoCount = 0
	Select n
		Case 1 : Restore auto1
		Case 2 : Restore auto2
		Case 3 : Restore auto3
	End Select
	Repeat
		Local l$
		Read l
		If l = "end" Then Exit
		gAutoLine(gAutoCount) = l
		gAutoCount = gAutoCount + 1
	Forever
	gAuto = 1 : gAutoStep = 0 : gAutoTimer = 0 : gAutoFail = ""
	DebugLog "autopilot: chamber " + n + ", " + gAutoCount + " steps"
End Function

Function AutoWord$(l$, i)
	; the i-th word (0 based)
	Local w = 0, p = 1
	l = Trim(l)
	While w < i
		p = Instr(l, " ", p)
		If p = 0 Then Return ""
		While Mid(l, p, 1) = " " : p = p + 1 : Wend
		w = w + 1
	Wend
	Local e = Instr(l, " ", p)
	If e = 0 Then Return Mid(l, p)
	Return Mid(l, p, e - p)
End Function

Function AutoNum#(l$, i, def# = 0)
	Local w$ = AutoWord(l, i)
	If w = "" Then Return def
	Return Float(w)
End Function

Function AutoNext()
	gAutoStep = gAutoStep + 1
	gAutoTimer = 0
	gAutoTX = 0
	If gAutoStep < gAutoCount Then DebugLog "autopilot: " + gAutoLine(gAutoStep)
End Function

Function AutoFail(why$)
	gAutoFail = "chamber " + gLevel + " step " + (gAutoStep + 1) + " '" + gAutoLine(gAutoStep) + "': " + why
	DebugLog "autopilot FAILED: " + gAutoFail
	DebugLog "  player " + EntityX(gPlayer) + " " + EntityY(gPlayer) + " " + EntityZ(gPlayer) + " yaw " + gYaw + " pitch " + gPitch + " ground " + gOnGround + " rope " + gRopeMode
	For p.Prop = Each Prop
		DebugLog "  prop " + p\kind + " at " + EntityX(p\ent) + " " + EntityY(p\ent) + " " + EntityZ(p\ent)
	Next
	RenderWorld
	SaveShot("fail_" + gLevel + "_" + (gAutoStep + 1))
	gAuto = 0
End Function

Function AngleDiff#(a#, b#)
	Local d# = a - b
	While d > 180 : d = d - 360 : Wend
	While d < -180 : d = d + 360 : Wend
	Return d
End Function

; Turns toward yaw/pitch at a limited rate; returns True when there.
Function AutoTurn(ty#, tp#)
	Local dy# = AngleDiff(ty, gYaw), dp# = tp - gPitch
	Local mx# = 9
	inLookDX = -Max(-mx, Min(mx, dy))
	inLookDY = Max(-mx, Min(mx, dp))
	Return Abs(dy) < 1 And Abs(dp) < 1
End Function

Function AutoInput(dt#)
	If gAutoStep >= gAutoCount Then Return
	Local l$ = gAutoLine(gAutoStep)
	Local cmd$ = Lower(AutoWord(l, 0))
	gAutoTimer = gAutoTimer + dt
	Local px# = EntityX(gPlayer), pz# = EntityZ(gPlayer)
	Local x#, z#, dx#, dz#, d#, ty#
	If gAutoTimer > 20 Then AutoFail("timed out") : Return
	Select cmd
		Case "goto", "leap"
			x = AutoNum(l, 1) : z = AutoNum(l, 2)
			dx = x - px : dz = z - pz : d = Sqr(dx * dx + dz * dz)
			ty = ATan2(-dx, dz)
			Local tol# = AutoNum(l, 3, 0.3)
			If cmd = "leap" Then tol = 0.5
			If cmd = "goto" And d < tol
				; stop
				AutoNext()
				Return
			EndIf
			If cmd = "leap" And gAutoTX = 1 And gOnGround And gAutoTimer > 0.3
				gAutoTX = 0
				AutoNext()
				Return
			EndIf
			Local tpitch# = 8
			If gCarry <> Null Then tpitch = -4
			AutoTurn(ty, tpitch)
			If Abs(AngleDiff(ty, gYaw)) < 25
				inMoveZ = 1
				If d < 1 And cmd = "goto" Then inMoveZ = Max(0.25, d)
			EndIf
			If cmd = "leap" And d < AutoNum(l, 3) And gOnGround And gAutoTX = 0
				inJump = 1 : inJumpHeld = 1
				gAutoTX = 1
			EndIf
			If cmd = "leap" And gAutoTX = 1 And gOnGround = 0 Then gAutoTimer = 0.31
		Case "look"
			x = AutoNum(l, 1) : Local y# = AutoNum(l, 2) : z = AutoNum(l, 3)
			dx = x - EntityX(gCam) : Local dy# = y - EntityY(gCam) : dz = z - EntityZ(gCam)
			ty = ATan2(-dx, dz)
			Local tp# = -ATan2(dy, Sqr(dx * dx + dz * dz))
			If AutoTurn(ty, tp) Then AutoNext()
		Case "grab"
			inGrab = 1 : AutoNext()
		Case "fire"
			inFire = 1 : AutoNext()
		Case "jump"
			inJump = 1 : inJumpHeld = 1 : AutoNext()
		Case "release"
			; lets go of the rope with a jump (R)
			If gRopeMode = 1 And gOnGround = 0 Then inJump = 1
			If gRopeMode = 2 Or gOnGround Then inFire = 1
			AutoNext()
		Case "pulse"
			If gAutoTimer < AutoNum(l, 1) Then inPulseHeld = 1 Else AutoNext()
		Case "climb"
			If gAutoTimer < AutoNum(l, 1) Then inClimbUp = 1 : inJumpHeld = 1 Else AutoNext()
		Case "lower"
			If gAutoTimer < AutoNum(l, 1) Then inClimbDown = 1 Else AutoNext()
		Case "walk"
			If gAutoTimer < AutoNum(l, 1) Then inMoveZ = 1 Else AutoNext()
		Case "swing"
			; hold W through the swing; at its top (moving forward no more) let go with a jump
			inMoveZ = 1
			; 1: off the ground, 2: rising on the far side, 3: at the top
			If gOnGround = 0 And gAutoTX = 0 Then gAutoTX = 1
			If gAutoTX = 1 And EntityVelocityY(gPlayer) > 1 Then gAutoTX = 2
			If gAutoTX = 2 And EntityVelocityY(gPlayer) < 0.4 Then gAutoTX = 3
			If gAutoTX = 3
				DebugLog "  swing top at " + EntityX(gPlayer) + " " + EntityY(gPlayer) + " " + EntityZ(gPlayer) + " v " + EntityVelocityZ(gPlayer) + " rope " + gRopeLen
				If gRopeMode = 1 Then inJump = 1
				AutoNext()
			ElseIf gAutoTimer > AutoNum(l, 1)
				AutoFail("the swing never topped out")
			EndIf
		Case "settle"
			; hang until the swing has died down (at most s seconds)
			If Sqr(EntityVelocityX(gPlayer) ^ 2 + EntityVelocityZ(gPlayer) ^ 2) < 0.6 Or gAutoTimer > AutoNum(l, 1) Then AutoNext()
		Case "wait"
			If gAutoTimer >= AutoNum(l, 1) Then AutoNext()
		Case "carry"
			If gCarry = Null Then AutoFail("not carrying") Else AutoNext()
		Case "nocarry"
			If gCarry <> Null Then AutoFail("still carrying") Else AutoNext()
		Case "rope"
			If gRopeMode = 0 Then AutoFail("no rope") Else AutoNext()
		Case "norope"
			If gRopeMode <> 0 Then AutoFail("still on the rope") Else AutoNext()
		Case "ground"
			If gAutoTimer > 3 Then AutoFail("not on the ground")
			If gOnGround Then AutoNext()
		Case "above"
			; checks the player's feet are above y (waits up to 3 s)
			If EntityY(gPlayer) - P_HALF > AutoNum(l, 1) - 0.1 And gOnGround
				AutoNext()
			ElseIf gAutoTimer > 3
				AutoFail("too low: " + (EntityY(gPlayer) - P_HALF))
			EndIf
		Case "shot"
			gPendingShot = AutoWord(l, 1)
			AutoNext()
		Default
			AutoFail("unknown command")
	End Select
End Function

.auto1
Data "wait 0.5"
Data "goto -3 1.6", "look -3 0.6 3", "grab", "carry"
Data "goto 0 4.8", "leap 0 8.3 3.3", "goto 0 9.6 0.25", "look 0 1.3 11.6", "wait 0.6", "grab", "nocarry", "wait 0.6"
Data "goto 1.8 7.4", "look 3 0.6 8.3", "grab", "carry"
Data "goto 0 7.8", "goto 0 9.2 0.2", "look 0 2.4 11.5", "wait 0.6", "grab", "nocarry", "wait 0.8"
Data "goto -2.5 7.6", "look -2.5 0.6 9.5", "grab", "carry"
Data "goto 0 8.0 0.2", "look 0 0.8 10.4", "wait 0.6", "grab", "nocarry", "wait 0.8", "shot 10_stairs"
Data "look 0 1.5 12", "goto 0 9.4 0.2", "leap 0 10.5 1.4", "above 0.9", "leap 0 11.5 1.2", "above 1.9", "leap 0 13.5 2.1", "above 2.4"
Data "goto 3.5 13.8", "look 3.5 3 15", "grab", "carry", "goto 0 15.8 0.25", "look 0 2.9 18", "wait 0.6", "grab", "nocarry", "wait 0.3", "wait 1.2"
Data "goto 2 16.5", "goto 1.6 20.5", "goto 0 22", "goto 0 25", "look 0 4.5 29", "shot 11_glass", "pulse 1.0", "wait 1.2", "shot 12_broken"
Data "goto 0 30.3 0.2", "leap 0 34.5 3.75", "above 2.4", "goto 0 34.0 0.2", "leap 0 39.5 4.3", "above 2.4", "goto 0 41.5"
Data "wait 3", "end"

.auto2
Data "wait 0.5", "goto 0 8", "look 0 11 11.2", "fire", "rope", "climb 3.2", "settle 5", "release", "ground", "above 5.9", "shot 13_ledge"
Data "goto 0 13.6 0.2", "look 0 10.6 17", "fire", "rope", "swing 3 0", "ground", "above 5.5"
Data "goto 0 21.6 0.2", "look 0 10.6 25", "fire", "rope", "swing 3 0", "ground", "above 5.9", "shot 14_across"
Data "goto 0.5 30", "look -4 9.95 34.5", "fire", "rope", "wait 2.0", "carry"
Data "goto 0 40", "look 0 6.6 42", "grab", "nocarry", "wait 0.8"
Data "goto 0 40", "leap 0 41.4 1.0", "above 6.9", "leap 0 44 2.6", "above 7.9", "goto 0 45.5"
Data "wait 3", "end"

.auto3
Data "wait 0.5", "goto -1.5 4", "look -5.3 6.3 8.2", "fire", "rope", "wait 2.0", "carry"
Data "goto -3 9.4 0.25", "look -3 0.6 11.5", "grab", "nocarry", "wait 0.5"
Data "goto 3 3.6", "look 3 1.5 12", "goto 3 10.4 0.15", "wait 1.5", "shot 15_buttons"
Data "goto 3 3.4", "goto 0 3.4", "goto 0 14", "goto 0 19.2 0.2", "look 0 2 26.8", "pulse 1.0", "wait 1.0"
Data "look 0 4.6 23", "fire", "rope", "swing 3 0", "ground", "shot 16_landed"
Data "goto 0 31", "look 0 2 35", "pulse 1.0", "wait 1.5", "goto 0 38.5", "goto 0 41.5 0.6", "look 0 12 47.2", "fire", "rope", "climb 3.6", "settle 5", "release", "ground", "above 4.9"
Data "goto 0 49.5", "wait 3", "end"
