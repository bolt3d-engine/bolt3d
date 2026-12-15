; player.bb - the first-person body (a physics capsule), the camera, and the tether device:
; the tether (a rope that holds on anchor plates and on props), the pulse (a charged push) and carrying.

Const P_RADIUS# = 0.35, P_HALF# = 0.9, P_EYE# = 0.65
Const ROPE_MAX# = 24, ROPE_MIN# = 1.4
Const CARRY_DIST# = 2.3, GRAB_RANGE# = 3.2

; The numbers that decide how the player feels, as tweaks: change them for a run with
; bolt run main.bb --tweak player/jump=8, or for good in tweaks.cfg. Read every frame, so the F1 overlay works too.
Global gWalkSpeed#, gJumpSpeed#, gClimbSpeed#, gPulseRange#, gGravity#

Function ReadTweaks()
	gWalkSpeed = Tweak("player/speed", 5.2, 2, 10)
	gJumpSpeed = Tweak("player/jump", 7.4, 4, 12)
	gClimbSpeed = Tweak("rope/climb", 4.5, 1, 10)
	gPulseRange = Tweak("pulse/range", 11, 4, 20)
	Local g# = Tweak("world/gravity", -20, -40, -5)
	If g <> gGravity Then gGravity = g : WorldGravity 0, gGravity, 0
End Function

Global gDevice, gDeviceRing

Function MakePlayer(x#, y#, z#, yaw#)
	gPlayer = CreateCylinder(12)
	ScaleEntity gPlayer, P_RADIUS, P_HALF, P_RADIUS
	EntityAlpha gPlayer, 0
	EntityCastShadows gPlayer, 0
	EntityPickMode gPlayer, 0
	PositionEntity gPlayer, x, y + P_HALF + 0.05, z
	EntityBody gPlayer, 70, 4
	EntityFriction gPlayer, 0
	gYaw = yaw : gPitch = 0
	gOnGround = 0 : gAirTime = 0 : gRopeMode = 0 : gCarry = Null : gCharge = 0
	PlaceCamera()
End Function

Function MakeDevice()
	; the tether device, held at the lower right of the view
	gDevice = CreatePivot(gCam)
	PositionEntity gDevice, 0.24, -0.24, 0.55
	Local body = CreateCube(gDevice)
	ScaleEntity body, 0.05, 0.06, 0.2
	EntityColor body, 120, 124, 132
	Local grip = CreateCube(gDevice)
	ScaleEntity grip, 0.035, 0.09, 0.05
	PositionEntity grip, 0, -0.1, -0.08
	RotateEntity grip, -15, 0, 0
	EntityColor grip, 60, 64, 72
	Local barrel = CreateCylinder(16, True, gDevice)
	RotateEntity barrel, 90, 0, 0
	ScaleEntity barrel, 0.035, 0.08, 0.035
	PositionEntity barrel, 0, 0.01, 0.24
	EntityColor barrel, 60, 64, 72
	gDeviceRing = CreateCylinder(16, True, gDevice)
	RotateEntity gDeviceRing, 90, 0, 0
	ScaleEntity gDeviceRing, 0.055, 0.02, 0.055
	PositionEntity gDeviceRing, 0, 0.01, 0.1
	EntityColor gDeviceRing, ACC_R, ACC_G, ACC_B
	EntityFX gDeviceRing, 1
	For i = 1 To CountChildren(gDevice)
		EntityCastShadows GetChild(gDevice, i), 0
		EntityPickMode GetChild(gDevice, i), 0
	Next
	; the rope: a thin cylinder along +Z from 0 to 1, stretched to the target
	gRopeVis = CreateCylinder(6)
	RotateMesh gRopeVis, 90, 0, 0
	PositionMesh gRopeVis, 0, 0, 1
	ScaleMesh gRopeVis, 1, 1, 0.5
	EntityColor gRopeVis, ACC_R, ACC_G, ACC_B
	EntityFX gRopeVis, 1
	EntityCastShadows gRopeVis, 0
	EntityPickMode gRopeVis, 0
	HideEntity gRopeVis
	gRopeHook = CreateSphere(8)
	ScaleEntity gRopeHook, 0.09, 0.09, 0.09
	EntityColor gRopeHook, ACC_R, ACC_G, ACC_B
	EntityFX gRopeHook, 1
	EntityPickMode gRopeHook, 0
	HideEntity gRopeHook
End Function

Function PlaceCamera()
	Local bob# = Sin(gBob) * 0.035
	PositionEntity gCam, EntityX(gPlayer), EntityY(gPlayer) + P_EYE + bob, EntityZ(gPlayer)
	RotateEntity gCam, gPitch, gYaw, 0
End Function

; ---- before UpdateWorld ----
Function PlayerControl(dt#)
	ReadTweaks()
	; look
	gYaw = gYaw - inLookDX
	gPitch = Clamp(gPitch + inLookDY, -88, 88)
	RotateEntity gCam, gPitch, gYaw, 0

	Local fx# = -Sin(gYaw), fz# = Cos(gYaw), rx# = Cos(gYaw), rz# = Sin(gYaw)
	Local wx# = fx * inMoveZ + rx * inMoveX, wz# = fz * inMoveZ + rz * inMoveX
	Local wl# = Sqr(wx * wx + wz * wz)
	If wl > 1 Then wx = wx / wl : wz = wz / wl : wl = 1

	Local vx# = EntityVelocityX(gPlayer), vy# = EntityVelocityY(gPlayer), vz# = EntityVelocityZ(gPlayer)

	If gNoClip
		; debug flight
		vx = wx * 10 : vz = wz * 10 : vy = 0
		If inJumpHeld Then vy = 8
		If inClimbDown Then vy = -8
		EntityVelocity gPlayer, vx, vy + 0.33, vz
		RotateEntity gPlayer, 0, 0, 0 : EntitySpin gPlayer, 0, 0, 0
		Return
	EndIf

	If gOnGround And gRopeMode <> 1
		Local k# = Min(1, 14 * dt)
		vx = vx + (wx * gWalkSpeed - vx) * k
		vz = vz + (wz * gWalkSpeed - vz) * k
	ElseIf wl > 0.01
		; air control: accelerate toward the wish, never past the speed we already had (or the walk speed)
		Local hs# = Sqr(vx * vx + vz * vz)
		Local acc# = 9 : If gRopeMode = 1 Then acc = 12
		vx = vx + wx * acc * dt : vz = vz + wz * acc * dt
		Local hs2# = Sqr(vx * vx + vz * vz), cap# = Max(hs, gWalkSpeed)
		If hs2 > cap Then vx = vx * cap / hs2 : vz = vz * cap / hs2
	EndIf

	; jump (also lets go of the rope with a little hop)
	If inJump
		If gRopeMode = 1 And gOnGround = 0
			DebugLog "  let go with v " + vx + " " + vy + " " + vz
			ReleaseRope()
			vy = Max(vy, 0) + gJumpSpeed * 0.6
			PlaySfx(sJump, 0.7)
		ElseIf gOnGround Or gAirTime < 0.12
			vy = gJumpSpeed
			gOnGround = 0 : gAirTime = 1
			PlaySfx(sJump, 0.7)
		EndIf
	EndIf

	; the rope to an anchor: a one-sided distance limit (slack when closer), climbed by shortening it
	If gRopeMode = 1
		If inClimbUp Then gRopeLen = Max(ROPE_MIN, gRopeLen - gClimbSpeed * dt)
		If inClimbDown Then gRopeLen = Min(ROPE_MAX, gRopeLen + gClimbSpeed * dt)
		Local px# = EntityX(gPlayer), py# = EntityY(gPlayer) + 0.4, pz# = EntityZ(gPlayer)
		Local dx# = px - gRopeX, dy# = py - gRopeY, dz# = pz - gRopeZ
		Local dist# = Dist3(px, py, pz, gRopeX, gRopeY, gRopeZ)
		; the reel keeps the tether taut: it never pays out slack by itself
		If dist < gRopeLen And dist > ROPE_MIN Then gRopeLen = dist
		If dist > 0.001
			Local nx# = dx / dist, ny# = dy / dist, nz# = dz / dist
			If dist > gRopeLen
				Local vr# = vx * nx + vy * ny + vz * nz
				If vr > 0 Then vx = vx - vr * nx : vy = vy - vr * ny : vz = vz - vr * nz
				Local pull# = Min((dist - gRopeLen) * 8, 5)
				vx = vx - nx * pull : vy = vy - ny * pull : vz = vz - nz * pull
				; gravity's share along the rope is cancelled for the coming step
				If ny < 0 Then vy = vy - gGravity * dt * (-ny) * (-ny) * 0
			EndIf
		EndIf
	EndIf

	; the rope to a prop: reels the prop in toward the player
	If gRopeMode = 2
		If gRopeProp = Null
			ReleaseRope()
		Else
			Local ex# = EntityX(gRopeProp\ent), ey# = EntityY(gRopeProp\ent), ez# = EntityZ(gRopeProp\ent)
			Local tx# = EntityX(gCam), ty# = EntityY(gCam) - 0.3, tz# = EntityZ(gCam)
			Local ddx# = tx - ex, ddy# = ty - ey, ddz# = tz - ez
			Local dd# = Dist3(tx, ty, tz, ex, ey, ez)
			If dd < 2.4
				; close enough: a light prop goes into the hands, a heavy one is let go
				Local held.Prop = gRopeProp
				ReleaseRope()
				If held\mass <= 12 Then TakeProp(held)
			Else
				Local pm# = gRopeProp\mass
				If pm <= 12
					; a light prop is reeled in: steered toward a speed toward the player, nearly floating
					Local sp# = Min(11, (dd - 1.5) * 3)
					Local pvx# = EntityVelocityX(gRopeProp\ent), pvy# = EntityVelocityY(gRopeProp\ent), pvz# = EntityVelocityZ(gRopeProp\ent)
					ForceEntity gRopeProp\ent, (ddx / dd * sp - pvx) * pm * 6, (ddy / dd * sp - pvy) * pm * 6 - gGravity * pm * 0.85, (ddz / dd * sp - pvz) * pm * 6
				Else
					; a heavy one is dragged
					Local f# = held_force(pm)
					ForceEntity gRopeProp\ent, ddx / dd * f, Max(ddy / dd, 0) * f, ddz / dd * f
				EndIf
				WakeEntity gRopeProp\ent
				gRopeLen = dd
			EndIf
		EndIf
	EndIf

	EntityVelocity gPlayer, vx, vy, vz
	RotateEntity gPlayer, 0, 0, 0
	EntitySpin gPlayer, 0, 0, 0
	gLastVY = vy

	; carrying
	If gCarry <> Null
		Local hx# = EntityX(gCam) + fx * Cos(gPitch) * CARRY_DIST
		Local hy# = EntityY(gCam) - Sin(gPitch) * CARRY_DIST - 0.15
		Local hz# = EntityZ(gCam) + fz * Cos(gPitch) * CARRY_DIST
		If gCarry\kind = PROP_PLANK
			hx = hx + fx * 0.8 : hz = hz + fz * 0.8
		EndIf
		; never hold it below the feet (it would lift the player)
		If hy < EntityY(gPlayer) - P_HALF + gCarry\h / 2 + 0.05 Then hy = EntityY(gPlayer) - P_HALF + gCarry\h / 2 + 0.05
		Local cx# = hx - EntityX(gCarry\ent), cy# = hy - EntityY(gCarry\ent), cz# = hz - EntityZ(gCarry\ent)
		Local cd# = Sqr(cx * cx + cy * cy + cz * cz)
		gCarryGrace = gCarryGrace - dt
		If (cd > 2.6 And gCarryGrace <= 0) Or StandingOn(gCarry)
			DropProp()
		Else
			Local csp# = 14
			Local mvx# = cx * csp, mvy# = cy * csp, mvz# = cz * csp
			Local ml# = Sqr(mvx * mvx + mvy * mvy + mvz * mvz)
			If ml > 16 Then mvx = mvx * 16 / ml : mvy = mvy * 16 / ml : mvz = mvz * 16 / ml
			EntityVelocity gCarry\ent, mvx + vx * 0.2, mvy, mvz + vz * 0.2
			RotateEntity gCarry\ent, 0, gYaw, 0
			EntitySpin gCarry\ent, 0, 0, 0
		EndIf
	EndIf

	; tether / throw
	If inFire
		If gCarry <> Null
			ThrowProp()
		ElseIf gRopeMode <> 0
			ReleaseRope()
			PlaySfx(sRopeRelease, 0.7)
		Else
			FireRope()
		EndIf
	EndIf

	; grab / drop
	If inGrab
		If gCarry <> Null
			DropProp()
		Else
			TryGrab()
		EndIf
	EndIf

	; pulse: hold to charge, let go to push
	gPulseCool = gPulseCool - dt
	If inPulseHeld And gCarry = Null
		If gCharge = 0 And gPulseCool <= 0
			gCharge = 0.01
			PlaySfx(sCharge, 0.5)
		ElseIf gCharge > 0
			gCharge = Approach(gCharge, 1, dt / 0.9)
		EndIf
	ElseIf gCharge > 0
		Pulse(gCharge)
		gCharge = 0
		gPulseCool = 0.35
	EndIf
End Function

Function held_force#(mass#)
	Return Min(mass * 45, 900)
End Function

Function StandingOn(p.Prop)
	Local dx# = EntityX(gPlayer) - EntityX(p\ent), dz# = EntityZ(gPlayer) - EntityZ(p\ent)
	Local feet# = EntityY(gPlayer) - P_HALF
	Local top# = EntityY(p\ent) + p\h / 2
	Local r# = Max(p\w, p\d) / 2 + 0.2
	Return (dx * dx + dz * dz < r * r And feet > top - 0.25 And feet < top + 0.3)
End Function

; ---- after UpdateWorld ----
Function PlayerAfterPhysics(dt#)
	Local was = gOnGround
	gOnGround = 0
	Local feet# = EntityY(gPlayer) - P_HALF + 0.25
	For i = 1 To CountCollisions(gPlayer)
		If CollisionY(gPlayer, i) < feet And Abs(CollisionNY(gPlayer, i)) > 0.6 Then gOnGround = 1
	Next
	If gOnGround
		If was = 0 And gAirTime > 0.35 Then PlaySfx(sLand, Min(1, gAirTime))
		gAirTime = 0
	Else
		gAirTime = gAirTime + dt
	EndIf
	; footsteps and head bob
	Local hs# = Sqr(EntityVelocityX(gPlayer) ^ 2 + EntityVelocityZ(gPlayer) ^ 2)
	If gOnGround And hs > 1.5
		gBob = gBob + hs * dt * 70
		gStepTimer = gStepTimer - dt * hs
		If gStepTimer <= 0 Then gStepTimer = 2.2 : PlaySfx(sStep, 0.35 + Rnd(0, 0.1))
	Else
		gBob = gBob * 0.9
	EndIf
	PlaceCamera()
	UpdateRopeVisual(dt)
	; device: kick back after a shot, ring glows with the charge
	gFireFlash = Approach(gFireFlash, 0, dt * 4)
	PositionEntity gDevice, 0.24, -0.24 + Sin(gBob * 0.5) * 0.008, 0.55 - gFireFlash * 0.08
	Local c# = gCharge
	EntityColor gDeviceRing, ACC_R + (255 - ACC_R) * c, ACC_G + (255 - ACC_G) * c, ACC_B + (255 - ACC_B) * c
	ScaleEntity gDeviceRing, 0.055 + c * 0.02, 0.02, 0.055 + c * 0.02
End Function

Function UpdateRopeVisual(dt#)
	If gRopeMode = 0
		HideEntity gRopeVis : HideEntity gRopeHook
		Return
	EndIf
	If gRopeMode = 2 And gRopeProp <> Null
		gRopeX = EntityX(gRopeProp\ent) : gRopeY = EntityY(gRopeProp\ent) : gRopeZ = EntityZ(gRopeProp\ent)
	EndIf
	TFormPoint 0, 0.01, 0.3, gDevice, 0
	Local sx# = TFormedX(), sy# = TFormedY(), sz# = TFormedZ()
	Local dx# = gRopeX - sx, dy# = gRopeY - sy, dz# = gRopeZ - sz
	Local d# = Sqr(dx * dx + dy * dy + dz * dz)
	ShowEntity gRopeVis : ShowEntity gRopeHook
	PositionEntity gRopeVis, sx, sy, sz
	PointEntity gRopeVis, gRopeHook
	PositionEntity gRopeHook, gRopeX, gRopeY, gRopeZ
	PointEntity gRopeVis, gRopeHook
	ScaleEntity gRopeVis, 0.018, 0.018, d
End Function

Function CamForward()
	TFormVector 0, 0, 1, gCam, 0
End Function

Function FireRope()
	CamForward()
	Local fx# = TFormedX(), fy# = TFormedY(), fz# = TFormedZ()
	gFireFlash = 1
	PlaySfx(sRopeFire, 0.8)
	Local e = LinePick(EntityX(gCam), EntityY(gCam), EntityZ(gCam), fx * ROPE_MAX, fy * ROPE_MAX, fz * ROPE_MAX)
	If gAuto Then DebugLog "  fire pick " + e + " " + EntityName(e) + " at " + PickedX() + " " + PickedY() + " " + PickedZ()
	If e = 0 Then Return
	Select EntityName(e)
		Case "anchor"
			gRopeMode = 1
			gRopeX = PickedX() : gRopeY = PickedY() : gRopeZ = PickedZ()
			Local dx# = EntityX(gPlayer) - gRopeX, dy# = EntityY(gPlayer) + 0.4 - gRopeY, dz# = EntityZ(gPlayer) - gRopeZ
			gRopeLen = Min(Sqr(dx * dx + dy * dy + dz * dz), ROPE_MAX)
			PlaySfx(sRopeAttach, 0.9)
		Case "prop"
			Local p.Prop = PropOf(e)
			If p <> Null
				gRopeMode = 2
				gRopeProp = p
				gRopeX = PickedX() : gRopeY = PickedY() : gRopeZ = PickedZ()
				WakeEntity p\ent
				PlaySfx(sRopeAttach, 0.9)
			EndIf
		Default
			; the hook bounces off plain panels: a short flash of rope to the point
			gRopeX = PickedX() : gRopeY = PickedY() : gRopeZ = PickedZ()
			ShowHintOnce("The tether only holds on amber anchor plates and on objects.")
	End Select
End Function

Global gShownPlainHint
Function ShowHintOnce(t$)
	If gShownPlainHint Then Return
	gShownPlainHint = 1
	ShowHint(t)
End Function

Function ReleaseRope()
	gRopeMode = 0
	gRopeProp = Null
End Function

Function TryGrab()
	CamForward()
	Local fx# = TFormedX(), fy# = TFormedY(), fz# = TFormedZ()
	Local e = LinePick(EntityX(gCam), EntityY(gCam), EntityZ(gCam), fx * GRAB_RANGE, fy * GRAB_RANGE, fz * GRAB_RANGE, 0.25)
	If gAuto Then DebugLog "  grab pick " + e + " " + EntityName(e) + " at " + PickedX() + " " + PickedY() + " " + PickedZ()
	If e = 0 Then Return
	If EntityName(e) <> "prop" Then Return
	Local p.Prop = PropOf(e)
	If p = Null Then Return
	If p\mass > 12
		ShowHint("Too heavy to carry. Push it, pull it with the tether, or pulse it.")
		Return
	EndIf
	If StandingOn(p) Then Return
	TakeProp(p)
End Function

Global gCarryGrace#
Function TakeProp(p.Prop)
	gCarry = p
	gCarryGrace = 0.6
	WakeEntity p\ent
	PlaySfx(sGrab, 0.7)
End Function

Function DropProp()
	If gCarry = Null Then Return
	EntityVelocity gCarry\ent, EntityVelocityX(gPlayer) * 0.5, Min(EntityVelocityY(gCarry\ent), 0), EntityVelocityZ(gPlayer) * 0.5
	gCarry = Null
	PlaySfx(sDrop, 0.6)
End Function

Function ThrowProp()
	If gCarry = Null Then Return
	CamForward()
	EntityVelocity gCarry\ent, TFormedX() * 13 + EntityVelocityX(gPlayer), TFormedY() * 13 + 2, TFormedZ() * 13 + EntityVelocityZ(gPlayer)
	gCarry = Null
	gFireFlash = 1
	PlaySfx(sRopeRelease, 0.8)
End Function

; The pulse pushes every prop in a cone in front of the player; a strong one breaks glass walls.
Function Pulse(charge#)
	CamForward()
	Local fx# = TFormedX(), fy# = TFormedY(), fz# = TFormedZ()
	Local cx# = EntityX(gCam), cy# = EntityY(gCam), cz# = EntityZ(gCam)
	Local power# = 5 + 17 * charge
	gFireFlash = 1 : gPulseFlash = 0.25 + charge * 0.5
	PlaySfx(sPulse, 0.5 + charge * 0.5)
	For p.Prop = Each Prop
		If p <> gCarry
			Local dx# = EntityX(p\ent) - cx, dy# = EntityY(p\ent) - cy, dz# = EntityZ(p\ent) - cz
			Local d# = Sqr(dx * dx + dy * dy + dz * dz)
			If d < gPulseRange And d > 0.01
				Local dot# = (dx * fx + dy * fy + dz * fz) / d
				If dot > 0.8
					Local fall# = 1 - d / (gPulseRange + 2)
					Local imp# = power * fall * p\mass
					WakeEntity p\ent
					PushEntity p\ent, (fx * 0.7 + dx / d * 0.3) * imp, (fy * 0.7 + dy / d * 0.3) * imp + p\mass * 1.5 * charge, (fz * 0.7 + dz / d * 0.3) * imp
				EndIf
			EndIf
		EndIf
	Next
	For b.Block = Each Block
		If b\broken
			Local bx# = EntityX(b\ent) - cx, by# = EntityY(b\ent) - cy, bz# = EntityZ(b\ent) - cz
			Local bd# = Sqr(bx * bx + by * by + bz * bz)
			If bd < gPulseRange And bd > 0.01 And (bx * fx + by * fy + bz * fz) / bd > 0.8
				PushEntity b\ent, fx * power * 2, fy * power * 2, fz * power * 2
			EndIf
		EndIf
	Next
	; glass in the line of the pulse
	Local e = LinePick(cx, cy, cz, fx * gPulseRange, fy * gPulseRange, fz * gPulseRange, 0.3)
	If e <> 0
		If EntityName(e) = "glass"
			If charge >= 0.55
				BreakWallNamed(WallOfBlock(e), fx * power, fy * power, fz * power)
			Else
				ShowHint("The glass held. Hold the right button longer to charge a stronger pulse.")
				PlaySfx(sImpact, 0.6)
			EndIf
		EndIf
	EndIf
End Function

; Props: impact sounds, glass broken by fast props, props lost in pits come back.
Function UpdateProps(dt#)
	For p.Prop = Each Prop
		p\sndCool = p\sndCool - dt
		Local vy# = EntityVelocityY(p\ent)
		If p\lastVY < -3 And vy > p\lastVY + 2.5 And p\sndCool <= 0
			PlaySfx(sImpact, Min(1, -p\lastVY / 10))
			p\sndCool = 0.15
		EndIf
		p\lastVY = vy
		Local sp# = Sqr(EntityVelocityX(p\ent) ^ 2 + vy * vy + EntityVelocityZ(p\ent) ^ 2)
		If sp > 7 And p\mass >= 8
			For i = 1 To CountCollisions(p\ent)
				Local c = CollisionEntity(p\ent, i)
				If c <> 0
					If EntityName(c) = "glass"
						BreakWallNamed(WallOfBlock(c), EntityVelocityX(p\ent), 2, EntityVelocityZ(p\ent))
					EndIf
				EndIf
			Next
		EndIf
		If EntityY(p\ent) < KILL_Y Then RespawnProp(p)
	Next
End Function
