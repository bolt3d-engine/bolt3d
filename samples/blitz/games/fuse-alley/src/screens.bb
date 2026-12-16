; screens.bb - one update function per state: it reads the keys, changes state, and draws the frame.
;
; The menus use Bolt's GUI: each frame a screen draws its panels between GuiBegin and GuiEnd, and a button answers in
; the frame it is pressed. Each screen opens with its first control focused, Up and Down move between the controls,
; Enter presses, and GuiBack() is Esc.

Global LoadStep, MenuNote$, JoinNote$, JoinPending, AddressField$, NameField$
Global Paused, AskLeave, PrevPhase, SeenSnaps

Dim BotName$(MAX_PLAYERS)
BotName(1) = "Bot Rook" : BotName(2) = "Bot Wren" : BotName(3) = "Bot Moss" : BotName(4) = "Bot Fern"

Function UpdateLogo()
	ClsColor 10, 12, 18
	Cls
	DrawImage Sheet, SCREEN_W / 2 - 16, SCREEN_H / 2 - 60, FR_BOMB
	Color 255, 210, 90
	CentreText(SCREEN_H / 2 - 10, GAME_TITLE)
	Color 150, 150, 170
	CentreText(SCREEN_H / 2 + 14, "made with Bolt3D")
	If StateFrame > 120 Or GetKey() Then GoTo_State(ST_MENU)
End Function

; Loads one group a frame and draws a bar, so the window never looks frozen. The logo needs the sheet, so it comes after.
Function UpdateLoading()
	If StateFrame = 1 Then LoadStep = 0
	LoadStep = LoadStep + 1
	LoadMediaStep(LoadStep)
	ClsColor 10, 12, 18
	Cls
	GuiBegin
	GuiPanel "loading", 0, 0, 320, 110, "center"
		GuiLabel "Loading", "muted"
		GuiProgress Float(LoadStep) / MEDIA_STEPS
	GuiEndPanel
	GuiEnd
	If LoadStep >= MEDIA_STEPS
		If AutoTest Then Print "mazes: " + MazeCount + " read and checked"
		GoTo_State(ST_LOGO)
	EndIf
End Function

Function MenuBackground()
	; The first maze, still, behind the menus.
	ClsColor 18, 20, 28
	Cls
	For y = 0 To MAZE_H - 1
		For x = 0 To MAZE_W - 1
			c$ = Mid(MazeRow(1, y), x + 1, 1)
			If c = "#"
				If x = 0 Or y = 0 Or x = MAZE_W - 1 Or y = MAZE_H - 1 Then f = FR_EDGE Else f = FR_BLOCK
				DrawImage Sheet, TileX(x), TileY(y), f
			Else
				DrawImage Sheet, TileX(x), TileY(y), FR_FLOOR
				If c = "?" And ((x * 7 + y * 3) Mod 4) > 0 Then DrawImage Sheet, TileX(x), TileY(y), FR_CRATE
			EndIf
		Next
	Next
	Color 255, 210, 90
	CentreText(18, GAME_TITLE)
	Color 150, 156, 176
	CentreText(34, "a bomb maze for 2 to 4 players, on one network")
End Function

Function UpdateMenu()
	KeepMusic("media/happy-adventure/menu.mp3")
	MenuBackground()
	GuiKeys 1
	GuiBegin
	GuiPanel "menu", 0, 20, 300, 330, "center"
		GuiLabel "Hello, " + PlayerName(), "muted"
		If GuiButton("Practice against bots", "primary") Then OpenLobby(NET_NONE)
		If GuiButton("Host a network game") Then OpenLobby(NET_HOST)
		If GuiButton("Join a network game") Then JoinNote = "" : AddressField = LastAddress() : NameField = PlayerName() : GoTo_State(ST_JOIN)
		If GuiButton("How to play") Then GoTo_State(ST_HELP)
		If GuiButton("Settings") Then NameField = PlayerName() : GoTo_State(ST_SETTINGS)
		If GuiButton("Credits") Then GoTo_State(ST_CREDITS)
		If GuiButton("Quit", "danger") Then GoTo_State(ST_QUIT)
		If MenuNote <> "" Then GuiLabel MenuNote, "warn"
	GuiEndPanel
	GuiEnd
	If GuiBack() Then GoTo_State(ST_QUIT)
End Function

; Opens the lobby: for practice (this machine and three bots) or as the host of a network game.
Function OpenLobby(role)
	MenuNote = ""
	If role = NET_HOST
		If Not HostGame(PlayerName())
			MenuNote = "Could not host: no network port was free."
			Return
		EndIf
	Else
		NetRole = NET_NONE
		ClearPlaces()
		MySlot = 1
		PKind(1) = KIND_LOCAL : PName(1) = PlayerName()
		For p = 2 To MAX_PLAYERS
			PKind(p) = KIND_BOT : PName(p) = BotName(p)
		Next
	EndIf
	If MazeNo < 1 Or MazeNo > MazeCount Then MazeNo = 1
	If WinsNeeded < 1 Then WinsNeeded = 3
	GoTo_State(ST_LOBBY)
	SendLobby()
End Function

Function UpdateSettings()
	KeepMusic("media/happy-adventure/menu.mp3")
	MenuBackground()
	GuiKeys 1
	reopen = False
	GuiBegin
	GuiPanel "settings", 0, 20, 400, 330, "center"
		GuiLabel "Settings", "title"
		NameField = GuiTextField("Your name", NameField)
		m# = GuiSlider("Music", MusicLevel(), 0, 1)
		If Abs(m - MusicLevel()) > 0.001 Then SetPref "music", m
		s# = GuiSlider("Sounds", SoundLevel(), 0, 1)
		If Abs(s - SoundLevel()) > 0.001 Then SetPref "sound", s
		full = GuiCheckBox("Whole screen", Fullscreen())
		If full <> Fullscreen() Then SetPref "fullscreen", full : reopen = True
		back = GuiButton("Back", "primary")
	GuiEndPanel
	GuiEnd
	If back Or GuiBack()
		If Trim(NameField) <> "" Then SetPlayerName(NameField)
		GoTo_State(ST_MENU)
	EndIf
	If reopen
		; A new window frees every image: load them again.
		OpenDisplay()
		MusicFile = "" : MusicChannel = 0
		GoTo_State(ST_LOADING)
	EndIf
End Function

Function UpdateHelp()
	MenuBackground()
	GuiKeys 1
	GuiBegin
	GuiPanel "help", 0, 20, 520, 380, "center"
		GuiLabel "How to play", "title"
		GuiLabel "Arrow keys or WASD walk. Space drops a bomb."
		GuiLabel "A bomb goes off after two and a half seconds, in a cross."
		GuiLabel "Its flames break the first crate they meet and set off other bombs."
		GuiLabel "Stand in a flame and you are out of the round."
		GuiLabel "Crates can hide power-ups:"
		GuiLabel "  red: one more bomb at a time   orange: longer flames   blue: faster", "muted"
		GuiLabel "The last player standing takes the round. Win enough rounds to take the match."
		GuiLabel "Network: one player hosts, the others join on the same network,", "muted"
		GuiLabel "by the host's address or by searching. Esc leaves.", "muted"
		back = GuiButton("Back", "primary")
	GuiEndPanel
	GuiEnd
	If back Or GuiBack() Then GoTo_State(ST_MENU)
End Function

Function UpdateCredits()
	MenuBackground()
	GuiKeys 1
	GuiBegin
	GuiPanel "credits", 0, 20, 560, 390, "center"
		GuiLabel "Credits", "title"
		Restore CreditLines
		Repeat
			Read l$
			If l = "-" Then Exit
			If Left(l, 1) = "~" Then GuiLabel Mid(l, 2), "muted" Else GuiLabel l
		Forever
		back = GuiButton("Back", "primary")
	GuiEndPanel
	GuiEnd
	If back Or GuiBack() Then GoTo_State(ST_MENU)
End Function

; The same as CREDITS.md: add every third-party asset to both. "~" lines are drawn dimmer.
.CreditLines
Data "Fuse Alley: code, mazes and rules by the Bolt3D project (Apache 2.0)"
Data "Characters, maze tiles, bombs and flames:"
Data "~Bomb Party, the complete set (bomb_party_v4.png), CC-BY 3.0."
Data "~Original Bomb Party sprite sheet by Matt Hackett of Lost Decade Games,"
Data "~expanded by Cem Kalyoncu and /usr/share. Cut into 32 px frames."
Data "~opengameart.org/content/bomb-party-the-complete-set"
Data "Sounds: 512 Sound Effects (8-bit style) by Juhani Junkala, CC0"
Data "~opengameart.org/content/512-sound-effects-8-bit-style"
Data "Music: Pixel Sprinter by Zane Little Music, CC0"
Data "~opengameart.org/content/pixel-sprinter"
Data "Music: Happy Adventure (Loop) by TinyWorlds, CC0"
Data "~opengameart.org/content/happy-adventure-loop"
Data "Made with Bolt3D"
Data "-"

Function UpdateJoin()
	KeepMusic("media/happy-adventure/menu.mp3")
	MenuBackground()
	If JoinPending = 2
		; The join waits for the network: drawn "Joining..." last frame, now try.
		JoinPending = 0
		who$ = PlayerName()
		If Trim(NameField) <> "" Then SetPlayerName(NameField) : who = Left(Trim(NameField), 16)
		If JoinGame(Trim(AddressField), who)
			If Not AutoTest Then SetPref "address", Trim(AddressField)
			GoTo_State(ST_LOBBY)
			Return
		EndIf
		If Trim(AddressField) = "" Then JoinNote = "No game of Fuse Alley found on this network." Else JoinNote = "No game found at " + Trim(AddressField) + "."
	EndIf
	GuiKeys 1
	GuiBegin
	GuiPanel "join", 0, 20, 440, 300, "center"
		GuiLabel "Join a network game", "title"
		NameField = GuiTextField("Your name", NameField)
		AddressField = GuiTextField("Host's address", AddressField)
		GuiLabel "Leave the address empty to search this network.", "muted"
		If JoinPending = 1
			GuiLabel "Joining...", "muted"
			JoinPending = 2
		Else
			If GuiButton("Join", "primary") Then JoinPending = 1
			If JoinNote <> "" Then GuiLabel JoinNote, "warn"
		EndIf
		back = GuiButton("Back")
	GuiEndPanel
	GuiEnd
	If (back Or GuiBack()) And JoinPending = 0 Then GoTo_State(ST_MENU)
End Function

Function UpdateLobby()
	KeepMusic("media/happy-adventure/menu.mp3")
	MenuBackground()
	GuiKeys 1
	start = False : leave = False
	GuiBegin
	Select NetRole
		Case NET_NONE : title$ = "Practice"
		Case NET_HOST : title$ = "Hosting a game"
		Default : title$ = "In a game"
	End Select
	GuiPanel "lobby", 0, 20, 440, 380, "center"
		GuiLabel title, "title"
		If NetRole = NET_HOST
			a$ = MyAddresses()
			If a = "" Then a = "(no network address)"
			GuiLabel "Others join with: " + a, "muted"
		EndIf
		If NetRole = NET_GUEST And HostNet = 0
			GuiLabel "Waiting for the host...", "muted"
		Else
			For p = 1 To MAX_PLAYERS
				Select PKind(p)
					Case KIND_EMPTY : who$ = "(free)"
					Case KIND_BOT : who$ = PName(p) + "  (bot)"
					Default : who$ = PName(p)
				End Select
				If p = MySlot Then who = who + "  (you)"
				GuiLabel p + ".  " + who
			Next
		EndIf
		If NetRole = NET_GUEST
			GuiLabel "Maze: " + MazeName(Larger(1, Smaller(MazeCount, MazeNo))) + "   Wins to take the match: " + WinsNeeded, "muted"
			GuiLabel "The host starts the match.", "muted"
		Else
			If GuiButton("Start the match", "primary")
				If PlayerCount() >= 2 Then start = True
			EndIf
			If GuiButton("Maze: " + MazeName(MazeNo) + "##maze") Then MazeNo = (MazeNo Mod MazeCount) + 1 : SendLobby()
			If GuiButton("Wins to take the match: " + WinsNeeded + "##wins") Then WinsNeeded = (WinsNeeded Mod 5) + 1 : SendLobby()
			GuiRow
				If GuiButton("Add a bot") And FreeSlot() > 0
					p = FreeSlot()
					PKind(p) = KIND_BOT : PName(p) = BotName(p) : PNet(p) = 0
					SendLobby()
				EndIf
				If GuiButton("Remove a bot") Then RemoveBot()
			GuiEndRow
			If PlayerCount() < 2 Then GuiLabel "A match needs two players or more.", "muted"
		EndIf
		leave = GuiButton("Leave", "danger")
	GuiEndPanel
	GuiEnd
	If start Then StartMatch()
	If leave Or GuiBack()
		LeaveGame()
		GoTo_State(ST_MENU)
	EndIf
End Function

Function RemoveBot()
	For p = MAX_PLAYERS To 1 Step -1
		If PKind(p) = KIND_BOT
			PKind(p) = KIND_EMPTY : PName(p) = ""
			SendLobby()
			Return
		EndIf
	Next
End Function

; The host (or practice) starts a match.
Function StartMatch()
	If AutoTest Then RoundSeed = 4242 Else RoundSeed = MilliSecs()
	NewMatch(MazeNo, WinsNeeded)
	SendLobby()
	If NetRole = NET_HOST Then SendNetMsg M_START, "", MyNet, 0, 1
	StartPlay()
End Function

Function StartPlay()
	Paused = False : AskLeave = False
	PrevPhase = 0
	SeenSnaps = SnapsReceived
	SeenBombs = 0 : SeenFlames = 0 : SeenAlive = PlayerCount() : SeenPower = 0
	BombPresses = 0
	If NetRole = NET_GUEST Then Phase = 0
	GoTo_State(ST_PLAY)
End Function

; The keys of this machine's player: a direction (the last of the held keys in this order wins) and the bomb key.
Function ReadKeys()
	d = DIR_NONE
	If KeyDown(KEY_UP) Or KeyDown(KEY_W) Then d = DIR_UP
	If KeyDown(KEY_DOWN) Or KeyDown(KEY_S) Then d = DIR_DOWN
	If KeyDown(KEY_LEFT) Or KeyDown(KEY_A) Then d = DIR_LEFT
	If KeyDown(KEY_RIGHT) Or KeyDown(KEY_D) Then d = DIR_RIGHT
	If JoyX() < -0.5 Then d = DIR_LEFT
	If JoyX() > 0.5 Then d = DIR_RIGHT
	If JoyY() < -0.5 Then d = DIR_UP
	If JoyY() > 0.5 Then d = DIR_DOWN
	KeyDir = d
	KeyBomb = Pressed(KEY_SPACE) Or JoyHit(1) > 0
End Function

Global KeyDir, KeyBomb

Function UpdatePlay()
	KeepMusic("media/pixel-sprinter/game.ogg")
	; Esc: practice pauses; in a network game the match goes on while the leave question shows.
	If Pressed(KEY_ESC) And (Not AutoTest)
		If NetRole = NET_NONE Then Paused = Not Paused Else AskLeave = Not AskLeave
	EndIf

	; This machine's player: the keys, or the bot in a self-test.
	KeyDir = DIR_NONE : KeyBomb = False
	If Not (Paused Or AskLeave) Then ReadKeys()
	If AutoTest And MySlot > 0
		BotInput(MySlot)
		KeyDir = InDir(MySlot) : KeyBomb = InBomb(MySlot)
	EndIf

	If NetRole = NET_GUEST
		SendInput(KeyDir, KeyBomb)
	ElseIf Not Paused
		If MySlot > 0 Then InDir(MySlot) = KeyDir : InBomb(MySlot) = InBomb(MySlot) Or KeyBomb
		For p = 1 To MAX_PLAYERS
			If PKind(p) = KIND_BOT Then BotInput(p)
		Next
		StepMatch()
		If NetRole = NET_HOST Then SendNetMsg M_SNAP, Snapshot(), MyNet, 0, 0
	EndIf

	; What a phase change means here: the result printed (and sent) once, a fanfare.
	If Phase <> PrevPhase
		If Phase = PH_OVER
			If NetRole <> NET_GUEST Then RoundEnded()
			If RoundWinner > 0 Then Sound(SndWin)
		ElseIf Phase = PH_MATCH
			If NetRole <> NET_GUEST Then MatchEnded()
		EndIf
		PrevPhase = Phase
	EndIf

	If NetRole = NET_GUEST And SnapsReceived = SeenSnaps
		; Nothing from the host yet.
		MenuBackground()
		GuiBegin
		GuiPanel "wait", 0, 0, 300, 80, "center"
			GuiLabel "Starting...", "muted"
		GuiEndPanel
		GuiEnd
		Return
	EndIf

	SoundsOfFrame()
	DrawMatch()
	GuiKeys 1
	GuiBegin
	Select Phase
		Case PH_COUNT
			GuiPanel "count", 0, 0, 240, 90, "center"
				GuiLabel "Round " + RoundNo, "title"
				n = 3 - PhaseFrame * 3 / COUNT_FRAMES
				GuiLabel MazeName(CurrentMaze) + "   " + n, "muted"
			GuiEndPanel
		Case PH_OVER
			GuiPanel "over", 0, 0, 320, 90, "center"
				If RoundWinner > 0 Then GuiLabel PName(RoundWinner) + " takes round " + RoundNo, "title" Else GuiLabel "Nobody is left standing", "title"
				GuiLabel "Wins: " + ScoreText(), "muted"
			GuiEndPanel
		Case PH_MATCH
			GuiPanel "match", 0, 0, 340, 200, "center"
				If MatchWinner > 0 Then GuiLabel PName(MatchWinner) + " wins the match!", "title" Else GuiLabel "The match is over", "title"
				GuiLabel "Wins: " + ScoreText(), "muted"
				If NetRole = NET_GUEST
					GuiLabel "The host chooses what next.", "muted"
				Else
					If GuiButton("Back to the lobby", "primary") And (Not AutoTest)
						If NetRole = NET_HOST Then SendNetMsg M_TOLOBBY, "", MyNet, 0, 1
						For p = 1 To MAX_PLAYERS
							PScore(p) = 0
						Next
						GoTo_State(ST_LOBBY)
					EndIf
				EndIf
				If GuiButton("Leave", "danger") And (Not AutoTest) Then LeaveGame() : GoTo_State(ST_MENU)
			GuiEndPanel
	End Select
	If Paused Or AskLeave
		GuiPanel "pause", 0, 0, 300, 160, "center"
			If Paused Then GuiLabel "Paused", "title" Else GuiLabel "Leave the match?", "title"
			If GuiButton("Go on playing", "primary") Then Paused = False : AskLeave = False
			If GuiButton("Leave", "danger") Then LeaveGame() : GoTo_State(ST_MENU)
		GuiEndPanel
	EndIf
	GuiEnd
End Function

Function ScoreText$()
	s$ = ""
	For p = 1 To MAX_PLAYERS
		If PKind(p) <> KIND_EMPTY Or PScore(p) > 0
			If s <> "" Then s = s + ",  "
			s = s + PName(p) + " " + PScore(p)
		EndIf
	Next
	Return s
End Function
