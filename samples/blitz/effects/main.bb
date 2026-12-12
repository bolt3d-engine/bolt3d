; effects - a Bolt sample (Apache 2.0 licence, like the rest of the repository).
;
; Shows: the built-in camera effects, Bolt's own commands (Blitz3D does not have them). Each effect is made once, has
; its settings changed and is attached to the camera (AddCameraEffect); the number keys switch them on and off
; (EffectEnable), one at a time. 1 glow, 2 blur, 3 colour filter, 4 depth of field, 5 wobble, 6 god rays, 7 edge
; smoothing, 0 none. Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/effects/main.bb

Graphics3D 800,600,0,2
SetBuffer BackBuffer()
AppTitle "Bolt sample: camera effects"

AmbientLight 120, 120, 130
cam = CreateCamera() : PositionEntity cam, 0, 1.5, -6 : CameraClsColor cam, 190, 205, 230
sun = CreateLight()                ; low in the sky ahead, shining towards the camera
RotateEntity sun, 12, 180, 0
ground = CreatePlane()
floorTex = LoadTexture("media/checker/checker.png")
ScaleTexture floorTex, 8, 8
EntityTexture ground, floorTex

; Two rows of dark columns going away from the camera, a bright lamp on every other one.
For z = 0 To 7
	For side = -1 To 1 Step 2
		column = CreateCylinder(12)
		ScaleEntity column, 0.25, 1.5, 0.25
		PositionEntity column, side * 1.8, 1.5, z * 3
		EntityColor column, 70, 60, 55
		If z Mod 2 = 0 Then
			lamp = CreateSphere(12)
			PositionEntity lamp, side * 1.8, 3.3, z * 3
			ScaleEntity lamp, 0.3, 0.3, 0.3
			EntityFX lamp, 1
		EndIf
	Next
Next

; Make each effect, change its settings, attach it to the camera, and switch it off for now.
Dim effect(7), title$(7)
effect(1) = CreateGlow() : GlowThreshold effect(1), 0.9 : GlowRadius effect(1), 14 : title$(1) = "glow"
effect(2) = CreateBlur() : BlurRadius effect(2), 3 : title$(2) = "blur"
effect(3) = CreateColorFilter() : ColorFilterSaturation effect(3), 0.3 : ColorFilterTint effect(3), 255, 220, 170
title$(3) = "colour filter"
effect(4) = CreateDepthOfField() : DepthOfFieldFocus effect(4), 9 : DepthOfFieldRange effect(4), 3
title$(4) = "depth of field"
effect(5) = CreateWobble() : WobbleStrength effect(5), 0.004 : title$(5) = "wobble"
effect(6) = CreateGodRays() : GodRaysLight effect(6), sun : GodRaysStrength effect(6), 0.4 : title$(6) = "god rays"
effect(7) = CreateEdgeSmoothing() : title$(7) = "edge smoothing"   ; attached last, as it should be
title$(0) = "none"
For i = 1 To 7
	AddCameraEffect cam, effect(i)
	EffectEnable effect(i), 0
Next
current = 1
EffectEnable effect(current), 1

While Not KeyHit(1)
	; Keys 1 to 7 have the scan codes 2 to 8; key 0 has 11.
	chosen = -1
	For i = 1 To 7
		If KeyHit(i + 1) Then chosen = i
	Next
	If KeyHit(11) Then chosen = 0
	If chosen >= 0 Then
		If current > 0 Then EffectEnable effect(current), 0
		current = chosen
		If current > 0 Then EffectEnable effect(current), 1
	EndIf
	t# = MilliSecs() / 1000.0
	RotateEntity cam, 0, 8 * Sin(t * 60), 0   ; look round a little, by time (whatever the frame rate)

	RenderWorld                    ; the effects run on the camera's picture; the text below is drawn after them
	Text 10, 10, "Keys 1-7: choose an effect, 0: none.  Esc: quit"
	Text 10, 30, "Now: " + title$(current)
	Flip
Wend
End
