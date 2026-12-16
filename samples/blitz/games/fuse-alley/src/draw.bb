; draw.bb - draws the match from the arrays of match.bb, the same on every machine.

; The colour of each player's place, for the scores and the name tags.
Dim PlaceR(MAX_PLAYERS), PlaceG(MAX_PLAYERS), PlaceB(MAX_PLAYERS)
PlaceR(1) = 120 : PlaceG(1) = 200 : PlaceB(1) = 90
PlaceR(2) = 110 : PlaceG(2) = 160 : PlaceB(2) = 220
PlaceR(3) = 170 : PlaceG(3) = 110 : PlaceB(3) = 230
PlaceR(4) = 240 : PlaceG(4) = 160 : PlaceB(4) = 60

Function DrawMatch()
	ClsColor 18, 20, 28
	Cls
	DrawScores()
	DrawMaze()
	DrawBombs()
	DrawFlames()
	DrawPlayers()
End Function

Function TileX(x)
	Return MAZE_X + x * TILE
End Function

Function TileY(y)
	Return MAZE_Y + y * TILE
End Function

Function DrawMaze()
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			Select Grid(x, y)
				Case T_WALL
					If x = 0 Or y = 0 Or x = MAZE_W - 1 Or y = MAZE_H - 1
						DrawImage Sheet, TileX(x), TileY(y), FR_EDGE
					Else
						DrawImage Sheet, TileX(x), TileY(y), FR_BLOCK
					EndIf
				Case T_CRATE
					DrawImage Sheet, TileX(x), TileY(y), FR_FLOOR
					DrawImage Sheet, TileX(x), TileY(y), FR_CRATE
				Default
					DrawImage Sheet, TileX(x), TileY(y), FR_FLOOR
					If PowerUp(x, y) <> PU_NONE Then DrawPowerUp(PowerUp(x, y), TileX(x), TileY(y))
			End Select
		Next
	Next
End Function

; A power-up: a round badge in its colour with its picture, gently bobbing.
Function DrawPowerUp(kind, x, y)
	bob = Sin(Frame * 6) * 2
	Select kind
		Case PU_BOMB : Color 200, 60, 60
		Case PU_FLAME : Color 230, 140, 30
		Case PU_SPEED : Color 60, 120, 220
	End Select
	Oval x + 3, y + 3 + bob, 26, 26, True
	Color 255, 255, 255
	Oval x + 3, y + 3 + bob, 26, 26, False
	Select kind
		Case PU_BOMB : DrawImage Sheet, x, y + bob, FR_PU_BOMB
		Case PU_FLAME : DrawImage Sheet, x, y + bob, FR_PU_FLAME
		Case PU_SPEED
			; Two arrows: faster.
			For i = 0 To 1
				ax = x + 9 + i * 7 : ay = y + 16 + bob
				Line ax, ay - 6, ax + 6, ay
				Line ax + 6, ay, ax, ay + 6
				Line ax + 1, ay - 6, ax + 7, ay
				Line ax + 7, ay, ax + 1, ay + 6
			Next
	End Select
End Function

Function DrawBombs()
	For b = 1 To BombCount
		; The fuse burns faster as the bang comes near.
		f = (FUSE - BFuse(b)) / 8
		If BFuse(b) < 45 Then f = (FUSE - BFuse(b)) / 3
		DrawImage Sheet, TileX(BX(b)), TileY(BY(b)), FR_BOMB + (f Mod 6)
	Next
End Function

Function DrawFlames()
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			If Flame(x, y) > 0
				fr = FR_FLAME
				Select FlameDir(x, y)
					Case 1 : fr = FR_FLAME + 4                      ; along a column
					Case 2 : fr = FR_FLAME + 1                      ; along a row
					Case 3 : fr = FR_FLAME + 5                      ; the ends: top, bottom, left, right
					Case 4 : fr = FR_FLAME + 6
					Case 5 : fr = FR_FLAME + 2
					Case 6 : fr = FR_FLAME + 3
				End Select
				DrawImage Sheet, TileX(x), TileY(y), fr
			EndIf
		Next
	Next
End Function

; The players from the top of the maze down, so a lower one stands in front.
Function DrawPlayers()
	For pass = 0 To MAZE_H * SUB Step SUB / 2
		For p = 1 To MAX_PLAYERS
			If PKind(p) <> KIND_EMPTY And PAlive(p) And PY(p) >= pass And PY(p) < pass + SUB / 2
				DrawPlayer(p)
			EndIf
		Next
	Next
End Function

Function DrawPlayer(p)
	base = FR_PLAYER + (p - 1) * 14
	stride = (PWalk(p) / 5) Mod 4
	walking = PWalk(p) > 0
	Select PFace(p)
		Case DIR_UP
			fr = 0
			If walking Then fr = Mid("8090", stride + 1, 1)
		Case DIR_LEFT
			fr = 10
			If walking Then fr = 10 + stride
		Case DIR_RIGHT
			fr = 4
			If walking Then fr = 4 + stride
		Default
			fr = 1
			If walking Then fr = Mid("1213", stride + 1, 1)
	End Select
	x = MAZE_X + PX(p) * TILE / SUB
	y = MAZE_Y + PY(p) * TILE / SUB - 6
	DrawImage Sheet, x, y, base + fr
	If p = MySlot
		; A small marker over this machine's own player.
		Color PlaceR(p), PlaceG(p), PlaceB(p)
		Rect x + 13, y - 7, 6, 4, True
		Line x + 13, y - 3, x + 16, y
		Line x + 18, y - 3, x + 16, y
	EndIf
End Function

; The bar at the top: each place's face, name and wins, and the round's clock.
Function DrawScores()
	For p = 1 To MAX_PLAYERS
		If PKind(p) <> KIND_EMPTY
			x = 6 + (p - 1) * 146
			Color 30, 34, 48
			Rect x, 6, 140, 40, True
			Color PlaceR(p), PlaceG(p), PlaceB(p)
			Rect x, 6, 140, 40, False
			DrawImage Sheet, x + 4, 10, FR_PLAYER + (p - 1) * 14 + 1
			If (Not PAlive(p)) And Phase <> PH_COUNT Then Color 110, 110, 120 Else Color 240, 240, 240
			Text x + 40, 12, Left(PName(p), 12)
			For w = 1 To WinsNeeded
				If w <= PScore(p) Then Color 255, 210, 60 Else Color 70, 74, 90
				Oval x + 40 + (w - 1) * 14, 30, 10, 10, True
			Next
		EndIf
	Next
	; The round and its clock, at the right.
	Color 150, 156, 176
	Text 612, 10, "R" + RoundNo, True, False
	If Phase = PH_PLAY Then Color 230, 232, 240 Else Color 110, 114, 130
	Text 612, 28, ClockText(ROUND_FRAMES - RoundFrame), True, False
End Function
