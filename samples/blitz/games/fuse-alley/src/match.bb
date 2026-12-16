; match.bb - the rules: the maze, the players, bombs, flames and power-ups, one step per frame.
;
; Only the machine that runs the match steps it: the host of a network game, or this machine in practice. The other
; machines receive the result of every step (net.bb) into these same arrays and draw them, so every screen shows the
; same match.
;
; Positions are in sub-tiles: SUB to a tile, 0 the middle of tile 0. A player stands on the tile whose middle is
; nearest. Players move along the rows and columns: a turn waits until the player is lined up, and the game lines
; them up by itself when a corridor opens beside them.

Const SUB = 48
Const MAX_PLAYERS = 4
Const MAX_BOMBS = 32
Const FUSE = 150                 ; frames from placing to the bang
Const FLAME_TIME = 36            ; frames a flame burns
Const START_SPEED = 3            ; sub-tiles a frame; each speed-up adds 1
Const MAX_SPEED = 6
Const MAX_BOMBS_EACH = 8
Const MAX_RANGE = 8
Const ROUND_FRAMES = 7200        ; two minutes, then the round is a draw

; Tiles.
Const T_FLOOR = 0
Const T_WALL = 1
Const T_CRATE = 2

; Power-ups (in a crate until it breaks).
Const PU_NONE = 0
Const PU_BOMB = 1
Const PU_FLAME = 2
Const PU_SPEED = 3

; Directions.
Const DIR_NONE = 0
Const DIR_UP = 1
Const DIR_DOWN = 2
Const DIR_LEFT = 3
Const DIR_RIGHT = 4

; What the players are.
Const KIND_EMPTY = 0
Const KIND_LOCAL = 1             ; plays on this machine, with the keys
Const KIND_REMOTE = 2            ; plays on another machine of the network game
Const KIND_BOT = 3               ; played by this machine (bots.bb)

; The phases of a round.
Const PH_COUNT = 1               ; "Round 2", "3, 2, 1"
Const PH_PLAY = 2
Const PH_OVER = 3                ; the round's result
Const PH_MATCH = 4               ; the match's result
Const COUNT_FRAMES = 150
Const OVER_FRAMES = 180

Dim Grid(MAZE_W - 1, MAZE_H - 1)        ; T_FLOOR, T_WALL or T_CRATE
Dim PowerUp(MAZE_W - 1, MAZE_H - 1)     ; hidden in a crate, or lying on the floor once it broke
Dim Flame(MAZE_W - 1, MAZE_H - 1)       ; frames left to burn
Dim FlameDir(MAZE_W - 1, MAZE_H - 1)    ; the piece to draw: 0 the middle, 1 along a column, 2 along a row, 3 to 6 the
                                        ; end of a flame going up, down, left, right

Dim PKind(MAX_PLAYERS), PName$(MAX_PLAYERS), PNet(MAX_PLAYERS), PScore(MAX_PLAYERS)
Dim PX(MAX_PLAYERS), PY(MAX_PLAYERS), PAlive(MAX_PLAYERS), PFace(MAX_PLAYERS), PWalk(MAX_PLAYERS)
Dim PBombs(MAX_PLAYERS), PRange(MAX_PLAYERS), PSpeed(MAX_PLAYERS), POutAt(MAX_PLAYERS)
; This frame's input of each player: a direction, and whether the bomb key was pressed.
Dim InDir(MAX_PLAYERS), InBomb(MAX_PLAYERS)

Dim BX(MAX_BOMBS), BY(MAX_BOMBS), BOwner(MAX_BOMBS), BFuse(MAX_BOMBS), BRange(MAX_BOMBS)
Global BombCount

Global MazeNo, RoundNo, WinsNeeded, Phase, PhaseFrame, RoundFrame, RoundWinner, MatchWinner, RoundSeed
Global CratesBroken, CurrentMaze

; Sets up a match: scores to 0, round 1 in the maze chosen.
Function NewMatch(maze, wins)
	MazeNo = maze
	WinsNeeded = wins
	RoundNo = 0
	MatchWinner = 0
	For p = 1 To MAX_PLAYERS
		PScore(p) = 0
	Next
	NewRound()
End Function

; Builds the maze for the next round from its rows and the round's seed, and puts the players on their starts.
Function NewRound()
	RoundNo = RoundNo + 1
	SeedRnd RoundSeed + RoundNo * 7919
	maze = ((MazeNo - 1 + RoundNo - 1) Mod MazeCount) + 1
	For y = 0 To MAZE_H - 1
		row$ = MazeRow(maze, y)
		For x = 0 To MAZE_W - 1
			c$ = Mid(row, x + 1, 1)
			Grid(x, y) = T_FLOOR
			PowerUp(x, y) = PU_NONE
			Flame(x, y) = 0
			Select c
				Case "#" : Grid(x, y) = T_WALL
				Case "+" : Grid(x, y) = T_CRATE
				Case "?" : If Rand(1, 5) > 1 Then Grid(x, y) = T_CRATE
				Case "1", "2", "3", "4"
					p = Int(c)
					PX(p) = x * SUB : PY(p) = y * SUB
			End Select
			If Grid(x, y) = T_CRATE
				r = Rand(1, 100)
				If r <= 12
					PowerUp(x, y) = PU_BOMB
				ElseIf r <= 24
					PowerUp(x, y) = PU_FLAME
				ElseIf r <= 31
					PowerUp(x, y) = PU_SPEED
				EndIf
			EndIf
		Next
	Next
	CurrentMaze = maze
	For p = 1 To MAX_PLAYERS
		PAlive(p) = (PKind(p) <> KIND_EMPTY)
		PFace(p) = DIR_DOWN
		PWalk(p) = 0
		PBombs(p) = 1
		PRange(p) = 2
		PSpeed(p) = START_SPEED
		POutAt(p) = 0
		InDir(p) = DIR_NONE : InBomb(p) = False
	Next
	BombCount = 0
	CratesBroken = 0
	RoundWinner = 0
	RoundFrame = 0
	Phase = PH_COUNT
	PhaseFrame = 0
End Function


Function TileOf(at)
	Return (at + SUB / 2) / SUB
End Function

; True when a player may walk onto tile (x, y). A bomb blocks, except the one the player stands on.
Function Walkable(x, y, standX, standY)
	If x < 0 Or y < 0 Or x >= MAZE_W Or y >= MAZE_H Then Return False
	If Grid(x, y) <> T_FLOOR Then Return False
	If x = standX And y = standY Then Return True
	Return BombAt(x, y) = 0
End Function

Function BombAt(x, y)
	For b = 1 To BombCount
		If BX(b) = x And BY(b) = y Then Return b
	Next
	Return 0
End Function

Function AliveCount()
	n = 0
	For p = 1 To MAX_PLAYERS
		If PAlive(p) Then n = n + 1
	Next
	Return n
End Function

Function PlayerCount()
	n = 0
	For p = 1 To MAX_PLAYERS
		If PKind(p) <> KIND_EMPTY Then n = n + 1
	Next
	Return n
End Function

; One frame of the match, with this frame's InDir and InBomb.
Function StepMatch()
	PhaseFrame = PhaseFrame + 1
	Select Phase
		Case PH_COUNT
			If PhaseFrame >= COUNT_FRAMES Then Phase = PH_PLAY : PhaseFrame = 0
		Case PH_PLAY
			StepPlay()
		Case PH_OVER
			BurnFlames()
			If PhaseFrame >= OVER_FRAMES
				If MatchWinner > 0
					Phase = PH_MATCH
					PhaseFrame = 0
				Else
					NewRound()
				EndIf
			EndIf
	End Select
End Function

Function StepPlay()
	RoundFrame = RoundFrame + 1
	For p = 1 To MAX_PLAYERS
		If PAlive(p)
			; The bomb goes where the player stood when the key was pressed, before this frame's step.
			If InBomb(p) Then PlaceBomb(p)
			MovePlayer(p, InDir(p))
			x = TileOf(PX(p)) : y = TileOf(PY(p))
			If PowerUp(x, y) <> PU_NONE And Grid(x, y) = T_FLOOR Then TakePowerUp(p, x, y)
		EndIf
		InBomb(p) = False
	Next

	For b = 1 To BombCount
		BFuse(b) = BFuse(b) - 1
	Next
	; A bang sets off every bomb its flames reach, in the same frame.
	Repeat
		lit = 0
		For b = 1 To BombCount
			If BFuse(b) <= 0 Then lit = b : Exit
		Next
		If lit = 0 Then Exit
		Explode(lit)
	Forever
	BurnFlames()

	For p = 1 To MAX_PLAYERS
		If PAlive(p)
			If Flame(TileOf(PX(p)), TileOf(PY(p))) > 0
				PAlive(p) = False
				POutAt(p) = RoundFrame
			EndIf
		EndIf
	Next

	; One player left (or none, when the last two went in the same bang), or the time is up: the round is over.
	If AliveCount() <= 1 Or RoundFrame >= ROUND_FRAMES
		RoundWinner = 0
		If AliveCount() = 1
			For p = 1 To MAX_PLAYERS
				If PAlive(p) Then RoundWinner = p
			Next
			PScore(RoundWinner) = PScore(RoundWinner) + 1
			If PScore(RoundWinner) >= WinsNeeded Then MatchWinner = RoundWinner
		EndIf
		; After 2 x wins + 1 rounds the most wins takes the match, unless two share the most.
		If MatchWinner = 0 And RoundNo >= WinsNeeded * 2 + 1
			best = 0 : shared = False
			For p = 1 To MAX_PLAYERS
				If PScore(p) > PScore(best) Or best = 0
					best = p : shared = False
				ElseIf PScore(p) = PScore(best)
					shared = True
				EndIf
			Next
			If (Not shared) And PScore(best) > 0 Then MatchWinner = best
		EndIf
		Phase = PH_OVER
		PhaseFrame = 0
	EndIf
End Function

Function BurnFlames()
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			If Flame(x, y) > 0 Then Flame(x, y) = Flame(x, y) - 1
		Next
	Next
End Function

; Moves a player one frame in a direction: a sub-tile at a time, lining up across the way first.
Function MovePlayer(p, d)
	If d = DIR_NONE
		PWalk(p) = 0
		Return
	EndIf
	PFace(p) = d
	dx = 0 : dy = 0
	Select d
		Case DIR_UP : dy = -1
		Case DIR_DOWN : dy = 1
		Case DIR_LEFT : dx = -1
		Case DIR_RIGHT : dx = 1
	End Select
	moved = False
	For s = 1 To PSpeed(p)
		tx = TileOf(PX(p)) : ty = TileOf(PY(p))
		If dx <> 0
			across = PY(p) - ty * SUB
			ahead = Walkable(tx + dx, ty, tx, ty)
			If ahead And across <> 0
				PY(p) = PY(p) - Sgn(across) : moved = True
			ElseIf ahead Or (PX(p) - tx * SUB) * dx < 0
				PX(p) = PX(p) + dx : moved = True
			Else
				; Blocked ahead: slide round a corner when the next row has the way open.
				If across <> 0 And Walkable(tx + dx, ty + Sgn(across), tx, ty) And Walkable(tx, ty + Sgn(across), tx, ty)
					PY(p) = PY(p) + Sgn(across) : moved = True
				EndIf
			EndIf
		Else
			across = PX(p) - tx * SUB
			ahead = Walkable(tx, ty + dy, tx, ty)
			If ahead And across <> 0
				PX(p) = PX(p) - Sgn(across) : moved = True
			ElseIf ahead Or (PY(p) - ty * SUB) * dy < 0
				PY(p) = PY(p) + dy : moved = True
			Else
				If across <> 0 And Walkable(tx + Sgn(across), ty + dy, tx, ty) And Walkable(tx + Sgn(across), ty, tx, ty)
					PX(p) = PX(p) + Sgn(across) : moved = True
				EndIf
			EndIf
		EndIf
	Next
	If moved Then PWalk(p) = PWalk(p) + 1 Else PWalk(p) = 0
End Function

Function BombsOf(p)
	n = 0
	For b = 1 To BombCount
		If BOwner(b) = p Then n = n + 1
	Next
	Return n
End Function

Function PlaceBomb(p)
	x = TileOf(PX(p)) : y = TileOf(PY(p))
	If BombAt(x, y) > 0 Or BombsOf(p) >= PBombs(p) Or BombCount = MAX_BOMBS Then Return
	BombCount = BombCount + 1
	BX(BombCount) = x : BY(BombCount) = y
	BOwner(BombCount) = p
	BFuse(BombCount) = FUSE
	BRange(BombCount) = PRange(p)
End Function

; A bomb goes off: flames in its tile and along the four ways, stopped by walls, breaking the first crate they meet,
; burning power-ups that lie in the open and lighting other bombs.
Function Explode(b)
	x = BX(b) : y = BY(b) : range = BRange(b)
	RemoveBomb(b)
	SetFlame(x, y, 0)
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
			along = 1
			If dx <> 0 Then along = 2
			If Grid(fx, fy) = T_CRATE
				Grid(fx, fy) = T_FLOOR
				CratesBroken = CratesBroken + 1
				SetFlame(fx, fy, d + 2)
				Exit
			EndIf
			If i = range Or Grid(fx + dx, fy + dy) = T_WALL Then along = d + 2
			If PowerUp(fx, fy) <> PU_NONE Then PowerUp(fx, fy) = PU_NONE
			SetFlame(fx, fy, along)
			other = BombAt(fx, fy)
			If other > 0 Then BFuse(other) = 0
		Next
	Next
End Function

Function SetFlame(x, y, kind)
	; Where two flames cross, the middle piece is drawn.
	If Flame(x, y) > 0 And FlameDir(x, y) <> kind Then kind = 0
	Flame(x, y) = FLAME_TIME
	FlameDir(x, y) = kind
End Function

Function RemoveBomb(b)
	BX(b) = BX(BombCount) : BY(b) = BY(BombCount)
	BOwner(b) = BOwner(BombCount) : BFuse(b) = BFuse(BombCount) : BRange(b) = BRange(BombCount)
	BombCount = BombCount - 1
End Function

Function TakePowerUp(p, x, y)
	Select PowerUp(x, y)
		Case PU_BOMB : If PBombs(p) < MAX_BOMBS_EACH Then PBombs(p) = PBombs(p) + 1
		Case PU_FLAME : If PRange(p) < MAX_RANGE Then PRange(p) = PRange(p) + 1
		Case PU_SPEED : If PSpeed(p) < MAX_SPEED Then PSpeed(p) = PSpeed(p) + 1
	End Select
	PowerUp(x, y) = PU_NONE
End Function

; A number that sums up the maze and the players, for the self-tests to compare between machines.
Function MatchHash()
	h = 17
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			seen = 0
			If Grid(x, y) = T_FLOOR Then seen = PowerUp(x, y)
			h = (h * 31 + Grid(x, y) * 7 + seen) And $FFFFFF
		Next
	Next
	For p = 1 To MAX_PLAYERS
		h = (h * 31 + PX(p) * 3 + PY(p) * 5 + PAlive(p) + PScore(p) * 11) And $FFFFFF
	Next
	Return h
End Function
