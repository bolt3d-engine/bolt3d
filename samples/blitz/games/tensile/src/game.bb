; game.bb - playing a chamber: input, the frame, the HUD, pause, death, and the chamber's end.

Global gHintQuad, gTargetKind
Const RESULT_MENU = 0, RESULT_DONE = 1, RESULT_RESTART = 2

Function ReadPlayerInput()
	inMoveX = KeyDown(K_D) - KeyDown(K_A) + KeyDown(K_RIGHT) - KeyDown(K_LEFT)
	inMoveZ = KeyDown(K_W) - KeyDown(K_S) + KeyDown(K_UP) - KeyDown(K_DOWN)
	If inMoveX > 1 Then inMoveX = 1
	If inMoveX < -1 Then inMoveX = -1
	If inMoveZ > 1 Then inMoveZ = 1
	If inMoveZ < -1 Then inMoveZ = -1
	inJumpHeld = KeyDown(K_SPACE)
	inJump = KeyHit(K_SPACE)
	inFire = MouseHit(1)
	inPulseHeld = MouseDown(2)
	inGrab = KeyHit(K_E)
	inClimbUp = KeyDown(K_SPACE) Or KeyDown(K_Q) Or (MouseZSpeed() > 0)
	inClimbDown = KeyDown(K_LCTRL) Or KeyDown(K_C)
	; on a rope Space climbs; it only jumps (lets go) when tapped
	If gRopeMode = 1 And gOnGround = 0 Then inJump = 0
	If gRopeMode = 1 And KeyHit(K_R) Then inJump = 1
	Local mx = MouseXSpeed(), my = MouseYSpeed()
	MoveMouse gW / 2, gH / 2
	inLookDX = mx * gSens * 0.3
	inLookDY = my * gSens * 0.3
	If gInvertY Then inLookDY = -inLookDY
End Function

Function ClearInput()
	inMoveX = 0 : inMoveZ = 0 : inJump = 0 : inJumpHeld = 0 : inFire = 0 : inPulseHeld = 0 : inGrab = 0
	inClimbUp = 0 : inClimbDown = 0 : inLookDX = 0 : inLookDY = 0
End Function

; Builds chamber n and plays it. Returns RESULT_MENU, RESULT_DONE or RESULT_RESTART.
Function RunLevel(n)
	Local t0 = MilliSecs()
	LoadingScreen(n, 0.05)
	ClearLevel()
	gMenuScene = 0
	HideEntity gPanelQuad : HideEntity gDimQuad
	gLevel = n
	gLevelRoot = CreatePivot()
	gExitDoor = 0
	BuildLevel(n)
	LoadingScreen(n, 0.5)
	MakePlayer(gSpawnX, gSpawnY, gSpawnZ, gSpawnYaw)
	For k = 1 To 20 : UpdateWorld : Next
	Local minWait = 1400 : If gQuick Or gAutoTest Then minWait = 300
	While MilliSecs() - t0 < minWait
		LoadingScreen(n, 0.5 + 0.5 * (MilliSecs() - t0) / Float(minWait))
	Wend
	LoadingScreen(n, 1)
	Music("nebula/chamber.ogg")
	Hum(True)
	HidePointer
	MoveMouse gW / 2, gH / 2
	FlushKeys : FlushMouse : MouseXSpeed() : MouseYSpeed()
	gLevelTime = 0 : gLevelDone = 0 : gDeaths = 0 : gShownPlainHint = 0
	gHintText = "" : gHintTimer = 0
	gNoClip = 0
	If gAutoTest Then AutoStart(n)
	Local fadeIn# = 1, intro# = 0
	Local doneT# = 0
	Local deathT# = 0
	Local dt# = 1.0 / 60
	Repeat
		; --- input ---
		If gAuto
			ClearInput()
			AutoInput(dt)
			If KeyHit(K_ESC) Then gAuto = 0
		ElseIf doneT > 0 Or deathT > 0
			ClearInput()
		Else
			ReadPlayerInput()
		EndIf
		If KeyHit(K_ESC) And doneT = 0 And gAutoTest = 0
			Local r = PauseMenu()
			If r <> -1 Then Hum(False) : Return r
		EndIf
		If gDebug Then DebugKeys()
		If gAutoTest And gShots And n = 2 And gLevelTime > 4 And gLevelTime < 4.02 Then PauseMenu()

		; --- simulate ---
		PlayerControl(dt)
		UpdateButtons(dt)
		UpdateWorld
		PlayerAfterPhysics(dt)
		UpdateProps(dt)
		UpdateShards(dt)
		UpdateZones(dt)
		If doneT = 0 Then gLevelTime = gLevelTime + dt

		; --- falling into a pit ---
		If EntityY(gPlayer) < KILL_Y And deathT = 0 Then deathT = 0.001 : PlaySfx(sLand, 1)
		If deathT > 0
			deathT = deathT + dt
			If deathT > 0.45
				RespawnPlayer()
				deathT = 0 : fadeIn = 1
			EndIf
		EndIf

		; --- the exit ---
		If doneT = 0
			Local ex# = EntityX(gPlayer) - gExitX, ez# = EntityZ(gPlayer) - gExitZ, ey# = EntityY(gPlayer) - P_HALF - gExitY
			If ex * ex + ez * ez < gExitR * gExitR And Abs(ey) < 0.6
				doneT = 0.001
				ReleaseRope()
				If gCarry <> Null Then DropProp()
				PlaySfx(sComplete, 1)
			EndIf
		Else
			doneT = doneT + dt
			; lift the player gently in the light
			EntityVelocity gPlayer, EntityVelocityX(gPlayer) * 0.8, 1.2, EntityVelocityZ(gPlayer) * 0.8
		EndIf

		; --- draw ---
		fadeIn = Max(0, fadeIn - dt * 2.5)
		Local fade# = fadeIn
		If deathT > 0 Then fade = Min(1, deathT / 0.4)
		If doneT > 0 Then fade = Min(1, Max(0, (doneT - 0.4) / 0.8))
		UpdateHudFlash(dt)
		RenderWorld
		SetFade(fade)
		gShadow = 1
		DrawHud(dt)
		intro = intro + dt
		If intro < 5 Then DrawLevelTitle(intro)
		gShadow = 0
		If gShots Then LevelShots(n)
		If gPendingShot <> ""
			If gShots Then SaveShot(gPendingShot)
			gPendingShot = ""
		EndIf
		UpdateMusic(dt)
		Flip

		If gAutoFail <> "" Then Exit
		If doneT > 1.3 Then Exit
	Forever

	Hum(False)
	If gAutoFail <> "" Then Return RESULT_MENU
	; record progress
	Local best = 0
	If gBest(n) = 0 Or gLevelTime < gBest(n) Then gBest(n) = gLevelTime : best = 1
	If n < LEVEL_COUNT And gUnlocked < n + 1 Then gUnlocked = n + 1
	If n = LEVEL_COUNT Then gCompleted = 1
	SaveSettings()
	Return CompleteScreen(n, best)
End Function

Function RespawnPlayer()
	DebugLog "respawn at " + gSpawnX + " " + gSpawnY + " " + gSpawnZ + " (fell at " + EntityX(gPlayer) + " " + EntityZ(gPlayer) + ")"
	ReleaseRope()
	If gCarry <> Null Then DropProp()
	PositionEntity gPlayer, gSpawnX, gSpawnY + P_HALF + 0.05, gSpawnZ
	EntityVelocity gPlayer, 0, 0, 0
	gYaw = gSpawnYaw : gPitch = 0
	gDeaths = gDeaths + 1
	If gAuto Then AutoFail("fell into a pit")
	PlaceCamera()
End Function

Function DebugKeys()
	If KeyHit(K_F4) Then gNoClip = 1 - gNoClip
	If KeyHit(K_F9) Then AutoStart(gLevel)
	If KeyHit(K_F12) Then SaveShot("debug_" + MilliSecs())
	If KeyHit(K_F5)
		; skip: stand on the exit
		PositionEntity gPlayer, gExitX, gExitY + P_HALF + 0.1, gExitZ
		EntityVelocity gPlayer, 0, 0, 0
	EndIf
End Function

; ---- HUD ----

Function UpdateHudFlash(dt#)
	If gPulseFlash > 0
		gPulseFlash = Max(0, gPulseFlash - dt * 2)
		ShowEntity gDimQuad
		EntityColor gDimQuad, ACC_R, ACC_G, ACC_B
		EntityBlend gDimQuad, 3
		EntityAlpha gDimQuad, gPulseFlash * 0.35
	Else
		HideEntity gDimQuad
		EntityColor gDimQuad, 6, 8, 12
		EntityBlend gDimQuad, 1
	EndIf
End Function

Function DrawHud(dt#)
	Local cx = gW / 2, cy = gH / 2
	; what the view points at
	gTargetKind = 0
	CamForward()
	Local e = LinePick(EntityX(gCam), EntityY(gCam), EntityZ(gCam), TFormedX() * ROPE_MAX, TFormedY() * ROPE_MAX, TFormedZ() * ROPE_MAX)
	If e <> 0
		Select EntityName(e)
			Case "anchor" : gTargetKind = 1
			Case "prop"
				gTargetKind = 2
				Local dx# = PickedX() - EntityX(gCam), dy# = PickedY() - EntityY(gCam), dz# = PickedZ() - EntityZ(gCam)
				If dx * dx + dy * dy + dz * dz < GRAB_RANGE * GRAB_RANGE Then gTargetKind = 3
			Case "glass" : gTargetKind = 4
		End Select
	EndIf
	; crosshair
	Local r = 235, g = 238, b = 242, sz = S(7)
	If gTargetKind > 0 And gTargetKind < 4 Then r = ACC_R : g = ACC_G : b = ACC_B
	Col(r, g, b)
	Rect cx - 1, cy - sz - S(3), 2, sz, 1 : Rect cx - 1, cy + S(3), 2, sz, 1
	Rect cx - sz - S(3), cy - 1, sz, 2, 1 : Rect cx + S(3), cy - 1, sz, 2, 1
	If gTargetKind = 1 Then Oval cx - S(14), cy - S(14), S(28), S(28), 0
	If gRopeMode <> 0 Then Col(ACC_R, ACC_G, ACC_B) : Oval cx - S(4), cy - S(4), S(8), S(8), 1
	SetFont fTiny
	Col(220, 224, 230)
	If gCarry <> Null
		TextC(cx, cy + S(26), "E  drop     LMB  throw", fTiny)
	ElseIf gTargetKind = 3
		TextC(cx, cy + S(26), "E  carry     LMB  tether", fTiny)
	ElseIf gTargetKind = 1 And gRopeMode = 0
		TextC(cx, cy + S(26), "LMB  tether", fTiny)
	ElseIf gRopeMode = 1
		TextC(cx, cy + S(26), "Space  climb     Ctrl  lower     R  let go and jump     LMB  release", fTiny)
	EndIf
	; pulse charge
	If gCharge > 0
		Local w = S(90)
		Bar(cx - w / 2, cy + S(48), w, S(4), gCharge)
		If gCharge >= 0.55
			Col(ACC_R, ACC_G, ACC_B)
		Else
			Col(160, 164, 172)
		EndIf
		TextC(cx, cy + S(56), "PULSE", fTiny)
	EndIf
	; timer
	Col(200, 204, 212)
	TextR(gW - S(24), S(20), FormatTime(gLevelTime), fSmall)
	; hint
	If gHintTimer > 0 And gHintText <> ""
		If gHintQuad = 0 Then gHintQuad = MakeQuad(gHudPivot, 10, 12, 18, 0.7, -50)
		SetFont fMed
		Local tw = StringWidth(gHintText) + S(48)
		ShowEntity gHintQuad
		EntityAlpha gHintQuad, Min(0.7, gHintTimer)
		HudRect(gHintQuad, cx - tw / 2, gH - S(118), tw, S(46))
		Local keep# = gBright
		gBright = gBright * Min(1, gHintTimer)
		Col(245, 245, 245)
		TextC(cx, gH - S(108), gHintText, fMed)
		gBright = keep
	ElseIf gHintQuad <> 0
		HideEntity gHintQuad
	EndIf
	If gAuto
		Col(ACC_R, ACC_G, ACC_B)
		TextL(S(20), gH - S(30), "AUTOPILOT  " + gAutoStep + "/" + gAutoCount + "  " + gAutoLine(Min(gAutoStep, gAutoCount - 1)), fTiny)
	EndIf
	If gNoClip Then Col(255, 80, 80) : TextL(S(20), gH - S(50), "NOCLIP", fTiny)
End Function

Function DrawLevelTitle(t#)
	Local a# = 1
	If t < 0.6 Then a = t / 0.6
	If t > 4 Then a = 5 - t
	Local keep# = gBright
	gBright = gBright * a
	Col(150, 154, 162)
	TextL(S(40), S(30), "CHAMBER  0" + gLevel, fSmall)
	Col(250, 250, 250)
	TextL(S(40), S(52), gLevelName, fBig)
	Col(ACC_R, ACC_G, ACC_B)
	Rect S(40), S(98), S(40), S(3), 1
	gBright = keep
End Function

; ---- Pause ----

Function PauseMenu()
	ShowPointer
	If gHintQuad Then HideEntity gHintQuad
	ChannelVolume chMusic, gMusicLevel * 0.3
	gMenuSel = 0
	MenuReset(4)
	Local result = -1
	Repeat
		MenuInputBegin()
		RenderWorld
		ShowEntity gDimQuad : EntityColor gDimQuad, 6, 8, 12 : EntityBlend gDimQuad, 1 : EntityAlpha gDimQuad, 0.55
		ShowEntity gPanelQuad : HudRect(gPanelQuad, 0, 0, S(430), gH)
		SetFade(0)
		DrawMenuHeader("Paused  -  Chamber 0" + gLevel + "  " + gLevelName)
		Local x = S(60), y = S(230), st = S(54)
		MenuItem(0, x, y, "Resume", fBig)
		MenuItem(1, x, y + st, "Restart chamber", fBig)
		MenuItem(2, x, y + st * 2, "Settings", fBig)
		MenuItem(3, x, y + st * 3, "Quit to menu", fBig)
		Col(130, 134, 142)
		TextL(x, gH - S(140), "WASD move    Space jump / climb    Mouse look", fTiny)
		TextL(x, gH - S(118), "LMB tether / throw    RMB hold: pulse    E carry", fTiny)
		TextL(x, gH - S(96), "R let go of the rope with a jump    Ctrl lower", fTiny)
		Flip
		If gAutoTest
			gPageTime = gPageTime + 1.0 / 60
			If gPageTime > 0.8 Then SaveShot("30_pause") : gPageTime = 0 : Exit
		EndIf
		If KeyHit(K_ESC) Or MouseHit(2) Then result = -1 : Exit
		Select gMenuActivated
			Case 0 : result = -1 : Exit
			Case 1 : result = RESULT_RESTART : Exit
			Case 2
				HideEntity gDimQuad
				SettingsPage(True)
				MenuReset(4)
			Case 3 : result = RESULT_MENU : Exit
		End Select
	Forever
	HideEntity gPanelQuad : HideEntity gDimQuad
	If result = -1
		HidePointer
		MoveMouse gW / 2, gH / 2
		FlushKeys : FlushMouse : MouseXSpeed() : MouseYSpeed()
	EndIf
	Return result
End Function

; ---- The end of a chamber ----

Function CompleteScreen(n, best)
	ShowPointer
	gMenuSel = 0
	MenuReset(2)
	Local t# = 0, lastT = MilliSecs()
	Repeat
		Local now = MilliSecs(), dt# = Min(0.05, (now - lastT) / 1000.0) : lastT = now
		t = t + dt
		MenuInputBegin()
		SetBuffer BackBuffer()
		ClsColor 236, 238, 242 : Cls
		gBright = Min(1, t * 2)
		Local cx = gW / 2, cy = gH / 2
		Col(140, 144, 152)
		TextC(cx, cy - S(170), "CHAMBER  0" + n + "  COMPLETE", fMed)
		Col(34, 36, 42)
		TextC(cx, cy - S(130), LevelName(n), fHuge)
		Col(ACC_R, ACC_G, ACC_B)
		Rect cx - S(50), cy - S(50), S(100), S(4), 1
		Col(60, 64, 72)
		TextC(cx, cy - S(24), "Time  " + FormatTime(gLevelTime), fBig)
		Local bl$ = "Best  " + FormatTime(gBest(n))
		If best Then bl = "New best time"
		Col(120, 124, 132)
		TextC(cx, cy + S(22), bl + "      Falls  " + gDeaths, fSmall)
		Local nextLabel$ = "Next chamber"
		If n = LEVEL_COUNT Then nextLabel = "Finish"
		; menu items in dark on light
		gMenuX(0) = cx - S(140) : gMenuY(0) = cy + S(86) : gMenuW(0) = S(280) : gMenuH(0) = S(48)
		gMenuX(1) = cx - S(140) : gMenuY(1) = cy + S(142) : gMenuW(1) = S(280) : gMenuH(1) = S(48)
		For i = 0 To 1
			If i = gMenuSel
				Col(34, 36, 42)
			Else
				Col(214, 216, 222)
			EndIf
			Rect gMenuX(i), gMenuY(i), gMenuW(i), gMenuH(i), 1
			If i = gMenuSel
				Col(ACC_R, ACC_G, ACC_B)
			Else
				Col(60, 64, 72)
			EndIf
			If i = 0
				TextC(cx, gMenuY(i) + S(10), nextLabel, fMed)
			Else
				TextC(cx, gMenuY(i) + S(10), "Main menu", fMed)
			EndIf
		Next
		If gShots And t > 0.9 Then SaveShot("2" + n + "_complete")
		UpdateMusic(dt)
		Flip
		If gAutoTest And t > 1.3 Then Return RESULT_DONE
		If gMenuActivated = 0 And t > 0.3 Then Return RESULT_DONE
		If gMenuActivated = 1 Or KeyHit(K_ESC) Then Return RESULT_MENU
	Forever
End Function

Function LevelShots(n)
	If gLevelTime > 1.5 Then SaveShot("1" + n + "_start")
End Function

; "beauty": builds each chamber, sets the props as a player would have them, and saves framed pictures.
Function BeautyShots()
	HideEntity gPanelQuad : HideEntity gDimQuad
	SetFade(0)
	Restore beautyviews
	Local lastLevel = 0
	Repeat
		Local n, x#, y#, z#, pitch#, yaw#, name$, rope
		Read n
		If n = 0 Then Exit
		Read x, y, z, pitch, yaw, rope, name
		If n <> lastLevel
			ClearLevel()
			gLevelRoot = CreatePivot()
			BuildLevel(n)
			gLevel = n
			MakePlayer(gSpawnX, gSpawnY, gSpawnZ, gSpawnYaw)
			HideEntity gPlayer
			For k = 1 To 30 : UpdateWorld : Next
			lastLevel = n
		EndIf
		PositionEntity gCam, x, y, z
		RotateEntity gCam, pitch, yaw, 0
		gPitch = pitch : gYaw = yaw
		ReleaseRope()
		If rope
			CamForward()
			Local e = LinePick(x, y, z, TFormedX() * 30, TFormedY() * 30, TFormedZ() * 30)
			If e
				gRopeMode = 1 : gRopeX = PickedX() : gRopeY = PickedY() : gRopeZ = PickedZ()
			EndIf
		EndIf
		UpdateRopeVisual(0)
		gHintTimer = 0
		RenderWorld
		SaveShot("b" + n + "_" + name)
		Flip
	Forever
End Function

; level, camera x y z, pitch, yaw, rope (aimed at what the view centres), name
.beautyviews
Data 1, 3.8, 1.6, 0.8, 4, 28, 0, "hall"
Data 1, 0, 4.2, 23.6, 6, 0, 0, "glass"
Data 1, 2.2, 4.4, 31, 18, 14, 0, "gaps"
Data 2, 3.6, 1.6, 1.2, -32, 20, 1, "climb"
Data 2, 0, 7.6, 13.2, -40, 0, 1, "swing"
Data 2, 2.5, 7.6, 30, -10, 40, 0, "shelf"
Data 3, 4.8, 1.7, 1.2, 8, 28, 0, "buttons"
Data 3, 0, 1.6, 18.2, -10, 0, 0, "pit"
Data 3, 3, 1.7, 36.5, -18, 16, 1, "exit"
Data 0
