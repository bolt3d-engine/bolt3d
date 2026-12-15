; cart.bb - the delivery cart: a floor with a cab and a tail board welded on, two swing arms pinned under it, a wheel
; pinned to the end of each arm, and a spring from each wheel up to the cab (front) and the tail board (rear). The
; engine turns the wheels with a pair of opposite forces (a torque); in the air the same keys tilt the cart.
;
; Layout, in pixels from the floor's centre (y grows downwards):
;   floor 160 x 12 at 0,0     cab 34 x 44 at +63,-28     tail board 8 x 28 at -76,-20
;   rear arm pivot -PIVOT_X,PIVOT_Y to wheel -WHEEL_X,WHEEL_Y, the front one mirrored; wheels radius WHEEL_R

Const WHEEL_R = 24
Global SpringBase# = 4.3
Const WHEEL_X = 60, WHEEL_Y = 40, PIVOT_X = 34, PIVOT_Y = 8

; What the garage's upgrades give, by level 0 to 3.
Function ApplyUpgrades()
	Select UpEngine
		Case 0 : CartTorque = 1.00 : CartTopSpeed = 430
		Case 1 : CartTorque = 1.22 : CartTopSpeed = 500
		Case 2 : CartTorque = 1.45 : CartTopSpeed = 570
		Default : CartTorque = 1.70 : CartTopSpeed = 640
	End Select
	Select UpWheels
		Case 0 : CartGrip = 0.9
		Case 1 : CartGrip = 1.3
		Case 2 : CartGrip = 1.8
		Default : CartGrip = 2.5
	End Select
	Select UpSprings
		Case 0 : CartSpringHz = SpringBase : CartSpringDamp = 0.15
		Case 1 : CartSpringHz = SpringBase * 1.1 : CartSpringDamp = 0.35
		Case 2 : CartSpringHz = SpringBase * 1.2 : CartSpringDamp = 0.55
		Default : CartSpringHz = SpringBase * 1.3 : CartSpringDamp = 0.8
	End Select
End Function

; A point of the cart (local lx, ly) in the world, given the floor at x, y turned by a degrees.
Global CartPX#, CartPY#
Function CartPoint(x#, y#, a#, lx#, ly#)
	CartPX = x + lx * Cos(a) - ly * Sin(a)
	CartPY = y + lx * Sin(a) + ly * Cos(a)
End Function

Function MakeCart(x#, y#)
	ApplyUpgrades()
	CartFloor = CreateBody(ImgFloor, 2.0)
	PositionBody CartFloor, x, y
	CartCab = CreateBody(ImgCab, 1.5)
	PositionBody CartCab, x + 63, y - 28
	CartBack = CreateBody(ImgBack, 1.0)
	PositionBody CartBack, x - 76, y - 20
	CreateBodyWeld CartCab, CartFloor
	CreateBodyWeld CartBack, CartFloor
	BodyFriction CartFloor, 0.9 : BodyFriction CartBack, 0.6 : BodyFriction CartCab, 0.6

	; the arms: images 34 x 6 with the handle in the middle, turned to point from the pivot to the wheel
	CartArmR = MakeArm(x - PIVOT_X, y + PIVOT_Y, x - WHEEL_X, y + WHEEL_Y)
	CartArmF = MakeArm(x + PIVOT_X, y + PIVOT_Y, x + WHEEL_X, y + WHEEL_Y)
	CartPinAR = CreateBodyPin(CartArmR, CartFloor, x - PIVOT_X, y + PIVOT_Y)
	CartPinAF = CreateBodyPin(CartArmF, CartFloor, x + PIVOT_X, y + PIVOT_Y)
	Local travel# = 13
	BodyJointLimits CartPinAR, -travel, travel + 2
	BodyJointLimits CartPinAF, -travel - 2, travel

	CartWheelR = CreateBody(ImgWheel, 1.2, 1)
	PositionBody CartWheelR, x - WHEEL_X, y + WHEEL_Y
	CartWheelF = CreateBody(ImgWheel, 1.2, 1)
	PositionBody CartWheelF, x + WHEEL_X, y + WHEEL_Y
	CreateBodyPin CartWheelR, CartArmR, x - WHEEL_X, y + WHEEL_Y
	CreateBodyPin CartWheelF, CartArmF, x + WHEEL_X, y + WHEEL_Y
	BodyFriction CartWheelR, CartGrip
	BodyFriction CartWheelF, CartGrip

	; the springs, a little longer than they stand, so they hold the cart up under its load
	CartSpringR = CreateBodySpring(CartWheelR, CartBack, Dist(x - WHEEL_X, y + WHEEL_Y, x - 76, y - 20) + 3, CartSpringHz, CartSpringDamp)
	CartSpringF = CreateBodySpring(CartWheelF, CartCab, Dist(x + WHEEL_X, y + WHEEL_Y, x + 63, y - 28) + 3, CartSpringHz, CartSpringDamp)

	CartOnGround = 0 : CartAirFrames = 0 : CartUpsideFrames = 0 : CartBoost = 1.0
End Function

Function MakeArm(px#, py#, wx#, wy#)
	Local b = CreateBody(ImgArm, 0.3)
	PositionBody b, (px + wx) / 2, (py + wy) / 2
	RotateBody b, ATan2(wy - py, wx - px)
	BodyFriction b, 0.2
	Return b
End Function

Function FreeCart()
	If CartFloor = 0 Then Return
	FreeBody CartWheelR : FreeBody CartWheelF : FreeBody CartArmR : FreeBody CartArmF
	FreeBody CartCab : FreeBody CartBack : FreeBody CartFloor
	CartFloor = 0
End Function

; The cart's speed along the ground (pixels per second, + is to the right).
Function CartSpeed#()
	Return BodyVelocityX(CartFloor)
End Function

; True when a wheel touched something solid in the last update.
Function WheelTouches(w)
	Return CountBodyCollisions(w) > 0
End Function

; Drives the cart for one frame from InRight, InLeft and InBoost.
Function DriveCart()
	Local touchR = WheelTouches(CartWheelR), touchF = WheelTouches(CartWheelF)
	If touchR Or touchF
		; a hard landing after a real flight: the springs boing
		If CartAirFrames > 24 Then PlaySfx(SndBoing, 0.6)
		CartOnGround = 1 : CartAirFrames = 0
	Else
		CartOnGround = 0 : CartAirFrames = CartAirFrames + 1
	EndIf
	; a few frames off the ground are bumps, not flight
	Local flying = CartAirFrames > 6

	Local throttle# = 0
	If InRight Then throttle = throttle + 1
	If InLeft Then throttle = throttle - 1

	Local a# = BodyAngle(CartFloor)
	Local v# = CartSpeed()

	; the engine: a torque on each wheel, less as the wheel nears top speed
	Local tq# = Tweak("cart/engine-torque", 56000, 20000, 120000) * CartTorque
	; the boost: a full tank lasts boost-seconds, and fills up again in refill-seconds
	Local boosting = False
	If InBoost And CartBoost > 0.01 And throttle >= 0
		boosting = True
		CartBoost = Approach(CartBoost, 0, 1.0 / (60 * Tweak("cart/boost-seconds", 2.5, 0.5, 10)))
	ElseIf Not InBoost
		CartBoost = Approach(CartBoost, 1, 1.0 / (60 * Tweak("cart/refill-seconds", 10, 2, 30)))
	EndIf

	Local react# = DriveWheel(CartWheelR, throttle, tq) + DriveWheel(CartWheelF, throttle, tq)

	; the boost: a push along the floor, on the ground or in the air
	If boosting
		Local push# = Tweak("cart/boost-force", 2600, 0, 8000)
		ForceBody CartFloor, Cos(a) * push, Sin(a) * push
	EndIf

	; tilting. On the ground the engine's torque turns the body the other way, as a real one does: the gas lifts the
	; nose, the brake dips it. In the air the same keys tilt the cart: Right lifts the nose, Left lowers it.
	If flying
		If throttle <> 0 Then TorqueBody(CartFloor, -throttle * Tweak("cart/air-tilt", 72000, 0, 200000))
	Else
		; (the brakes' share is kept small, or a hard stop on a steep descent would flip the cart onto its nose)
		Local k# = 0.45
		If react < 0 Then k = 0.12
		TorqueBody(CartFloor, -react * k)
	EndIf
	; in the air, a little damping of the spin so a tap does not tumble the cart for ever
	If flying And throttle = 0 Then SpinBody CartFloor, BodySpin(CartFloor) * 0.985

	; upside down on the ground?
	If Abs(a) > 110 And (CountBodyCollisions(CartCab) > 0 Or CountBodyCollisions(CartFloor) > 0 Or CountBodyCollisions(CartBack) > 0)
		CartUpsideFrames = CartUpsideFrames + 1
	ElseIf Abs(a) > 140
		CartUpsideFrames = CartUpsideFrames + 1
	Else
		CartUpsideFrames = 0
	EndIf
	Return boosting
End Function

; Turns body b clockwise by torque t (force-units x pixels): two opposite forces on either side of its centre.
Function TorqueBody(b, t#)
	Local x# = BodyX(b), y# = BodyY(b)
	Local f# = t / 40.0
	ForceBody b, 0, f, x + 20, y
	ForceBody b, 0, -f, x - 20, y
End Function

Function DriveWheel(w, throttle#, tq#)
	; wheel surface speed, + when it rolls the cart to the right
	; returns the torque it gave the wheel
	Local spin# = BodySpin(w)
	Local surf# = spin * Pi / 180.0 * WHEEL_R
	Local t# = 0
	If throttle > 0
		If surf < CartTopSpeed Then t = tq * Min(1.0, (CartTopSpeed - surf) / 120.0)
	ElseIf throttle < 0
		If surf > 20
			; braking: stronger than the engine
			t = -tq * 1.6
		ElseIf surf > -CartTopSpeed * 0.45
			t = -tq * 0.7
		EndIf
	Else
		; rolling resistance
		If Abs(surf) > 5 Then t = -Sgn(surf) * tq * 0.06
	EndIf
	If t <> 0 Then TorqueBody(w, t)
	Return t
End Function

Function Min#(a#, b#)
	If a < b Then Return a
	Return b
End Function

Function Max#(a#, b#)
	If a > b Then Return a
	Return b
End Function

; Draws the cart: wheels, arms, springs, body.
Function DrawCart()
	DrawBody CartArmR : DrawBody CartArmF
	DrawSpring(BodyX(CartWheelR), BodyY(CartWheelR), BodyX(CartBack), BodyY(CartBack) + 8)
	DrawSpring(BodyX(CartWheelF), BodyY(CartWheelF), BodyX(CartCab) - 6, BodyY(CartCab) + 14)
	DrawBody CartBack
	DrawBody CartFloor
	DrawBody CartCab
	DrawBody CartWheelR : DrawBody CartWheelF
End Function

; A zigzag spring between two points (world coordinates; Origin moves them on the screen).
Function DrawSpring(x1#, y1#, x2#, y2#)
	Local dx# = x2 - x1, dy# = y2 - y1, l# = Dist(x1, y1, x2, y2)
	If l < 1 Then Return
	Local nx# = -dy / l * 6, ny# = dx / l * 6
	Local px# = x1, py# = y1
	If LvlNight Then Color 110, 110, 130 Else Color 70, 70, 80
	For i = 1 To 9
		Local t# = i / 9.0
		Local s# = 0
		If i < 9 Then s = (i Mod 2) * 2 - 1
		Local qx# = x1 + dx * t + nx * s, qy# = y1 + dy * t + ny * s
		Line px, py, qx, qy
		Line px + 1, py, qx + 1, qy
		px = qx : py = qy
	Next
End Function
