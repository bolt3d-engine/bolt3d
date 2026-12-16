; bots.bb - a simple player for the empty places and for the self-tests.
;
; Each frame a bot looks at the maze as everyone sees it: it marks the tiles that a bomb will reach (Danger), then
;   1. standing in danger, it walks to the nearest safe tile;
;   2. next to a crate, or in line with another player within its flames' reach, it drops a bomb if it can still
;      walk out of that bomb's way in time;
;   3. else it walks to the nearest power-up, crate or player, along safe tiles only (with nothing else to do, towards
;      the nearest player).
; It needs only what every machine sees, so a bot can play on a machine that joined a game too.

Dim Danger(MAZE_W - 1, MAZE_H - 1)       ; 0 safe, else the frames before fire comes
Dim Dist(MAZE_W - 1, MAZE_H - 1)
Dim FirstStep(MAZE_W - 1, MAZE_H - 1)    ; the direction of the first step of the way there
Dim QX(MAZE_W * MAZE_H), QY(MAZE_W * MAZE_H)
Dim BotWait(MAX_PLAYERS)                 ; frames a bot waits before its next bomb

Function BotInput(p)
	InDir(p) = DIR_NONE
	InBomb(p) = False
	If Not PAlive(p) Then Return
	MarkDanger(-1, -1, 0)
	x = TileOf(PX(p)) : y = TileOf(PY(p))
	If BotWait(p) > 0 Then BotWait(p) = BotWait(p) - 1

	If Danger(x, y) > 0 Or Flame(x, y) > 0
		InDir(p) = WayTo(p, 1)
		Return
	EndIf

	If BotWait(p) = 0 And BombsOf(p) < PBombs(p) And BombAt(x, y) = 0 And WorthABomb(p, x, y)
		; Would a bomb here leave a way out? Mark it as if it were there and look for a safe tile near enough.
		MarkDanger(x, y, PRange(p))
		Search(p, True)
		If NearestSafe() > 0 And NearestSafe() * SUB / PSpeed(p) < FUSE - 40
			InBomb(p) = True
			BotWait(p) = Rand(20, 50)
		EndIf
		MarkDanger(-1, -1, 0)
	EndIf
	InDir(p) = WayTo(p, 2)
	; Nothing worth walking to: stand still, or now and then a step to a safe neighbour.
	If InDir(p) = DIR_NONE And Rand(1, 30) = 1 Then InDir(p) = Rand(1, 4)
	If InDir(p) <> DIR_NONE
		nx = x : ny = y
		Select InDir(p)
			Case DIR_UP : ny = y - 1
			Case DIR_DOWN : ny = y + 1
			Case DIR_LEFT : nx = x - 1
			Case DIR_RIGHT : nx = x + 1
		End Select
		If Danger(nx, ny) > 0 Or Flame(nx, ny) > 0 Then InDir(p) = DIR_NONE
	EndIf
End Function

; Marks the tiles bombs will reach, with the frames until they do. (extraX, extraY, range): one more bomb to count, as if it
; were placed there (extraX = -1: none).
Function MarkDanger(extraX, extraY, range)
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			Danger(x, y) = 0
		Next
	Next
	For b = 1 To BombCount
		MarkBlast(BX(b), BY(b), BRange(b), Larger(1, BFuse(b)))
	Next
	If extraX >= 0 Then MarkBlast(extraX, extraY, range, FUSE)
End Function

Function MarkBlast(x, y, range, fuse)
	MarkTile(x, y, fuse)
	For d = 1 To 4
		dx = 0 : dy = 0
		Select d
			Case 1 : dy = -1
			Case 2 : dy = 1
			Case 3 : dx = -1
			Case 4 : dx = 1
		End Select
		For i = 1 To range
			fx = x + dx * i : fy = y + dy * i
			If Grid(fx, fy) = T_WALL Then Exit
			MarkTile(fx, fy, fuse)
			If Grid(fx, fy) = T_CRATE Then Exit
		Next
	Next
End Function

Function MarkTile(x, y, fuse)
	If Danger(x, y) = 0 Or fuse < Danger(x, y) Then Danger(x, y) = fuse
End Function

; A breadth-first search from the player's tile over the tiles it can walk (never through fire; through danger only
; when escaping). Fills Dist (-1 out of reach) and FirstStep.
Function Search(p, escaping)
	sx = TileOf(PX(p)) : sy = TileOf(PY(p))
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			Dist(x, y) = -1
		Next
	Next
	Dist(sx, sy) = 0
	FirstStep(sx, sy) = DIR_NONE
	head = 0 : tail = 1
	QX(0) = sx : QY(0) = sy
	While head < tail
		x = QX(head) : y = QY(head)
		head = head + 1
		For d = 1 To 4
			nx = x : ny = y
			Select d
				Case DIR_UP : ny = y - 1
				Case DIR_DOWN : ny = y + 1
				Case DIR_LEFT : nx = x - 1
				Case DIR_RIGHT : nx = x + 1
			End Select
			If Dist(nx, ny) < 0 And Walkable(nx, ny, sx, sy) And Flame(nx, ny) = 0
				If escaping Or Danger(nx, ny) = 0
					Dist(nx, ny) = Dist(x, y) + 1
					If x = sx And y = sy Then FirstStep(nx, ny) = d Else FirstStep(nx, ny) = FirstStep(x, y)
					QX(tail) = nx : QY(tail) = ny
					tail = tail + 1
				EndIf
			EndIf
		Next
	Wend
End Function

Global FoundX, FoundY

; The distance to the nearest safe tile found by the last Search (0 none); FoundX and FoundY say which.
Function NearestSafe()
	best = 0
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			If Dist(x, y) > 0 And Danger(x, y) = 0
				If best = 0 Or Dist(x, y) < best Then best = Dist(x, y) : FoundX = x : FoundY = y
			EndIf
		Next
	Next
	Return best
End Function

; The direction to walk: aim 1 is the nearest safe tile, aim 2 the nearest thing worth having.
Function WayTo(p, aim)
	If aim = 1
		Search(p, True)
		If NearestSafe() = 0 Then Return DIR_NONE
		Return FirstStep(FoundX, FoundY)
	EndIf
	Search(p, False)
	best = 0 : bestScore = 0
	For y = 1 To MAZE_H - 2
		For x = 1 To MAZE_W - 2
			If Dist(x, y) > 0
				score = 0
				If Grid(x, y) = T_FLOOR And PowerUp(x, y) <> PU_NONE Then score = 30
				If score = 0 And NextToCrate(x, y) Then score = 10
				If score = 0 And EnemyInLine(p, x, y) Then score = 12
				; Nothing else to do: closer to the nearest other player is better, so a round never stalls.
				If score = 0 Then score = Larger(0, 8 - NearestEnemy(p, x, y))
				If score > 0
					score = score * 100 / (Dist(x, y) + 2)
					If score > bestScore Then bestScore = score : FoundX = x : FoundY = y : best = 1
				EndIf
			EndIf
		Next
	Next
	If best = 0 Then Return DIR_NONE
	Return FirstStep(FoundX, FoundY)
End Function

; How many tiles (along rows and columns, through anything) from (x, y) to the nearest other living player.
Function NearestEnemy(p, x, y)
	best = 99
	For q = 1 To MAX_PLAYERS
		If q <> p And PAlive(q)
			d = Abs(TileOf(PX(q)) - x) + Abs(TileOf(PY(q)) - y)
			If d < best Then best = d
		EndIf
	Next
	Return best
End Function

Function NextToCrate(x, y)
	Return Grid(x - 1, y) = T_CRATE Or Grid(x + 1, y) = T_CRATE Or Grid(x, y - 1) = T_CRATE Or Grid(x, y + 1) = T_CRATE
End Function

; True when a bomb at (x, y) would reach a crate or another player.
Function WorthABomb(p, x, y)
	If NextToCrate(x, y) Then Return True
	Return EnemyInLine(p, x, y)
End Function

; True when another living player is in line with (x, y), within p's flames and with nothing solid between.
Function EnemyInLine(p, x, y)
	For q = 1 To MAX_PLAYERS
		If q <> p And PAlive(q)
			ox = TileOf(PX(q)) : oy = TileOf(PY(q))
			If ox = x And Abs(oy - y) <= PRange(p) And ClearBetween(x, y, ox, oy) Then Return True
			If oy = y And Abs(ox - x) <= PRange(p) And ClearBetween(x, y, ox, oy) Then Return True
		EndIf
	Next
	Return False
End Function

Function ClearBetween(x1, y1, x2, y2)
	dx = Sgn(x2 - x1) : dy = Sgn(y2 - y1)
	x = x1 : y = y1
	While x <> x2 Or y <> y2
		x = x + dx : y = y + dy
		If Grid(x, y) <> T_FLOOR Then Return False
	Wend
	Return True
End Function
