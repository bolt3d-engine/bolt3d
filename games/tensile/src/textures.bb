; textures.bb - every texture of the game, drawn by the program (no image files).

Function MakeTextures()
	texPanel = TexTiles(240, 240, 242, 214, 216, 222, 2)
	texFloor = TexTiles(196, 199, 205, 168, 171, 178, 4)
	texDark = TexTiles(70, 74, 82, 52, 55, 62, 2)
	texWhite = TexFlat(255, 255, 255)
	texCrate = TexCrateFace()
	texGlass = TexGlassFace()
	texAnchor = TexAnchorFace()
	texStripe = TexStripes()
	texPlank = TexPlankFace()
	texBlock = TexBlockFace()
	texExit = TexExitFace()
End Function

; A texture of 2 x 2 tiles (one tile per world unit when the coordinates are world units / 2).
Function TexTiles(r, g, b, lr, lg, lb, gap)
	Local t = CreateTexture(256, 256, 1 + 8)
	SetBuffer TextureBuffer(t)
	Color r, g, b : Rect 0, 0, 256, 256, 1
	; slight shading inside each tile so the panels read as panels
	For ty = 0 To 1
		For tx = 0 To 1
			Color r - 6, g - 6, b - 5
			Rect tx * 128 + 10, ty * 128 + 10, 108, 108, 0
			Color Min(r + 6, 255), Min(g + 6, 255), Min(b + 6, 255)
			Rect tx * 128 + 11, ty * 128 + 11, 106, 106, 0
		Next
	Next
	Color lr, lg, lb
	For i = 0 To 1
		Rect i * 128, 0, gap, 256, 1
		Rect 0, i * 128, 256, gap, 1
	Next
	SetBuffer BackBuffer()
	Return t
End Function

Function TexFlat(r, g, b)
	Local t = CreateTexture(16, 16, 1)
	SetBuffer TextureBuffer(t)
	Color r, g, b : Rect 0, 0, 16, 16, 1
	SetBuffer BackBuffer()
	Return t
End Function

Function TexCrateFace()
	Local t = CreateTexture(128, 128, 1 + 8)
	SetBuffer TextureBuffer(t)
	Color 236, 238, 242 : Rect 0, 0, 128, 128, 1
	Color 62, 66, 74 : Rect 0, 0, 128, 10, 1 : Rect 0, 118, 128, 10, 1 : Rect 0, 0, 10, 128, 1 : Rect 118, 0, 10, 128, 1
	Color ACC_R, ACC_G, ACC_B
	Rect 10, 10, 18, 6, 1 : Rect 10, 10, 6, 18, 1
	Rect 100, 10, 18, 6, 1 : Rect 112, 10, 6, 18, 1
	Rect 10, 112, 18, 6, 1 : Rect 10, 100, 6, 18, 1
	Rect 100, 112, 18, 6, 1 : Rect 112, 100, 6, 18, 1
	Color 200, 204, 212 : Oval 44, 44, 40, 40, 0 : Oval 45, 45, 38, 38, 0
	Color ACC_R, ACC_G, ACC_B : Oval 56, 56, 16, 16, 1
	SetBuffer BackBuffer()
	Return t
End Function

Function TexGlassFace()
	Local t = CreateTexture(128, 128, 1 + 8)
	SetBuffer TextureBuffer(t)
	Color 178, 196, 210 : Rect 0, 0, 128, 128, 1
	Color 150, 168, 184 : Rect 0, 0, 128, 128, 0 : Rect 1, 1, 126, 126, 0
	Color 222, 232, 240
	SeedRnd 77
	For i = 1 To 6
		x = Rand(20, 108) : y = Rand(20, 108)
		For k = 1 To 4
			nx = x + Rand(-26, 26) : ny = y + Rand(-26, 26)
			Line x, y, nx, ny
			x = nx : y = ny
		Next
	Next
	SetBuffer BackBuffer()
	Return t
End Function

Function TexAnchorFace()
	Local t = CreateTexture(128, 128, 1 + 8)
	SetBuffer TextureBuffer(t)
	Color 40, 42, 48 : Rect 0, 0, 128, 128, 1
	Color ACC_R, ACC_G, ACC_B : Oval 14, 14, 100, 100, 1
	Color 40, 42, 48 : Oval 30, 30, 68, 68, 1
	Color ACC_R, ACC_G, ACC_B : Oval 50, 50, 28, 28, 1
	SetBuffer BackBuffer()
	Return t
End Function

Function TexStripes()
	Local t = CreateTexture(64, 64, 1 + 8)
	SetBuffer TextureBuffer(t)
	Color 40, 42, 48 : Rect 0, 0, 64, 64, 1
	Color ACC_R, ACC_G, ACC_B
	For x = -64 To 64 Step 32
		For k = 0 To 15
			Line x + k, 0, x + k + 64, 64
		Next
	Next
	SetBuffer BackBuffer()
	Return t
End Function

Function TexPlankFace()
	Local t = CreateTexture(128, 128, 1 + 8)
	SetBuffer TextureBuffer(t)
	Color 214, 218, 226 : Rect 0, 0, 128, 128, 1
	Color 180, 186, 196
	For y = 0 To 127 Step 32 : Rect 0, y, 128, 2, 1 : Next
	Color ACC_R, ACC_G, ACC_B : Rect 0, 0, 128, 6, 1 : Rect 0, 122, 128, 6, 1
	SetBuffer BackBuffer()
	Return t
End Function

Function TexBlockFace()
	Local t = CreateTexture(64, 64, 1 + 8)
	SetBuffer TextureBuffer(t)
	Color 120, 128, 142 : Rect 0, 0, 64, 64, 1
	Color 150, 158, 172 : Rect 4, 4, 56, 56, 1
	Color 96, 104, 118 : Rect 0, 0, 64, 64, 0
	SetBuffer BackBuffer()
	Return t
End Function

Function TexExitFace()
	Local t = CreateTexture(64, 256, 1 + 8)
	SetBuffer TextureBuffer(t)
	For y = 0 To 255
		f# = y / 255.0
		Color ACC_R * (0.5 + f * 0.5), ACC_G * (0.5 + f * 0.5), ACC_B * (0.5 + f * 0.5)
		Rect 0, y, 64, 1, 1
	Next
	SetBuffer BackBuffer()
	Return t
End Function
