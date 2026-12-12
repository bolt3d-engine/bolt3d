; mesh - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: meshes built by hand. On the left a pyramid: CreateMesh, CreateSurface, AddVertex and AddTriangle, with a colour
; for every corner (VertexColor) and a normal for every vertex (VertexNormal) that points straight out of its face. On the
; right a flag of 15 x 15 vertices whose heights are changed every frame (VertexCoords) and whose colours follow the
; height; UpdateNormals works out new normals each time so the light follows the ripples.
; Keys: Space stops the ripples; W wireframe; C vertex colours on and off; F flat shading on and off; Esc quits.
; No files needed.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/mesh/main.bb

Graphics3D 800, 600, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt mesh example"

Const KEY_ESC = 1, KEY_W = 17, KEY_C = 46, KEY_F = 33, KEY_SPACE = 57
Const N = 15                                  ; the flag has N x N vertices

AmbientLight 50, 50, 60
cam = CreateCamera()
PositionEntity cam, 0, 3.2, -7.5
RotateEntity cam, 22, 0, 0
CameraClsColor cam, 20, 30, 60
sun = CreateLight()                           ; a light from the left and above
RotateEntity sun, 45, 50, 0

; Adds one triangle to a surface as three new vertices. The vertices carry colours (whole numbers, red * 65536 +
; green * 256 + blue) and the normal of the triangle. A triangle is seen from the front when its corners go clockwise;
; the program checks that the normal points away from the pyramid's middle, and swaps two corners if it does not.
Function AddFace(s, x1#, y1#, z1#, c1, x2#, y2#, z2#, c2, x3#, y3#, z3#, c3)
	; The normal is the cross product of two sides of the triangle.
	ax# = x2 - x1 : ay# = y2 - y1 : az# = z2 - z1
	bx# = x3 - x1 : by# = y3 - y1 : bz# = z3 - z1
	nx# = ay * bz - az * by
	ny# = az * bx - ax * bz
	nz# = ax * by - ay * bx
	; Away from the middle of the pyramid, which is at (0, 0.4, 0)?
	If nx * ((x1 + x2 + x3) / 3) + ny * ((y1 + y2 + y3) / 3 - 0.4) + nz * ((z1 + z2 + z3) / 3) < 0
		nx = -nx : ny = -ny : nz = -nz
		; Swap the second and third corners.
		t# = x2 : x2 = x3 : x3 = t : t = y2 : y2 = y3 : y3 = t : t = z2 : z2 = z3 : z3 = t
		c = c2 : c2 = c3 : c3 = c
	EndIf
	length# = Sqr(nx * nx + ny * ny + nz * nz)
	nx = nx / length : ny = ny / length : nz = nz / length
	v1 = AddVertex(s, x1, y1, z1)
	v2 = AddVertex(s, x2, y2, z2)
	v3 = AddVertex(s, x3, y3, z3)
	VertexNormal s, v1, nx, ny, nz
	VertexNormal s, v2, nx, ny, nz
	VertexNormal s, v3, nx, ny, nz
	VertexColor s, v1, (c1 Shr 16) And 255, (c1 Shr 8) And 255, c1 And 255
	VertexColor s, v2, (c2 Shr 16) And 255, (c2 Shr 8) And 255, c2 And 255
	VertexColor s, v3, (c3 Shr 16) And 255, (c3 Shr 8) And 255, c3 And 255
	AddTriangle s, v1, v2, v3
End Function

; The pyramid: an apex, four base corners, four sides and a base of two triangles. Each corner has its own colour.
pyramid = CreateMesh()
ps = CreateSurface(pyramid)
Const APEX = $FFFFFF, RED = $FF3030, GREEN = $30FF30, BLUE = $3030FF, YELLOW = $FFE030
AddFace ps, 0, 1.4, 0, APEX, 1, 0, -1, RED, -1, 0, -1, GREEN        ; the side facing us
AddFace ps, 0, 1.4, 0, APEX, 1, 0, 1, BLUE, 1, 0, -1, RED           ; the right side
AddFace ps, 0, 1.4, 0, APEX, -1, 0, 1, YELLOW, 1, 0, 1, BLUE        ; the back
AddFace ps, 0, 1.4, 0, APEX, -1, 0, -1, GREEN, -1, 0, 1, YELLOW     ; the left side
AddFace ps, -1, 0, -1, GREEN, 1, 0, -1, RED, 1, 0, 1, BLUE          ; the base, two triangles
AddFace ps, -1, 0, -1, GREEN, 1, 0, 1, BLUE, -1, 0, 1, YELLOW
PositionEntity pyramid, -3.5, 0, 0
EntityFX pyramid, 2                           ; use the vertex colours

; The flag: a grid of vertices, two triangles for each square of the grid. Its heights are set in the loop.
flag = CreateMesh()
fs = CreateSurface(flag)
For j = 0 To N - 1
	For i = 0 To N - 1
		AddVertex fs, (i - N / 2) * 0.35, 0, (j - N / 2) * 0.35, i / (N - 1.0), j / (N - 1.0)
	Next
Next
For j = 0 To N - 2
	For i = 0 To N - 2
		a = j * N + i : b = (j + 1) * N + i : c = j * N + i + 1 : d = (j + 1) * N + i + 1
		AddTriangle fs, a, b, c              ; both triangles go clockwise seen from above
		AddTriangle fs, d, c, b
	Next
Next
PositionEntity flag, 3.5, 1, 0
EntityFX flag, 2 + 16                        ; vertex colours, and both sides drawn

running = True
colours = True : flat = False : wire = False
t# = 0

While Not KeyHit(KEY_ESC)
	If KeyHit(KEY_SPACE) Then running = Not running
	If KeyHit(KEY_W) Then wire = Not wire : WireFrame wire
	If KeyHit(KEY_C) Then colours = Not colours
	If KeyHit(KEY_F) Then flat = Not flat

	; The effects number is the sum of what is on: 2 vertex colours, 4 flat shading, 16 both sides.
	fx = 0
	If colours Then fx = fx + 2
	If flat Then fx = fx + 4
	EntityFX pyramid, fx
	EntityFX flag, fx + 16

	If running
		t = t + 0.04
		TurnEntity pyramid, 0, 1.2, 0
		For j = 0 To N - 1
			For i = 0 To N - 1
				h# = Sin((i * 30 + t * 120)) * 0.35 * (i / (N - 1.0)) + Cos((j * 40 + t * 90)) * 0.15
				VertexCoords fs, j * N + i, (i - N / 2) * 0.35, h, (j - N / 2) * 0.35
				; Higher is lighter: blue in the troughs, white on the crests.
				g = 130 + h * 250
				If g < 0 Then g = 0
				If g > 255 Then g = 255
				VertexColor fs, j * N + i, g * 0.6, g * 0.85, 255
			Next
		Next
		UpdateNormals flag
	EndIf

	RenderWorld
	Color 255, 255, 255
	Text 20, 12, "Meshes built by hand"
	Text 20, 32, "Space: ripples on / off   W: wireframe   C: colours (" + colours + ")   F: flat shading (" + flat + ")   Esc: quit"
	Text 20, 52, "Pyramid: " + CountSurfaces(pyramid) + " surface, " + CountVertices(ps) + " vertices, " + CountTriangles(ps) + " triangles."
	Text 20, 72, "Flag: " + CountSurfaces(flag) + " surface, " + CountVertices(fs) + " vertices, " + CountTriangles(fs) + " triangles."
	Flip
Wend
End
