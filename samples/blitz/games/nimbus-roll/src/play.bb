; play.bb - playing a level: the ball, the camera, what the ball touches, the HUD and the autopilot.

Global Cam = 0, CamPivot = 0, Sun = 0, Glow = 0
Global Ball = 0, BallKind = BALL_NORMAL, BallShadow = 0
Global CamYaw# = 0, CamPitch# = 24
Global CamX#, CamY#, CamZ#
Global Grounded = 0, GroundEnt = 0, GroundNY# = 0, AirTime# = 0, JumpCool# = 0, LastImpact# = 0
Global CheckX#, CheckY#, CheckZ#, CheckYaw#
Global Lives = 3, GemsGot = 0, Deaths = 0
Global TeleCool# = 0, Falling = 0, FallTime# = 0, Finished = 0, FinishTime# = 0
Global MsgText$ = "", MsgTime# = 0, HintText$ = ""
Global Autopilot = False, AutoWp.Waypoint = Null, AutoWait# = 0, AutoStuck# = 0, AutoLastD# = 0
Global PlayResult = 0      ; 1 finished, 2 game over, 3 quit to menu, 4 restart
Global HeavyHintTime# = 0
Global GoalX#, GoalY#, GoalZ#
Global SoftLanding = 0
Global Gravity# = 20.0      ; the world's pull, read from its tweak when a level starts

Const RESULT_DONE = 1, RESULT_GAMEOVER = 2, RESULT_QUIT = 3, RESULT_RESTART = 4

; Sets up the camera, the light and the effects for a 3D scene (menus use it too).
Function MakeCameraAndLight()
	Cam = CreateCamera()
	CameraZoom Cam, 1.15
	Sun = CreateLight(1)
	RotateEntity Sun, 55, -35, 0
	LightColor Sun, 235, 225, 205
	AmbientLight 115, 120, 140
	If SetQuality >= 1
		LightShadows Sun, 1
		LightShadowSize Sun, 1024 * (SetQuality >= 2) + 512 * (SetQuality < 2)
		LightShadowSoftness Sun, 1.5
		LightShadowDistance Sun, 60
	EndIf
	If SetQuality >= 2
		Glow = CreateGlow()
		GlowThreshold Glow, 0.93
		GlowStrength Glow, 0.45
		AddCameraEffect Cam, Glow
		AntiAlias True
	Else
		AntiAlias False
	EndIf
End Function

Function FreeCameraAndLight()
	If Glow Then FreeEffect Glow
	Glow = 0
	If Cam Then FreeEntity Cam
	If Sun Then FreeEntity Sun
	Cam = 0 : Sun = 0
End Function

; ---------------------------------------------------------------------------------------------------------------
; The ball

Function BallMass#(kind)
	Select kind
		Case BALL_LIGHT : Return 0.5
		Case BALL_HEAVY : Return 3.0
	End Select
	Return 1.0
End Function

Function MakeBall()
	Ball = CreateSphere(24)
	ScaleEntity Ball, BALL_R, BALL_R, BALL_R
	EntityShininess Ball, 0.7
	PositionEntity Ball, StartX, StartY, StartZ
	SetBallKind(BALL_NORMAL, False)
	EntityFriction Ball, 0.9
	EntityBounce Ball, 0.15
End Function

Function SetBallKind(kind, effects = True)
	BallKind = kind
	Select kind
		Case BALL_LIGHT : EntityTexture Ball, TexBallLight
		Case BALL_HEAVY : EntityTexture Ball, TexBallHeavy
		Default : EntityTexture Ball, TexBallNormal
	End Select
	EntityBody Ball, BallMass(kind)
	EntityFriction Ball, 0.9
	If kind = BALL_HEAVY Then EntityBounce Ball, 0.0 Else EntityBounce Ball, 0.15 + 0.2 * (kind = BALL_LIGHT)
	If effects
		Sfx(SndChange)
		Burst(EntityX(Ball), EntityY(Ball), EntityZ(Ball), 24, 255, 255, 200, 4)
		Select kind
			Case BALL_LIGHT : ShowMessage("Light ball: jumps high, the wind takes it")
			Case BALL_HEAVY : ShowMessage("Heavy ball: no wind can move it")
			Default : ShowMessage("Normal ball")
		End Select
	EndIf
End Function

; The contacts of the last step: is the ball on the ground, and on what?
Function ReadContacts()
	Grounded = 0 : GroundEnt = 0 : GroundNY = 0
	n = CountCollisions(Ball)
	For i = 1 To n
		ny# = CollisionNY(Ball, i)
		If ny > 0.5
			Grounded = 1
			If ny > GroundNY Then GroundNY = ny : GroundEnt = CollisionEntity(Ball, i)
		EndIf
		f# = CollisionForce(Ball, i)
		If f > LastImpact Then LastImpact = f
	Next
End Function

; Rolls the ball: (ix, iz) is the wanted direction in world space, length up to 1.
Function DriveBall(ix#, iz#, jump)
	m# = BallMass(BallKind)
	l# = Sqr(ix * ix + iz * iz)
	If l > 1 Then ix = ix / l : iz = iz / l : l = 1
	vx# = EntityVelocityX(Ball) : vz# = EntityVelocityZ(Ball)
	; the numbers to tune are tweaks: bolt check --tweaks lists them, tweaks.cfg or --tweak changes them
	If Grounded Then acc# = Tweak("ball/accel", 15, 5, 30) Else acc# = Tweak("ball/air-accel", 6, 0, 15)
	maxSpeed# = Tweak("ball/top-speed", 9, 4, 16)
	If BallKind = BALL_HEAVY Then maxSpeed = Tweak("ball/heavy-top-speed", 7.5, 3, 14) : acc = acc * 0.85
	If BallKind = BALL_LIGHT Then maxSpeed = Tweak("ball/light-top-speed", 10, 4, 18)
	fx# = ix * acc : fz# = iz * acc
	; above top speed, push no further along the way it already goes
	sp# = Sqr(vx * vx + vz * vz)
	If sp > maxSpeed And sp > 0
		along# = (fx * vx + fz * vz) / sp
		If along > 0 Then fx = fx - along * vx / sp : fz = fz - along * vz / sp
	EndIf
	; with no input on the ground, roll gently to a stop
	If l < 0.1 And Grounded
		fx = fx - vx * 1.2 : fz = fz - vz * 1.2
	EndIf
	ForceEntity Ball, fx * m, 0, fz * m
	If jump And Grounded And JumpCool <= 0
		Select BallKind
			Case BALL_LIGHT : jv# = Tweak("ball/light-jump", 9.5, 3, 16)
			Case BALL_HEAVY : jv# = Tweak("ball/heavy-jump", 4.0, 1, 10)
			Default : jv# = Tweak("ball/jump", 7.2, 3, 12)
		End Select
		vy# = EntityVelocityY(Ball)
		If vy < 0 Then vy = 0
		EntityVelocity Ball, vx, vy + jv, vz
		JumpCool = 0.3
		Sfx(SndJump, 0.6)
	EndIf
End Function

; ---------------------------------------------------------------------------------------------------------------
; Starting, dying, respawning

Function StartLevel(n)
	LevelTime = 0 : CamLift = 0
	Gravity = Tweak("world/gravity", 20, 5, 40)
	WorldGravity 0, -Gravity, 0
	LoadLevelFile(n)
	BuildLevel()
	MakeSky(LvlSky, Cam)
	MakeClouds(LvlCX, LvlMinY, LvlCZ, LvlSpan + 30, 26 + SetQuality * 10, LvlSky)
	MakeBall()
	Lives = LvlLives : GemsGot = 0 : Deaths = 0
	CheckX = StartX : CheckY = StartY : CheckZ = StartZ : CheckYaw = LvlCamYaw
	CamYaw = LvlCamYaw
	Falling = 0 : Finished = 0 : TeleCool = 0 : MsgTime = 0 : PlayResult = 0 : JumpCool = 0
	AutoWp = First Waypoint : AutoWait = 0 : AutoStuck = 0
	PlaceCameraNow()
End Function

Function EndLevel()
	StopLoops()
	If Ball Then FreeEntity Ball
	Ball = 0
	FreeLevel()
End Function

Function Respawn()
	SetBallKindQuiet(BALL_NORMAL)
	PositionEntity Ball, CheckX, CheckY + 0.3, CheckZ
	EntityVelocity Ball, 0, 0, 0
	EntitySpin Ball, 0, 0, 0
	CamYaw = CheckYaw
	ResetThings(False)
	Falling = 0
	; the autopilot goes back to the waypoint nearest the checkpoint
	If Autopilot Then AutoRestartFrom(CheckX, CheckZ)
	PlaceCameraNow()
End Function

Function SetBallKindQuiet(kind)
	If BallKind <> kind Then SetBallKind(kind, False)
End Function

Function ShowMessage(t$, seconds# = 2.5)
	MsgText = t : MsgTime = seconds
End Function

; ---------------------------------------------------------------------------------------------------------------
; The camera

; How far behind the ball the camera stays.
Function CamDist#()
	Return Tweak("camera/distance", 7, 4, 12)
End Function

Function PlaceCameraNow()
	bx# = EntityX(Ball) : by# = EntityY(Ball) : bz# = EntityZ(Ball)
	CamX = bx - Sin(CamYaw) * Cos(CamPitch) * CamDist()
	CamY = by + Sin(CamPitch) * CamDist() + 0.6
	CamZ = bz - Cos(CamYaw) * Cos(CamPitch) * CamDist()
	PositionEntity Cam, CamX, CamY, CamZ
	PointEntity Cam, Ball
End Function

Global CamLift#
Function UpdateCamera(dt#)
	bx# = EntityX(Ball) : by# = EntityY(Ball) : bz# = EntityZ(Ball)
	; turn by keys and mouse
	turn# = 0
	If Not Autopilot
		turnSpeed# = Tweak("camera/turn-speed", 110, 30, 240)
		If KeyDown(ActionKey(ACT_CAMLEFT)) Then turn = turn + turnSpeed * dt
		If KeyDown(ActionKey(ACT_CAMRIGHT)) Then turn = turn - turnSpeed * dt
		If SetMouseLook
			mx# = MouseXSpeed()
			my# = MouseYSpeed()
			MoveMouse GraphicsWidth() / 2, GraphicsHeight() / 2
			turn = turn - mx * SetMouseSens * 0.06
			If SetInvertCam Then my = -my
			CamPitch = Clamp(CamPitch + my * SetMouseSens * 0.04, 8, 60)
		EndIf
	EndIf
	CamYaw = CamYaw + turn
	; follow the way the ball rolls
	vx# = EntityVelocityX(Ball) : vz# = EntityVelocityZ(Ball)
	sp# = Sqr(vx * vx + vz * vz)
	If (SetAutoCam Or Autopilot) And sp > 2.5 And Abs(turn) < 0.01 And (Not Falling)
		diff# = AngleDiff(CamYaw, ATan2(vx, vz))     ; the turn that looks along the motion
		If Abs(diff) < 150 Then CamYaw = CamYaw + diff * Clamp((sp - 2.5) * 0.25, 0, 1) * 1.6 * dt
	EndIf
	tx# = bx - Sin(CamYaw) * Cos(CamPitch) * CamDist()
	ty# = by + Sin(CamPitch) * CamDist() + 0.6 + CamLift
	tz# = bz - Cos(CamYaw) * Cos(CamPitch) * CamDist()
	If Falling
		tx = CamX : tz = CamZ : ty = CamY
	EndIf
	; glide after the ball: half of the way left in a tenth of a second
	follow# = Tweak("camera/follow", 0.1, 0.02, 0.5)
	CamX = Damp(CamX, tx, follow, dt)
	CamY = Damp(CamY, ty, follow, dt)
	CamZ = Damp(CamZ, tz, follow, dt)
	; keep walls from coming between camera and ball
	px# = CamX : py# = CamY : pz# = CamZ
	If Not Falling
		dx# = px - bx : dy# = py - by : dz# = pz - bz
		If LinePick(bx, by + 0.2, bz, dx, dy, dz, 0.2)
			; rise over the wall first; pull in only while still rising
			CamLift = Approach(CamLift, 5, dt * 8)
			If CamLift > 4.9
				px = PickedX() - dx * 0.05 : py = PickedY() - dy * 0.05 + 0.3 : pz = PickedZ() - dz * 0.05
			EndIf
		Else
			CamLift = Approach(CamLift, 0, dt * 0.8)
		EndIf
	EndIf
	PositionEntity Cam, px, py, pz
	PointEntity Cam, Ball
End Function

; The wanted direction from the keys, turned to the camera's view (world x, z).
Global InX#, InZ#
Function ReadMoveKeys()
	f# = 0 : s# = 0
	If KeyDown(ActionKey(ACT_FORWARD)) Or KeyDown(KEY_UP) Then f = f + 1
	If KeyDown(ActionKey(ACT_BACK)) Or KeyDown(KEY_DOWN) Then f = f - 1
	If KeyDown(ActionKey(ACT_RIGHT)) Or KeyDown(KEY_RIGHT) Then s = s + 1
	If KeyDown(ActionKey(ACT_LEFT)) Or KeyDown(KEY_LEFT) Then s = s - 1
	; the camera looks along (sin yaw, cos yaw); right is (cos yaw, -sin yaw)
	InX = Sin(CamYaw) * f + Cos(CamYaw) * s
	InZ = Cos(CamYaw) * f - Sin(CamYaw) * s
End Function

; ---------------------------------------------------------------------------------------------------------------
; The autopilot: rolls along the level's route (used by the self-test and the menu's background).

Function AutoRestartFrom(x#, z#)
	best# = 1000000000.0 : AutoWp = First Waypoint
	For w.Waypoint = Each Waypoint
		d# = (w\x - x) ^ 2 + (w\z - z) ^ 2
		If d < best Then best = d : AutoWp = w
	Next
	AutoWait = 0 : AutoStuck = 0
End Function

Function AutoDrive(dt#)
	InX = 0 : InZ = 0
	If AutoWp = Null Then Return 0
	bx# = EntityX(Ball) : bz# = EntityZ(Ball)
	dx# = AutoWp\x - bx : dz# = AutoWp\z - bz
	d# = Sqr(dx * dx + dz * dz)
	vx# = EntityVelocityX(Ball) : vz# = EntityVelocityZ(Ball)
	jump = 0
	If AutoWp\ride
		mv.Thing = WpMover(AutoWp)
		If mv <> Null Then dx = mv\cx - bx : dz = mv\cz - bz : d = Sqr(dx * dx + dz * dz)
	EndIf
	If d < AutoWp\tol
		If AutoWait < AutoWp\wait Or (AutoWp\align And (Not AutoAligned(AutoWp)))
			AutoWait = AutoWait + dt
		Else
			If AutoWp\jump Then jump = 1
			AutoWp = After AutoWp
			AutoWait = 0
			If AutoWp = Null Then Return jump
			dx = AutoWp\x - bx : dz = AutoWp\z - bz
			d = Sqr(dx * dx + dz * dz)
		EndIf
	EndIf
	; the velocity it wants: toward the waypoint, slow enough at it and at the next corners to make the turns
	want# = AutoWp\speed
	dist# = d
	w.Waypoint = AutoWp
	For k = 1 To 5
		lim# = Sqr(WpCornerSpeed(w) ^ 2 + 2 * 7 * dist)
		If lim < want Then want = lim
		nxt.Waypoint = After w
		If nxt = Null Or w\jump Then Exit
		dist = dist + Sqr((nxt\x - w\x) ^ 2 + (nxt\z - w\z) ^ 2)
		w = nxt
	Next
	If d > 0.001
		wx# = dx / d * want : wz# = dz / d * want
	Else
		wx = 0 : wz = 0
	EndIf
	; pull back onto the line from the previous waypoint, so that the ball keeps to the middle of the path
	prv.Waypoint = Before AutoWp
	usable = False
	If prv <> Null
		If AutoWp\ride = 0 And prv\ride = 0 Then usable = True
	EndIf
	If usable
		sx# = AutoWp\x - prv\x : sz# = AutoWp\z - prv\z
		sl# = Sqr(sx * sx + sz * sz)
		If sl > 0.5 And sl < 12
			sx = sx / sl : sz = sz / sl
			off# = (bx - prv\x) * sz - (bz - prv\z) * sx       ; signed distance to the right of the line
			If Abs(off) < 1.5
				wx = wx - sz * off * 3 : wz = wz + sx * off * 3
			EndIf
		EndIf
	EndIf
	InX = (wx - vx) * 0.7 : InZ = (wz - vz) * 0.7
	Return jump
End Function

; How fast the ball may pass waypoint w: stops for waits and at the end, slows for sharp turns.
Function WpCornerSpeed#(w.Waypoint)
	nxt.Waypoint = After w
	prv.Waypoint = Before w
	If nxt = Null Or w\wait > 0 Or w\align Or w\ride Then Return 0
	If w\jump Then Return w\speed
	If prv = Null Then Return w\speed
	ax# = w\x - prv\x : az# = w\z - prv\z
	ex# = nxt\x - w\x : ez# = nxt\z - w\z
	al# = Sqr(ax * ax + az * az) : el# = Sqr(ex * ex + ez * ez)
	If al < 0.001 Or el < 0.001 Then Return w\speed
	cosA# = (ax * ex + az * ez) / (al * el)
	sp# = 1.5 + (w\speed - 1.5) * Clamp(cosA, 0, 1) ^ 3
	If nxt\speed < sp Then sp = nxt\speed
	Return sp
End Function

; The mover a riding waypoint follows: the one nearest to where the waypoint was written.
Function WpMover.Thing(w.Waypoint)
	If w\mover <> Null Then Return w\mover
	best# = 1000000000.0
	For t.Thing = Each Thing
		If t\kind = K_MOVER
			dd# = (t\x - w\x) ^ 2 + (t\z - w\z) ^ 2
			dd2# = (t\x + t\dx - w\x) ^ 2 + (t\z + t\dz - w\z) ^ 2
			If dd2 < dd Then dd = dd2
			If dd < best Then best = dd : w\mover = t
		EndIf
	Next
	Return w\mover
End Function

; Whether the way to the next waypoint is open: a mover is at it, or a rotating bridge points along it.
Function AutoAligned(w.Waypoint)
	nxt.Waypoint = After w
	If nxt = Null Then Return True
	ex# = nxt\x - w\x : ez# = nxt\z - w\z
	el# = Sqr(ex * ex + ez * ez)
	If el < 0.001 Then Return True
	For t.Thing = Each Thing
		If t\kind = K_MOVER
			If nxt\ride
				If WpMover(nxt) = t
					If (t\cx - nxt\x) ^ 2 + (t\cz - nxt\z) ^ 2 < 0.3 * 0.3 Then Return True Else Return False
				EndIf
			ElseIf w\ride
				If WpMover(w) = t
					; at the end of its travel nearest to the next waypoint
					da# = (t\x - nxt\x) ^ 2 + (t\z - nxt\z) ^ 2
					db# = (t\x + t\dx - nxt\x) ^ 2 + (t\z + t\dz - nxt\z) ^ 2
					If da <= db
						px# = t\x : py# = t\y - 0.25 : pz# = t\z
					Else
						px# = t\x + t\dx : py# = t\y - 0.25 + t\dy : pz# = t\z + t\dz
					EndIf
					If (t\cx - px) ^ 2 + (t\cy - py) ^ 2 + (t\cz - pz) ^ 2 < 0.2 * 0.2 Then Return True Else Return False
				EndIf
			EndIf
		ElseIf t\kind = K_SPINNER
			near# = t\length * CELL / 2 + 0.5
			If (t\x - w\x) ^ 2 + (t\z - w\z) ^ 2 < near * near Or (t\x - nxt\x) ^ 2 + (t\z - nxt\z) ^ 2 < near * near
				; the bridge lies along (-sin ang, cos ang)
				c# = Abs((-Sin(t\ang) * ex + Cos(t\ang) * ez) / el)
				If c > 0.995 Then Return True Else Return False
			EndIf
		EndIf
	Next
	Return True
End Function

; ---------------------------------------------------------------------------------------------------------------
; What the ball meets

Function ThingsMeetBall(dt#)
	bx# = EntityX(Ball) : by# = EntityY(Ball) : bz# = EntityZ(Ball)
	HintText = ""
	For t.Thing = Each Thing
		dx# = bx - t\x : dz# = bz - t\z : dy# = by - t\y
		Select t\kind
			Case K_GEM
				If t\state = 0
					If dx * dx + dz * dz + (by - t\y) ^ 2 < 0.8 * 0.8
						t\state = 1
						HideEntity t\ent
						GemsGot = GemsGot + 1
						Sfx(SndGem)
						Burst(t\x, t\y, t\z, 16, 90, 255, 210, 3.5)
					EndIf
				EndIf
			Case K_CHECK
				If t\state = 0 And dx * dx + dz * dz < 1.0 And dy > -0.2 And dy < 1.5
					For o.Thing = Each Thing
						If o\kind = K_CHECK Then o\state = 0
					Next
					t\state = 1
					CheckX = t\x : CheckY = t\y + BALL_R + 0.05 : CheckZ = t\z : CheckYaw = CamYaw
					Sfx(SndCheckpoint)
					ShowMessage("Checkpoint!", 1.5)
					Burst(t\x, t\y + 1, t\z, 20, 120, 255, 140, 4)
				EndIf
			Case K_GOAL
				If Finished = 0 And dx * dx + dz * dz < 0.9 And dy > -0.2 And dy < 2.2
					Finished = 1 : FinishTime = 0
					GoalX = t\x : GoalY = t\y + 1.15 : GoalZ = t\z
					Sfx(SndGoal)
					Burst(t\x, t\y + 1.2, t\z, 50, 255, 220, 100, 6)
				EndIf
			Case K_BUMPER
				d2# = dx * dx + dz * dz
				rr# = t\r + BALL_R + 0.06
				If d2 < rr * rr And dy > -0.3 And dy < 1.3 And d2 > 0.0001
					d# = Sqr(d2)
					If t\t <= 0.1
						kick# = Tweak("bumper/kick", 13, 5, 25)
						If BallKind = BALL_LIGHT Then kick = kick * 17 / 13.0
						If BallKind = BALL_HEAVY Then kick = kick * 8 / 13.0
						EntityVelocity Ball, dx / d * kick, 2.5, dz / d * kick
						t\t = 0.25
						Sfx(SndBumper)
						Burst(bx, by, bz, 8, 255, 120, 200, 3)
					EndIf
				EndIf
			Case K_CRUMBLE
				If t\state = 0
					If Abs(dx) < CELL / 2 + 0.1 And Abs(dz) < CELL / 2 + 0.1 And dy > -0.1 And dy < 0.9
						t\state = 1 : t\t = 0
						Sfx(SndCrack, 0.8)
					EndIf
				ElseIf t\state = 1
					t\t = t\t + dt
					EntityColor t\ent, 255, 255 - t\t * 120, 255 - t\t * 160
					PositionEntity t\ent, t\x + Rnd(-0.03, 0.03), t\y - 0.3, t\z + Rnd(-0.03, 0.03)
					If t\t > 0.9 Then t\state = 2 : t\t = 0
				ElseIf t\state = 2
					t\t = t\t + dt
					PositionEntity t\ent, t\x, t\y - 0.3 - t\t * t\t * 12, t\z
					If t\t > 1.4 Then t\state = 3 : HideEntity t\ent
				EndIf
			Case K_SWITCH
				If t\state = 0 And dx * dx + dz * dz < 0.8 And dy > -0.2 And dy < 0.9
					If t\dir = 2 And BallKind <> BALL_HEAVY
						If HeavyHintTime <= 0 Then ShowMessage("This switch needs a heavy ball", 2) : HeavyHintTime = 3
					Else
						t\state = 1
						Sfx(SndSwitch)
						For o.Thing = Each Thing
							If o\kind = K_DOOR And o\dir = t\dir And o\state = 0 Then o\state = 1 : o\t = 0
						Next
						Sfx(SndDoor, 0.8)
						ShowMessage("A gate opens", 1.5)
					EndIf
				EndIf
			Case K_DOOR
				If t\state = 1
					t\t = t\t + dt
					PositionEntity t\ent, t\x, t\y + WALL_H / 2 - t\t * 1.6, t\z
					If t\t > 1.3 Then t\state = 2 : HideEntity t\ent
				EndIf
			Case K_CHANGER
				If dx * dx + dz * dz < 0.7 And dy > -0.2 And dy < 0.9 And BallKind <> t\dir
					SetBallKind(t\dir)
				EndIf
			Case K_TELE
				If TeleCool <= 0 And dx * dx + dz * dz < 0.5 And dy > -0.2 And dy < 1.2
					For o.Thing = Each Thing
						If o\kind = K_EXIT And o\dir = t\dir
							Burst(bx, by, bz, 20, 200, 120, 255, 4)
							PositionEntity Ball, o\x, o\y + BALL_R + 0.3, o\z
							EntityVelocity Ball, 0, 0, 0
							Sfx(SndTeleport)
							TeleCool = 1.0
							Burst(o\x, o\y + 0.5, o\z, 20, 200, 120, 255, 4)
							; the camera jumps with the ball
							CamX = CamX + (o\x - bx) : CamY = CamY + (o\y - t\y) : CamZ = CamZ + (o\z - bz)
							If Autopilot Then AutoRestartFrom(o\x, o\z) : AutoWp = After AutoWp
							Exit
						EndIf
					Next
				EndIf
			Case K_FAN
				InWind(t, bx, by, bz)
			Case K_HINT
				If dx * dx + dz * dz < t\r * t\r Then HintText = t\text
		End Select
	Next
End Function

; A fan pushes the ball while it is inside the fan's stream.
Function InWind(t.Thing, bx#, by#, bz#)
	rx# = bx - t\x : ry# = by - t\y : rz# = bz - t\z
	If t\dy > 0
		If rx * rx + rz * rz < 1.0 And ry > 0 And ry < t\length
			f# = t\speed
		Else
			Return
		EndIf
	Else
		along# = rx * t\dx + rz * t\dz
		side# = rx * t\dz - rz * t\dx
		If along > -0.8 And along < t\length And Abs(side) < 1.0 And ry > -0.2 And ry < 2.5
			f# = t\speed
		Else
			Return
		EndIf
	EndIf
	Select BallKind
		Case BALL_LIGHT : f = f * 1.0
		Case BALL_HEAVY : f = f * 0.05
		Default : f = f * 0.45
	End Select
	; force on a light ball: mass 0.5, so this is the acceleration the light ball gets times 0.5
	ForceEntity Ball, t\dx * f * 0.5, t\dy * f * 0.5, t\dz * f * 0.5
End Function

; Moving platforms carry the ball that stands on them; rotating bridges turn it with them.
Function CarryBall()
	If GroundEnt = 0 Then Return
	For t.Thing = Each Thing
		If t\ent = GroundEnt
			If t\kind = K_MOVER Or t\kind = K_PISTON
				TranslateEntity Ball, t\mx, t\my, t\mz
			ElseIf t\kind = K_SPINNER
				rx# = EntityX(Ball) - t\x : rz# = EntityZ(Ball) - t\z
				; TurnEntity's yaw turns +z toward -x
				c# = Cos(t\dang) : s# = Sin(t\dang)
				nx# = rx * c - rz * s : nz# = rx * s + rz * c
				TranslateEntity Ball, nx - rx, 0, nz - rz
			EndIf
			Return
		EndIf
	Next
End Function

; ---------------------------------------------------------------------------------------------------------------
; One step of the game. Returns nothing; sets PlayResult when the level ends.

Function PlayStep(dt#, input)
	LevelTime = LevelTime + dt
	If MsgTime > 0 Then MsgTime = MsgTime - dt
	If TeleCool > 0 Then TeleCool = TeleCool - dt
	If JumpCool > 0 Then JumpCool = JumpCool - dt
	If HeavyHintTime > 0 Then HeavyHintTime = HeavyHintTime - dt

	; input
	jump = 0
	If Finished Or Falling
		InX = 0 : InZ = 0
	ElseIf Autopilot
		jump = AutoDrive(dt)
	ElseIf input
		ReadMoveKeys()
		jump = KeyDown(ActionKey(ACT_JUMP))
		If KeyHit(ActionKey(ACT_RESPAWN)) Then StartFall()
	Else
		InX = 0 : InZ = 0
	EndIf
	If (Not Falling) And (Not Finished) Then DriveBall(InX, InZ, jump)
	If Finished Then ForceEntity Ball, 0, Gravity * BallMass(BallKind), 0

	UpdateMovingThings(LevelTime)
	CarryBall()
	LastImpact = 0
	UpdateWorld
	ReadContacts()
	If LastImpact > 60 * BallMass(BallKind) And AirTime > 0.25 Then Sfx(SndBounce, Clamp(LastImpact / (200 * BallMass(BallKind)), 0.2, 1))
	If Grounded Then AirTime = 0 Else AirTime = AirTime + dt

	If (Not Falling) And (Not Finished) Then ThingsMeetBall(dt)
	AnimateThings(LevelTime)
	UpdateSparks(dt)
	UpdateClouds()

	; falling off the world
	If (Not Falling) And (Not Finished) And EntityY(Ball) < LvlMinY - 6 Then StartFall()
	If Falling
		FallTime = FallTime + dt
		If FallTime > 1.3
			If Lives <= 0
				PlayResult = RESULT_GAMEOVER
			Else
				Respawn()
			EndIf
		EndIf
	EndIf
	If Finished
		FinishTime = FinishTime + dt
		; the ball floats up into the ring
		EntityVelocity Ball, (GoalX - EntityX(Ball)) * 3, (GoalY - EntityY(Ball)) * 3, (GoalZ - EntityZ(Ball)) * 3
		If FinishTime > 2.2 Then PlayResult = RESULT_DONE
	EndIf

	; sound loops
	sp# = Sqr(EntityVelocityX(Ball) ^ 2 + EntityVelocityZ(Ball) ^ 2)
	Watch "ball/speed", sp
	rv# = 0 : If Grounded Then rv = Clamp(sp / 10, 0, 0.6)
	wv# = Clamp(0.15 + Abs(EntityVelocityY(Ball)) / 30, 0, 0.6)
	UpdateLoops(rv, 1, wv)
End Function

Function StartFall()
	If Falling Or Finished Then Return
	Falling = 1 : FallTime = 0
	Lives = Lives - 1
	Deaths = Deaths + 1
	Sfx(SndFall)
	If Lives > 0 Then ShowMessage("Lives left: " + Lives, 1.5)
End Function

; ---------------------------------------------------------------------------------------------------------------
; Heads-up display

Function DrawHud()
	w = GraphicsWidth() : h = GraphicsHeight()
	; panel
	SetFont FontMenu
	ShadowText(20, 14, LvlNumber + ". " + LvlName, 255, 255, 255, False)
	SetFont FontSmall
	If SetShowTimer Then ShadowText(20, 14 + FontHeight() + 14, "Time  " + FormatTime(LevelTime), 255, 240, 200, False)
	ShadowText(20, 14 + FontHeight() * 2 + 18, "Gems  " + GemsGot + " / " + GemsTotal, 140, 255, 220, False)
	; lives: little balls on the right
	For i = 1 To Min(Lives, 9)
		x = w - 30 - (i - 1) * 30
		Color 20, 40, 80 : Oval x - 11, 19, 24, 24, True
		Color 70, 150, 255 : Oval x - 12, 17, 24, 24, True
		Color 240, 245, 255 : Oval x - 6, 21, 8, 8, True
	Next
	SetFont FontTiny
	Select BallKind
		Case BALL_LIGHT : ShadowText(w - 20, 50, "LIGHT BALL", 255, 230, 90, False, 2)
		Case BALL_HEAVY : ShadowText(w - 20, 50, "HEAVY BALL", 180, 185, 200, False, 2)
	End Select
	; messages and hints
	If MsgTime > 0
		SetFont FontBig
		a# = Clamp(MsgTime * 2, 0, 1)
		ShadowText(w / 2, h / 4, MsgText, 255, 255, 255 * a, True)
	EndIf
	If HintText <> "" And (Not Finished)
		SetFont FontSmall
		tw = StringWidth(HintText) + 40
		Color 20, 30, 60 : Rect w / 2 - tw / 2, h - 90, tw, FontHeight() + 20, True
		Color 130, 170, 255 : Rect w / 2 - tw / 2, h - 90, tw, FontHeight() + 20, False
		ShadowText(w / 2, h - 80, HintText, 255, 255, 255, False, 1)
	EndIf
	If Finished
		SetFont FontTitle
		ShadowText(w / 2, h / 3, "Goal!", 255, 220, 100, True)
	EndIf
End Function

Function FormatTime$(t#)
	whole = Floor(t)
	m = whole / 60
	s = whole Mod 60
	c = Floor((t - whole) * 100)
	ss$ = s : If s < 10 Then ss = "0" + s
	cc$ = c : If c < 10 Then cc = "0" + c
	Return m + ":" + ss + "." + cc
End Function

Function LevelScore()
	sc = GemsGot * 100 + Lives * 250
	bonus = Int((LvlPar - LevelTime) * 20)
	If bonus > 0 Then sc = sc + bonus
	Return sc + 1000
End Function
