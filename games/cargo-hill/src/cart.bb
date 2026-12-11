; cart.bb - the delivery cart: a floor with a cab and a tail board welded on, two swing arms pinned under it, a wheel
; pinned to the end of each arm, and a spring from each wheel up to the cab (front) and the tail board (rear). The
; engine turns the wheels with a pair of opposite forces (a torque); in the air the same keys tilt the cart.
;
; Layout, in pixels from the floor's centre (y grows downwards):
;   floor 160 x 12 at 0,0     cab 34 x 44 at +63,-28     tail board 8 x 28 at -76,-20
;   rear arm pivot -40,8 to wheel -62,32      front arm pivot +40,8 to wheel +62,32      wheels radius 18

Const WHEEL_R = 18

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
		Case 0 : CartSpringHz = 3.2 : CartSpringDamp = 0.35
		Case 1 : CartSpringHz = 3.8 : CartSpringDamp = 0.50
		Case 2 : CartSpringHz = 4.4 : CartSpringDamp = 0.65
		Default : CartSpringHz = 5.0 : CartSpringDamp = 0.80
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
	CartFloor = CreateBody(ImgFloor, 3.0)
	PositionBody CartFloor, x, y
	CartCab = CreateBody(ImgCab, 1.0)
	PositionBody CartCab, x + 63, y - 28
	CartBack = CreateBody(ImgBack, 0.3)
	PositionBody CartBack, x - 76, y - 20
	CreateBodyWeld CartCab, CartFloor
	CreateBodyWeld CartBack, CartFloor
	BodyFriction CartFloor, 0.9 : BodyFriction CartBack, 0.6 : BodyFriction CartCab, 0.6

	; the arms: images 34 x 6 with the handle in the middle, turned to point from the pivot to the wheel
	CartArmR = MakeArm(x - 40, y + 8, x - 62, y + 32)
	CartArmF = MakeArm(x + 40, y + 8, x + 62, y + 32)
	CartPinAR = CreateBodyPin(CartArmR, CartFloor, x - 40, y + 8)
	CartPinAF = CreateBodyPin(CartArmF, CartFloor, x + 40, y + 8)
	BodyJointLimits CartPinAR, -14, 16
	BodyJointLimits CartPinAF, -16, 14

	CartWheelR = CreateBody(ImgWheel, 0.8, 1)
	PositionBody CartWheelR, x - 62, y + 32
	CartWheelF = CreateBody(ImgWheel, 0.8, 1)
	PositionBody CartWheelF, x + 62, y + 32
	CreateBodyPin CartWheelR, CartArmR, x - 62, y + 32
	CreateBodyPin CartWheelF, CartArmF, x + 62, y + 32
	BodyFriction CartWheelR, CartGrip
	BodyFriction CartWheelF, CartGrip

	; the springs, a little longer than they stand, so they hold the cart up under its load
	CartSpringR = CreateBodySpring(CartWheelR, CartBack, Dist(x - 62, y + 32, x - 76, y - 20) + 7, CartSpringHz, CartSpringDamp)
	CartSpringF = CreateBodySpring(CartWheelF, CartCab, Dist(x + 62, y + 32, x + 63, y - 28) + 7, CartSpringHz, CartSpringDamp)

	CartOnGround = 0 : CartAirFrames = 0 : CartUpsideFrames = 0 : CartBoost = 1.0
End Function

Function MakeArm(px#, py#, wx#, wy#)
	Local b = CreateBody(ImgArm, 0.3)
	PositionBody b, (px + wx) / 2, (py + wy) / 2
	RotateBody b, ATan2(wy - py, wx - px)
	BodyFriction b, 0.2
	Return b
End Function

Function Dist#(x1#, y1#, x2#, y2#)
	Return Sqr((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1))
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
	Local tq# = 20000.0 * CartTorque
	Local boosting = False
	If InBoost And CartBoost > 0.01 And throttle >= 0
		boosting = True
		CartBoost = CartBoost - 1.0 / 150.0
		If CartBoost < 0 Then CartBoost = 0
	ElseIf Not InBoost
		CartBoost = CartBoost + 1.0 / 600.0
		If CartBoost > 1 Then CartBoost = 1
	EndIf

	DriveWheel(CartWheelR, throttle, tq)
	DriveWheel(CartWheelF, throttle, tq)

	; the boost: a push along the floor, on the ground or in the air
	If boosting
		ForceBody CartFloor, Cos(a) * 2600, Sin(a) * 2600
	EndIf

	; tilting: strong in the air, a little on the ground (lets the driver lift the nose on a climb)
	Local tilt# = 0
	If flying
		tilt = 2500.0
	Else
		tilt = 250.0
	EndIf
	If throttle <> 0 Then TorqueBody(CartFloor, throttle * tilt * 40.0)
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
	Local spin# = BodySpin(w)
	Local surf# = spin * Pi / 180.0 * WHEEL_R
	If throttle > 0
		If surf < CartTopSpeed
			TorqueBody(w, tq * Min(1.0, (CartTopSpeed - surf) / 120.0))
		EndIf
	ElseIf throttle < 0
		If surf > 20
			; braking: stronger than the engine
			TorqueBody(w, -tq * 1.6)
		ElseIf surf > -CartTopSpeed * 0.45
			TorqueBody(w, -tq * 0.7)
		EndIf
	Else
		; rolling resistance
		If Abs(surf) > 5 Then TorqueBody(w, -Sgn(surf) * tq * 0.06)
	EndIf
End Function

Function Min#(a#, b#)
	If a < b Then Return a
	Return b
End Function

Function Max#(a#, b#)
	If a > b Then Return a
	Return b
End Function

Function Clamp#(v#, lo#, hi#)
	If v < lo Then Return lo
	If v > hi Then Return hi
	Return v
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
	Local dx# = x2 - x1, dy# = y2 - y1, l# = Sqr(dx * dx + dy * dy)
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
