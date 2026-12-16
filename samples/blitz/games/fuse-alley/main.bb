; Fuse Alley - a bomb maze for 2 to 4 players, on one machine against bots or over the local network.
;
; Walk the maze, drop bombs that go off in a cross, break crates for power-ups, and be the last one standing. Arrow
; keys or WASD walk, Space drops a bomb, Esc pauses (practice) or asks to leave (network game).
;
; Run it:       bolt run main.bb
; Check it:     bolt check main.bb
; Test it:      bolt run main.bb --headless --mute --fixed-time --frames 20000 -- autotest
;               (every screen, then a practice match played by bots; README.md has more, and the network self-tests)
;
; The network game uses Blitz's net game commands (src/net.bb): the host runs the match and sends what happened to the
; others every frame; the others send only their keys. The mazes are Data lines in src/mazes.bb.

Include "src/globals.bb"
Include "src/settings.bb"
Include "src/mazes.bb"
Include "src/match.bb"
Include "src/bots.bb"
Include "src/net.bb"
Include "src/media.bb"
Include "src/draw.bb"
Include "src/screens.bb"

ReadCommandLine()
OpenDisplay()
GoTo_State(ST_LOADING)

Repeat
	Frame = Frame + 1
	StateFrame = StateFrame + 1
	PollNet()
	If NetEnded <> "" And NetRole <> NET_NONE
		If AutoTest And (Not AutoTestDone) Then Print "network game ended: " + NetEnded : AutoFailed = True
		LeaveGame()
		MenuNote = NetEnded
		NetEnded = ""
		GoTo_State(ST_MENU)
	EndIf
	If AutoTest Then AutoDrive()
	Select State
		Case ST_LOGO : UpdateLogo()
		Case ST_LOADING : UpdateLoading()
		Case ST_MENU : UpdateMenu()
		Case ST_SETTINGS : UpdateSettings()
		Case ST_CREDITS : UpdateCredits()
		Case ST_HELP : UpdateHelp()
		Case ST_JOIN : UpdateJoin()
		Case ST_LOBBY : UpdateLobby()
		Case ST_PLAY : UpdatePlay()
	End Select
	Flip
Until State = ST_QUIT

LeaveGame()
If AutoTest
	; The self-test reports through the exit code: 0 when the match ended and every check held, 3 otherwise.
	If AutoFailed Or (Not AutoTestDone)
		Print "autotest failed"
		ExitCode 3
	Else
		Print "autotest done"
	EndIf
EndIf
End

; The self-tests, chosen after "--" on bolt run's command line:
;   autotest [wins N]                       every screen, then practice: four bots play a match
;   autotest host [players N] [bots N] [wins N] [name X] [wait S]
;                                           hosts, waits for N - 1 machines to join (default 2 players), fills up
;                                           with bots, plays a match with a bot for this machine too
;   autotest join [address A] [name X] [wait S]
;                                           joins (address: an IP, optionally :port; none: search the network),
;                                           a bot plays for this machine, and checks every round against the host
; wait: how many seconds the host waits for the others, and a guest keeps trying to join (default 120)
Function ReadCommandLine()
	c$ = Lower(CommandLine())
	AutoTest = HasWord(c, "autotest")
	If Not AutoTest Then Return
	AutoMode = ""
	If HasWord(c, "host") Then AutoMode = "host"
	If HasWord(c, "join") Then AutoMode = "join"
	AutoAddress = ArgAfter(c, "address")
	AutoPlayers = 2
	If ArgAfter(c, "players") <> "" Then AutoPlayers = Int(ArgAfter(c, "players"))
	AutoBots = 0
	If ArgAfter(c, "bots") <> "" Then AutoBots = Int(ArgAfter(c, "bots"))
	WinsNeeded = 2
	If ArgAfter(c, "wins") <> "" Then WinsNeeded = Int(ArgAfter(c, "wins"))
	AutoWaitFrames = 7200
	If ArgAfter(c, "wait") <> "" Then AutoWaitFrames = Int(ArgAfter(c, "wait")) * 60
	AutoName = ArgAfter(CommandLine(), "name")
	If AutoName = "" Then AutoName = "Test " + AutoMode
	Print "autotest " + AutoMode + ": " + GAME_TITLE + " " + GAME_VERSION
End Function

Global AutoName$, AutoWait, AutoWaitFrames

; Drives the self-test: runs before each frame's screen and moves it on like a player would.
Function AutoDrive()
	; The match's end: a moment for the last messages to go out, then stop.
	If AutoTestDone
		AutoWait = AutoWait + 1
		If AutoWait > 120 Then GoTo_State(ST_QUIT)
		Return
	EndIf
	Select State
		Case ST_LOGO
			If StateFrame = 2 Then GoTo_State(ST_MENU)
		Case ST_MENU
			If MenuNote <> "" Then Print "menu says: " + MenuNote : AutoFailed = True : GoTo_State(ST_QUIT) : Return
			If StateFrame = 30
				Select AutoMode
					Case ""
						Print "screen: menu"
						GoTo_State(ST_SETTINGS)
					Case "host"
						OpenLobby(NET_HOST)
						PName(MySlot) = AutoName
						If State <> ST_LOBBY Then Print "could not host" : AutoFailed = True : GoTo_State(ST_QUIT) : Return
						Print "hosting at " + MyAddresses() + ", waiting for " + (AutoPlayers - 1) + " to join"
					Case "join"
						NameField = AutoName : AddressField = AutoAddress : JoinPending = 1
						GoTo_State(ST_JOIN)
				End Select
			EndIf
		Case ST_SETTINGS
			If StateFrame = 30 Then Print "screen: settings" : GoTo_State(ST_HELP)
		Case ST_HELP
			If StateFrame = 30 Then Print "screen: how to play" : GoTo_State(ST_CREDITS)
		Case ST_CREDITS
			If StateFrame = 30 Then Print "screen: credits" : JoinNote = "" : GoTo_State(ST_JOIN)
		Case ST_JOIN
			If AutoMode = ""
				If StateFrame = 30 Then Print "screen: join" : OpenLobby(NET_NONE)
			ElseIf JoinPending = 0 And StateFrame > 1
				; The join failed: try again every two seconds for a minute and a half.
				If StateFrame Mod 120 = 0
					If StateFrame > AutoWaitFrames Then Print "could not join: " + JoinNote : AutoFailed = True : GoTo_State(ST_QUIT) : Return
					JoinPending = 1
				EndIf
			EndIf
		Case ST_LOBBY
			Select AutoMode
				Case ""
					If StateFrame = 30 Then Print "screen: lobby" : StartMatch()
				Case "host"
					remote = 0
					For p = 1 To MAX_PLAYERS
						If PKind(p) = KIND_REMOTE Then remote = remote + 1
					Next
					If remote >= AutoPlayers - 1 And AutoWait = 0
						For i = 1 To AutoBots
							If FreeSlot() > 0
								p = FreeSlot()
								PKind(p) = KIND_BOT : PName(p) = BotName(p)
							EndIf
						Next
						SendLobby()
						AutoWait = StateFrame
					EndIf
					If AutoWait > 0 And StateFrame - AutoWait = 60 Then AutoWait = 0 : Print "starting with " + PlayerCount() + " players" : StartMatch()
					If StateFrame > AutoWaitFrames And AutoWait = 0 Then Print "not enough players joined in time" : AutoFailed = True : GoTo_State(ST_QUIT)
				Case "join"
					If StateFrame = 1 Then Print "joined; waiting for the host to start"
			End Select
	End Select
End Function
