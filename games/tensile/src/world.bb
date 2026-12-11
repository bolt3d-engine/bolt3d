; world.bb - building blocks of a chamber: panels, props, breakable walls, anchors, buttons, doors, the exit.

; A static box given by two corners; its texture is laid in world units so tiles line up across boxes.
Function BoxC(x0#, y0#, z0#, x1#, y1#, z1#, tex = 0, r = 255, g = 255, b = 255)
	Local w# = Abs(x1 - x0), h# = Abs(y1 - y0), d# = Abs(z1 - z0)
	Local cx# = (x0 + x1) / 2, cy# = (y0 + y1) / 2, cz# = (z0 + z1) / 2
	Local m = CreateCube(gLevelRoot)
	ScaleMesh m, w / 2, h / 2, d / 2
	WorldUV m, cx, cy, cz, 0.5
	PositionEntity m, cx, cy, cz
	If tex = 0 Then tex = texPanel
	EntityTexture m, tex
	EntityColor m, r, g, b
	EntityBody m, 0, 3
	EntityFriction m, 0.8
	EntityPickMode m, 2
	NameEntity m, "solid"
	Return m
End Function

; Sets the texture coordinates of a mesh from its vertices' world places (scale: texture repeats per 1/scale units).
Function WorldUV(m, ox#, oy#, oz#, scale#)
	For s = 1 To CountSurfaces(m)
		surf = GetSurface(m, s)
		For v = 0 To CountVertices(surf) - 1
			x# = VertexX(surf, v) + ox : y# = VertexY(surf, v) + oy : z# = VertexZ(surf, v) + oz
			nx# = Abs(VertexNX(surf, v)) : ny# = Abs(VertexNY(surf, v)) : nz# = Abs(VertexNZ(surf, v))
			If nx >= ny And nx >= nz
				VertexTexCoords surf, v, z * scale, -y * scale
			ElseIf ny >= nx And ny >= nz
				VertexTexCoords surf, v, x * scale, z * scale
			Else
				VertexTexCoords surf, v, x * scale, -y * scale
			EndIf
		Next
	Next
End Function

; Floor slab whose top is at y (0.5 thick).
Function FloorSlab(x0#, z0#, x1#, z1#, y# = 0)
	Return BoxC(x0, y - 0.5, z0, x1, y, z1, texFloor)
End Function

; Wall slab (white panels).
Function Wall(x0#, y0#, z0#, x1#, y1#, z1#)
	Return BoxC(x0, y0, z0, x1, y1, z1, texPanel)
End Function

; Hazard stripe trim on a pit edge (thin, flush with the floor top).
Function Stripe(x0#, z0#, x1#, z1#, y# = 0)
	Local m = BoxC(x0, y - 0.02, z0, x1, y + 0.01, z1, texStripe)
	EntityFX m, 1
	Return m
End Function

; Pit bottom: dark, far below, with a faint glow so the pit reads as dangerous.
Function PitFloor(x0#, z0#, x1#, z1#)
	Local m = BoxC(x0, KILL_Y - 3, z0, x1, KILL_Y - 2.5, z1, texDark)
	EntityColor m, 90, 70, 40
	Return m
End Function

; A ceiling light: a bright panel and a point light under it.
Function Lamp(x#, y#, z#, range# = 14, w# = 1.6)
	Local p = CreateCube(gLevelRoot)
	ScaleEntity p, w / 2, 0.04, w / 2
	PositionEntity p, x, y - 0.02, z
	EntityColor p, 238, 236, 228
	EntityFX p, 1
	EntityCastShadows p, 0
	Local l = CreateLight(2, gLevelRoot)
	PositionEntity l, x, y - 2.2, z
	LightRange l, range
	LightColor l, 72, 71, 68
	Return l
End Function

; ---- Props ----

Function NewProp.Prop(ent, kind, mass#, x#, y#, z#, yaw#, w#, h#, d#)
	Local p.Prop = New Prop
	p\ent = ent : p\kind = kind : p\mass = mass
	p\sx = x : p\sy = y : p\sz = z : p\syaw = yaw
	p\w = w : p\h = h : p\d = d
	PositionEntity ent, x, y, z
	RotateEntity ent, 0, yaw, 0
	EntityBody ent, mass, 3
	EntityFriction ent, 0.8
	EntityPickMode ent, 2
	NameEntity ent, "prop"
	Return p
End Function

Function Crate.Prop(x#, y#, z#, yaw# = 0)
	Local m = CreateCube()
	ScaleEntity m, 0.5, 0.5, 0.5
	EntityTexture m, texCrate
	Return NewProp(m, PROP_CRATE, 10, x, y, z, yaw, 1, 1, 1)
End Function

; A big crate (1.5 units): too heavy to carry, but it can be pushed, pulled and pulsed.
Function BigCrate.Prop(x#, y#, z#, yaw# = 0)
	Local m = CreateCube()
	ScaleEntity m, 0.75, 0.75, 0.75
	EntityTexture m, texCrate
	EntityColor m, 255, 236, 200
	Local p.Prop = NewProp(m, PROP_SLAB, 40, x, y, z, yaw, 1.5, 1.5, 1.5)
	Return p
End Function

Function Plank.Prop(x#, y#, z#, yaw#, length# = 4)
	Local m = CreateCube()
	ScaleEntity m, 0.45, 0.1, length / 2
	EntityTexture m, texPlank
	Return NewProp(m, PROP_PLANK, 8, x, y, z, yaw, 0.9, 0.2, length)
End Function

Function TowerBlock.Prop(x#, y#, z#, size# = 0.7)
	Local m = CreateCube()
	ScaleEntity m, size / 2, size / 2, size / 2
	EntityTexture m, texBlock
	Local p.Prop = NewProp(m, PROP_BLOCK, 3, x, y, z, 0, size, size, size)
	Return p
End Function

; A stack of blocks, n high.
Function Tower(x#, y#, z#, n, size# = 0.7)
	For i = 0 To n - 1
		TowerBlock(x, y + size / 2 + i * (size + 0.01), z, size)
	Next
End Function

Function PropOf.Prop(ent)
	For p.Prop = Each Prop
		If p\ent = ent Then Return p
	Next
	Return Null
End Function

Function RespawnProp(p.Prop)
	If gCarry = p Then gCarry = Null
	If gRopeProp = p Then ReleaseRope()
	PositionEntity p\ent, p\sx, p\sy, p\sz
	RotateEntity p\ent, 0, p\syaw, 0
	EntityVelocity p\ent, 0, 0, 0
	EntitySpin p\ent, 0, 0, 0
End Function

; ---- Breakable walls: a grid of glass blocks, static until a strong pulse or a fast prop breaks them ----

Function BreakWall(id, x0#, y0#, z0#, x1#, y1#, z1#)
	Local w.BWall = New BWall
	w\id = id : w\x = (x0 + x1) / 2 : w\y = (y0 + y1) / 2 : w\z = (z0 + z1) / 2
	Local sx# = Abs(x1 - x0), sz# = Abs(z1 - z0), sy# = Abs(y1 - y0)
	Local alongX = (sx >= sz)
	Local span# = sx : If Not alongX Then span = sz
	Local nu = Int(span / 1.0 + 0.5), nv = Int(sy / 1.0 + 0.5)
	If nu < 1 Then nu = 1
	If nv < 1 Then nv = 1
	Local cu# = span / nu, cv# = sy / nv, th# = sz : If Not alongX Then th = sx
	For u = 0 To nu - 1
		For v = 0 To nv - 1
			Local b.Block = New Block
			b\wall = id
			b\ent = CreateCube()
			If alongX
				ScaleEntity b\ent, cu / 2 - 0.01, cv / 2 - 0.01, th / 2
				PositionEntity b\ent, Min(x0, x1) + cu * (u + 0.5), Min(y0, y1) + cv * (v + 0.5), (z0 + z1) / 2
			Else
				ScaleEntity b\ent, th / 2, cv / 2 - 0.01, cu / 2 - 0.01
				PositionEntity b\ent, (x0 + x1) / 2, Min(y0, y1) + cv * (v + 0.5), Min(z0, z1) + cu * (u + 0.5)
			EndIf
			EntityTexture b\ent, texGlass
			EntityShininess b\ent, 0
			EntityBody b\ent, 0, 3
			EntityPickMode b\ent, 2
			NameEntity b\ent, "glass"
		Next
	Next
End Function

Function BreakWallNamed(id, fx#, fy#, fz#)
	For w.BWall = Each BWall
		If w\id = id And w\broken = 0
			w\broken = 1
			For b.Block = Each Block
				If b\wall = id
					b\broken = 1
					EntityBody b\ent, 2, 3
					EntityFriction b\ent, 0.6
					NameEntity b\ent, "shard"
					PushEntity b\ent, fx * 2 + Rnd(-2, 2), fy * 2 + Rnd(0, 3), fz * 2 + Rnd(-2, 2)
					TwistEntity b\ent, Rnd(-60, 60), Rnd(-60, 60), Rnd(-60, 60)
				EndIf
			Next
			PlaySfx(sBreak, 1.0)
		EndIf
	Next
End Function

Function WallOfBlock(ent)
	For b.Block = Each Block
		If b\ent = ent Then Return b\wall
	Next
	Return 0
End Function

; Broken shards fade away after a while so they never pile up.
Function UpdateShards(dt#)
	For b.Block = Each Block
		If b\broken
			b\t = b\t + dt
			If b\t > 6
				f# = 1 - (b\t - 6) / 1.5
				If f <= 0
					FreeEntity b\ent
					Delete b
				Else
					EntityAlpha b\ent, f
				EndIf
			ElseIf EntityY(b\ent) < KILL_Y
				FreeEntity b\ent
				Delete b
			EndIf
		EndIf
	Next
End Function

; ---- Anchors: the only surfaces the tether holds on ----
; (nx, ny, nz) is the direction the plate faces (out of the wall or down from the ceiling).
Function Anchor(x#, y#, z#, nx#, ny#, nz#)
	Local a = CreateCube(gLevelRoot)
	ScaleMesh a, 0.42, 0.42, 0.04
	EntityTexture a, texAnchor
	EntityFX a, 1
	PositionEntity a, x + nx * 0.03, y + ny * 0.03, z + nz * 0.03
	AlignToVector a, nx, ny, nz, 3
	EntityPickMode a, 2
	NameEntity a, "anchor"
	EntityCastShadows a, 0
	Return a
End Function

; ---- Buttons and doors ----

Function FloorButton(x#, y#, z#, door)
	Local b.Button = New Button
	b\x = x : b\y = y : b\z = z : b\door = door
	b\ring = CreateCylinder(24, True, gLevelRoot)
	ScaleEntity b\ring, 0.95, 0.06, 0.95
	PositionEntity b\ring, x, y + 0.06, z
	EntityColor b\ring, 60, 64, 72
	EntityBody b\ring, 0, 3
	EntityPickMode b\ring, 2
	NameEntity b\ring, "solid"
	b\ent = CreateCylinder(24, True, gLevelRoot)
	ScaleEntity b\ent, 0.75, 0.06, 0.75
	PositionEntity b\ent, x, y + 0.16, z
	EntityColor b\ent, ACC_R, ACC_G, ACC_B
	EntityFX b\ent, 1
	For d.Door = Each Door
		If d\id = door Then d\need = d\need + 1
	Next
End Function

; A sliding door: a thick panel that sinks into the floor when all its buttons are held down.
Function SlideDoor(id, x0#, y0#, z0#, x1#, y1#, z1#)
	Local d.Door = New Door
	d\id = id
	d\ent = BoxC(x0, y0, z0, x1, y1, z1, texDark)
	EntityColor d\ent, 255, 255, 255
	d\x = (x0 + x1) / 2 : d\y = (y0 + y1) / 2 : d\z = (z0 + z1) / 2 : d\h = Abs(y1 - y0)
	; a lit strip across the door
	Local s = CreateCube(d\ent)
	ScaleEntity s, Abs(x1 - x0) / 2 + 0.01, 0.06, Abs(z1 - z0) / 2 + 0.01
	PositionEntity s, 0, 0.4, 0
	EntityColor s, ACC_R, ACC_G, ACC_B
	EntityFX s, 1
	For b.Button = Each Button
		If b\door = id Then d\need = d\need + 1
	Next
	Return d\ent
End Function

Function UpdateButtons(dt#)
	For b.Button = Each Button
		b\pressed = 0
		For p.Prop = Each Prop
			If p\kind <> PROP_BLOCK Or p\mass > 0
				dx# = EntityX(p\ent) - b\x : dz# = EntityZ(p\ent) - b\z : dy# = EntityY(p\ent) - b\y
				If dx * dx + dz * dz < 0.95 * 0.95 And dy > -0.2 And dy < 1.6 Then b\pressed = 1
			EndIf
		Next
		If gPlayer
			dx# = EntityX(gPlayer) - b\x : dz# = EntityZ(gPlayer) - b\z : dy# = EntityY(gPlayer) - b\y
			If dx * dx + dz * dz < 0.9 * 0.9 And dy > 0 And dy < 1.6 Then b\pressed = 1
		EndIf
		If b\pressed
			PositionEntity b\ent, b\x, b\y + 0.09, b\z
			EntityColor b\ent, 120, 255, 140
		Else
			PositionEntity b\ent, b\x, b\y + 0.16, b\z
			EntityColor b\ent, ACC_R, ACC_G, ACC_B
		EndIf
		If b\pressed <> b\wasPressed Then PlaySfx(sButton, 0.8)
		b\wasPressed = b\pressed
	Next
	For d.Door = Each Door
		n = 0
		For b.Button = Each Button
			If b\door = d\id And b\pressed Then n = n + 1
		Next
		wasOpen = d\open
		d\open = (n >= d\need And d\need > 0)
		If d\open <> wasOpen Then PlaySfx(sDoor, 0.9)
		If d\open
			d\t = Min(d\t + dt * 1.2, 1)
		Else
			d\t = Max(d\t - dt * 1.2, 0)
		EndIf
		PositionEntity d\ent, d\x, d\y - d\h * d\t * 1.02, d\z
	Next
End Function

Function DoorOpen(id)
	For d.Door = Each Door
		If d\id = id Then Return d\t > 0.9
	Next
	Return 1
End Function

; ---- The exit: a lit pad in an alcove; standing on it ends the level ----
Function ExitPad(x#, y#, z#)
	gExitX = x : gExitY = y : gExitZ = z
	Local pad = CreateCylinder(32, True, gLevelRoot)
	ScaleEntity pad, 1.1, 0.05, 1.1
	PositionEntity pad, x, y + 0.05, z
	EntityColor pad, ACC_R, ACC_G, ACC_B
	EntityFX pad, 1
	Local beam = CreateCylinder(32, False, gLevelRoot)
	ScaleEntity beam, 1.0, 1.6, 1.0
	PositionEntity beam, x, y + 1.65, z
	EntityTexture beam, texExit
	EntityFX beam, 1 + 16
	EntityBlend beam, 1
	EntityAlpha beam, 0.32
	EntityColor beam, ACC_R, ACC_G, ACC_B
	EntityCastShadows beam, 0
	EntityPickMode beam, 0
	Local l = CreateLight(2, gLevelRoot)
	PositionEntity l, x, y + 1.5, z
	LightRange l, 5
	LightColor l, ACC_R * 0.5, ACC_G * 0.5, ACC_B * 0.5
End Function

Function AddHint(x#, y#, z#, r#, txt$)
	Local h.Hint = New Hint
	h\x = x : h\y = y : h\z = z : h\r = r : h\txt = txt
End Function

Function AddCheck(x#, y#, z#, r#, yaw#)
	Local c.Check = New Check
	c\x = x : c\y = y : c\z = z : c\r = r : c\yaw = yaw
End Function

Function UpdateZones(dt#)
	px# = EntityX(gPlayer) : py# = EntityY(gPlayer) : pz# = EntityZ(gPlayer)
	For h.Hint = Each Hint
		If Not h\shown
			dx# = px - h\x : dz# = pz - h\z
			If dx * dx + dz * dz < h\r * h\r And Abs(py - h\y) < 3
				h\shown = 1
				ShowHint(h\txt)
			EndIf
		EndIf
	Next
	For c.Check = Each Check
		If Not c\taken
			dx# = px - c\x : dz# = pz - c\z
			If dx * dx + dz * dz < c\r * c\r And Abs(py - c\y) < 2.5
				c\taken = 1
				gSpawnX = c\x : gSpawnY = c\y : gSpawnZ = c\z : gSpawnYaw = c\yaw
			EndIf
		EndIf
	Next
	gHintTimer = gHintTimer - dt
End Function

Function ShowHint(txt$)
	If gHints = 0 Then Return
	gHintText = txt
	gHintTimer = 7
End Function

; Frees everything of the level.
Function ClearLevel()
	ReleaseRope()
	gCarry = Null
	For p.Prop = Each Prop : FreeEntity p\ent : Delete p : Next
	For b.Block = Each Block : FreeEntity b\ent : Delete b : Next
	Delete Each BWall
	Delete Each Button
	Delete Each Door
	Delete Each Hint
	Delete Each Check
	For m.Mover = Each Mover : Delete m : Next
	If gPlayer Then FreeEntity gPlayer : gPlayer = 0
	If gLevelRoot Then FreeEntity gLevelRoot : gLevelRoot = 0
	gHintText = "" : gHintTimer = 0
End Function
