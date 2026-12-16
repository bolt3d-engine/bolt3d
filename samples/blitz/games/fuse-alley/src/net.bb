; net.bb - the network game, with Blitz's net game commands (HostNetGame, JoinNetGame, SendNetMsg, RecvNetMsg).
;
; One machine hosts and runs the match; the others join and send only their keys. Every frame:
;   joined machine  -> host        M_INPUT  "direction,bomb presses so far"     (unreliable: a newer one follows)
;   host -> everyone                M_SNAP   the whole match as text              (unreliable: a newer one follows)
; and now and then, reliably:
;   host -> everyone                M_LOBBY  who plays in which place, the maze, the wins needed
;   host -> everyone                M_START  the match begins (the snapshots carry the rest)
;   host -> everyone                M_ROUND  a round's result, with MatchHash() for the self-test to compare
;   host -> everyone                M_MATCH  the match's result
;   host -> everyone                M_TOLOBBY back to the lobby
;   host -> one machine             M_FULL   no place is free
; Bombs are counted, not flagged: a joined machine sends how many times its bomb key was pressed, so a lost or late
; message never loses a bomb.

Const M_LOBBY = 1
Const M_INPUT = 2
Const M_SNAP = 3
Const M_ROUND = 4
Const M_MATCH = 5
Const M_START = 6
Const M_TOLOBBY = 7
Const M_FULL = 8

Const NET_NONE = 0               ; practice: no network
Const NET_HOST = 1
Const NET_GUEST = 2

Global NetRole, MyNet, HostNet, MySlot
Global NetEnded$                 ; why the network game ended under us ("" while it goes on)
Global SnapsReceived, BombPresses
Dim LastPresses(MAX_PLAYERS)

; Hosts a game on this machine. Gives True when it worked.
Function HostGame(name$)
	If HostNetGame(NET_GAME) <> 2 Then Return False
	MyNet = CreateNetPlayer(name)
	If MyNet = 0 Then StopNetGame : Return False
	NetRole = NET_HOST
	NetEnded = ""
	ClearPlaces()
	MySlot = 1
	PKind(1) = KIND_LOCAL : PName(1) = name : PNet(1) = MyNet
	Return True
End Function

; Joins a game at an address ("" looks on the local network). Gives True when it worked; the host's M_LOBBY follows.
Function JoinGame(address$, name$)
	If JoinNetGame(NET_GAME, address) <> 1 Then Return False
	MyNet = CreateNetPlayer(name)
	If MyNet = 0 Then StopNetGame : Return False
	NetRole = NET_GUEST
	NetEnded = ""
	HostNet = 0
	MySlot = 0
	SnapsReceived = 0
	BombPresses = 0
	ClearPlaces()
	Return True
End Function

Function LeaveGame()
	If NetRole <> NET_NONE Then StopNetGame
	NetRole = NET_NONE
End Function

Function ClearPlaces()
	For p = 1 To MAX_PLAYERS
		PKind(p) = KIND_EMPTY : PName(p) = "" : PNet(p) = 0 : PScore(p) = 0
		LastPresses(p) = 0
	Next
End Function

Function SlotOfNet(id)
	If id = 0 Then Return 0
	For p = 1 To MAX_PLAYERS
		If PNet(p) = id Then Return p
	Next
	Return 0
End Function

Function FreeSlot()
	For p = 1 To MAX_PLAYERS
		If PKind(p) = KIND_EMPTY Then Return p
	Next
	Return 0
End Function

; The host tells everyone who plays where: "wins|maze|kind:net:name;..." for the four places.
Function SendLobby()
	If NetRole <> NET_HOST Then Return
	m$ = WinsNeeded + "|" + MazeNo + "|"
	For p = 1 To MAX_PLAYERS
		m = m + PKind(p) + ":" + PNet(p) + ":" + Replace(Replace(PName(p), ";", ","), ":", " ") + ";"
	Next
	SendNetMsg M_LOBBY, m, MyNet, 0, 1
End Function

Function ReadLobby(m$)
	f$ = m
	WinsNeeded = Int(Part$(f, 1, "|"))
	MazeNo = Int(Part$(f, 2, "|"))
	places$ = Part$(f, 3, "|")
	MySlot = 0
	For p = 1 To MAX_PLAYERS
		one$ = Part$(places, p, ";")
		PKind(p) = Int(Part$(one, 1, ":"))
		PNet(p) = Int(Part$(one, 2, ":"))
		PName(p) = Part$(one, 3, ":")
		If PNet(p) = MyNet And MyNet <> 0
			MySlot = p
			PKind(p) = KIND_LOCAL
		ElseIf PKind(p) = KIND_LOCAL
			PKind(p) = KIND_REMOTE
		EndIf
	Next
End Function

; The n-th part of a text split at a separator (1 the first), "" past the end.
Function Part$(t$, n, sep$)
	For i = 1 To n - 1
		at = Instr(t, sep)
		If at = 0 Then Return ""
		t = Mid(t, at + Len(sep))
	Next
	at = Instr(t, sep)
	If at > 0 Then Return Left(t, at - 1)
	Return t
End Function

; Reads every message that arrived. inMatch: whether a match is being played here (the host then takes the guests'
; keys, a guest takes the snapshots).
Function PollNet()
	If NetRole = NET_NONE Then Return
	While RecvNetMsg()
		t = NetMsgType()
		from = NetMsgFrom()
		Select t
			Case 100
				If NetRole = NET_HOST
					If State = ST_LOBBY And FreeSlot() > 0
						p = FreeSlot()
						PKind(p) = KIND_REMOTE : PNet(p) = from : PName(p) = NetPlayerName(from)
						LastPresses(p) = 0
						Print "joined: " + PName(p) + " in place " + p
						Sound(SndClick)
						SendLobby()
					Else
						SendNetMsg M_FULL, "full", MyNet, from, 1
					EndIf
				EndIf
			Case 101
				p = SlotOfNet(from)
				If p > 0 And NetRole = NET_HOST
					Print "left: " + PName(p)
					PKind(p) = KIND_EMPTY : PAlive(p) = False : PNet(p) = 0
					SendLobby()
				EndIf
				If from = HostNet And NetRole = NET_GUEST Then NetEnded = "The host left the game."
			Case 102
				; The host left and this machine was picked to go on: the match lived on the host, so it ends here.
				NetEnded = "The host left the game."
			Case 200
				NetEnded = "The connection to the game was lost."
			Case M_FULL
				NetEnded = "That game has no free place."
			Case M_LOBBY
				If NetRole = NET_GUEST
					HostNet = from
					ReadLobby(NetMsgData())
					If State <> ST_LOBBY And State <> ST_PLAY Then GoTo_State(ST_LOBBY)
				EndIf
			Case M_START
				If NetRole = NET_GUEST Then StartPlay()
			Case M_TOLOBBY
				If NetRole = NET_GUEST Then GoTo_State(ST_LOBBY)
			Case M_INPUT
				p = SlotOfNet(from)
				If p > 0 And NetRole = NET_HOST
					d$ = NetMsgData()
					InDir(p) = Int(Part$(d, 1, ","))
					presses = Int(Part$(d, 2, ","))
					If presses > LastPresses(p) Then InBomb(p) = True : LastPresses(p) = presses
				EndIf
			Case M_SNAP
				If NetRole = NET_GUEST
					ReadSnapshot(NetMsgData())
					SnapsReceived = SnapsReceived + 1
				EndIf
			Case M_ROUND
				If NetRole = NET_GUEST Then RoundReport(NetMsgData())
			Case M_MATCH
				If NetRole = NET_GUEST Then MatchReport(NetMsgData())
		End Select
	Wend
End Function

; A guest's keys to the host.
Function SendInput(d, bomb)
	If bomb Then BombPresses = BombPresses + 1
	SendNetMsg M_INPUT, d + "," + BombPresses, MyNet, HostNet, 0
End Function

; The whole match as text:
;   phase,phaseFrame,round,roundFrame,maze,roundWinner,matchWinner,wins|players|tiles|flames|bombs
; players: "kind,alive,x,y,face,walk,bombs,range,speed,score;" four times; tiles: one character a tile (# + . and
; b f s for a power-up lying in the open); flames: one character a tile, 0 none, else 1 + its piece; bombs: "x,y,fuse;".
Function Snapshot$()
	s$ = Phase + "," + PhaseFrame + "," + RoundNo + "," + RoundFrame + "," + CurrentMaze + "," + RoundWinner + "," + MatchWinner + "," + WinsNeeded + "|"
	For p = 1 To MAX_PLAYERS
		s = s + PKind(p) + "," + PAlive(p) + "," + PX(p) + "," + PY(p) + "," + PFace(p) + "," + PWalk(p) + "," + PBombs(p) + "," + PRange(p) + "," + PSpeed(p) + "," + PScore(p) + ";"
	Next
	tiles$ = "" : flames$ = ""
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			Select Grid(x, y)
				Case T_WALL : tiles = tiles + "#"
				Case T_CRATE : tiles = tiles + "+"
				Default : tiles = tiles + Mid(".bfs", PowerUp(x, y) + 1, 1)
			End Select
			If Flame(x, y) > 0 Then flames = flames + (FlameDir(x, y) + 1) Else flames = flames + "0"
		Next
	Next
	s = s + "|" + tiles + "|" + flames + "|"
	For b = 1 To BombCount
		s = s + BX(b) + "," + BY(b) + "," + BFuse(b) + ";"
	Next
	Return s
End Function

Function ReadSnapshot(s$)
	head$ = Part$(s, 1, "|")
	Phase = Int(Part$(head, 1, ","))
	PhaseFrame = Int(Part$(head, 2, ","))
	RoundNo = Int(Part$(head, 3, ","))
	RoundFrame = Int(Part$(head, 4, ","))
	CurrentMaze = Int(Part$(head, 5, ","))
	RoundWinner = Int(Part$(head, 6, ","))
	MatchWinner = Int(Part$(head, 7, ","))
	WinsNeeded = Int(Part$(head, 8, ","))
	players$ = Part$(s, 2, "|")
	For p = 1 To MAX_PLAYERS
		one$ = Part$(players, p, ";")
		kind = Int(Part$(one, 1, ","))
		If kind = KIND_EMPTY Then PKind(p) = KIND_EMPTY
		PAlive(p) = Int(Part$(one, 2, ","))
		PX(p) = Int(Part$(one, 3, ","))
		PY(p) = Int(Part$(one, 4, ","))
		PFace(p) = Int(Part$(one, 5, ","))
		PWalk(p) = Int(Part$(one, 6, ","))
		PBombs(p) = Int(Part$(one, 7, ","))
		PRange(p) = Int(Part$(one, 8, ","))
		PSpeed(p) = Int(Part$(one, 9, ","))
		PScore(p) = Int(Part$(one, 10, ","))
	Next
	tiles$ = Part$(s, 3, "|")
	flames$ = Part$(s, 4, "|")
	i = 1
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			c$ = Mid(tiles, i, 1)
			PowerUp(x, y) = PU_NONE
			Select c
				Case "#" : Grid(x, y) = T_WALL
				Case "+" : Grid(x, y) = T_CRATE
				Default
					Grid(x, y) = T_FLOOR
					PowerUp(x, y) = Instr(".bfs", c) - 1
					If PowerUp(x, y) < 0 Then PowerUp(x, y) = PU_NONE
			End Select
			f = Int(Mid(flames, i, 1))
			If f > 0 Then Flame(x, y) = FLAME_TIME : FlameDir(x, y) = f - 1 Else Flame(x, y) = 0
			i = i + 1
		Next
	Next
	bombs$ = Part$(s, 5, "|")
	BombCount = 0
	Repeat
		one$ = Part$(bombs, BombCount + 1, ";")
		If one = "" Or BombCount = MAX_BOMBS Then Exit
		BombCount = BombCount + 1
		BX(BombCount) = Int(Part$(one, 1, ","))
		BY(BombCount) = Int(Part$(one, 2, ","))
		BFuse(BombCount) = Int(Part$(one, 3, ","))
		BRange(BombCount) = 1
		BOwner(BombCount) = 0
	Forever
End Function

; The scores as "a-b-c-d".
Function ScoreLine$()
	s$ = ""
	For p = 1 To MAX_PLAYERS
		If p > 1 Then s = s + "-"
		s = s + PScore(p)
	Next
	Return s
End Function

Function WinnerName$(p)
	If p = 0 Then Return "nobody (a draw)"
	Return PName(p) + " (place " + p + ")"
End Function

; The host (or practice) at the end of a round: prints it and tells the guests.
Function RoundEnded()
	m$ = RoundNo + "|" + RoundWinner + "|" + ScoreLine() + "|" + MatchHash() + "|" + RoundFrame + "|" + CratesBroken
	Print "round " + RoundNo + ": winner " + WinnerName(RoundWinner) + ", scores " + ScoreLine() + ", " + RoundFrame + " frames, " + CratesBroken + " crates, hash " + MatchHash()
	If NetRole = NET_HOST
		SendNetMsg M_SNAP, Snapshot(), MyNet, 0, 1
		SendNetMsg M_ROUND, m, MyNet, 0, 1
	EndIf
End Function

; A guest hears a round's result: prints it as the host did, and checks that its own copy of the match agrees.
Function RoundReport(m$)
	r = Int(Part$(m, 1, "|"))
	w = Int(Part$(m, 2, "|"))
	hash = Int(Part$(m, 4, "|"))
	Print "round " + r + ": winner " + WinnerName(w) + ", scores " + Part$(m, 3, "|") + ", " + Part$(m, 5, "|") + " frames, " + Part$(m, 6, "|") + " crates, hash " + hash
	If hash <> MatchHash()
		Print "round " + r + ": this machine's copy differs: hash " + MatchHash()
		AutoFailed = True
	EndIf
End Function

Function MatchEnded()
	Print "match over: winner " + WinnerName(MatchWinner) + ", scores " + ScoreLine() + " after " + RoundNo + " rounds"
	If NetRole = NET_HOST Then SendNetMsg M_MATCH, MatchWinner + "|" + ScoreLine() + "|" + RoundNo, MyNet, 0, 1
	If AutoTest Then AutoTestDone = True
End Function

Function MatchReport(m$)
	Print "match over: winner " + WinnerName(Int(Part$(m, 1, "|"))) + ", scores " + Part$(m, 2, "|") + " after " + Part$(m, 3, "|") + " rounds"
	Print "snapshots received: " + SnapsReceived
	If AutoTest Then AutoTestDone = True
End Function

; This machine's addresses on the network, for the others to type in ("" when it has none).
Function MyAddresses$()
	a$ = ""
	n = CountHostIPs("")
	For i = 1 To n
		ip$ = DottedIP(HostIP(i))
		If Left(ip, 4) <> "127." And ip <> "0.0.0.0"
			If a <> "" Then a = a + "  "
			a = a + ip
		EndIf
	Next
	Return a
End Function
