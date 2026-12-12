; netgame: two or more players each move a square, and every window shows all of them.
;
; Run it twice on one machine: the first window hosts the game, the second searches for one second, finds it and joins.
; (Two started within the same second would both host.) For a game on another machine of the network, start it there
; first and then here:
;   bolt run samples/blitz/netgame/main.bb --net-join <address>
;
; Arrow keys move your square. Esc leaves the game.

AppTitle "Bolt net game"
Graphics 640,480,0,2
SetBuffer BackBuffer()

Type Remote
	Field id, name$, x, y, seen
End Type

result = StartNetGame()
If result = 0
	Text 10,10,"No net game could be hosted or joined. Press a key."
	Flip
	WaitKey
	End
EndIf
If result = 2 Then status$ = "Hosting. Run the sample again to join." Else status$ = "Joined a game."

SeedRnd MilliSecs()
me = CreateNetPlayer("Player " + (MilliSecs() Mod 1000))
x = Rand(40, 580) : y = Rand(60, 420)
moved = True
lost = False

While Not KeyHit(1)
	If KeyDown(203) Then x = x - 4 : moved = True
	If KeyDown(205) Then x = x + 4 : moved = True
	If KeyDown(200) Then y = y - 4 : moved = True
	If KeyDown(208) Then y = y + 4 : moved = True
	If x < 0 Then x = 0
	If x > 620 Then x = 620
	If y < 30 Then y = 30
	If y > 460 Then y = 460

	; Position to everyone, unreliable: a newer one follows soon anyway.
	If moved Then SendNetMsg 1, x + "," + y, me, 0, 0 : moved = False

	While RecvNetMsg()
		Select NetMsgType()
		Case 1
			r.Remote = FindRemote(NetMsgFrom())
			comma = Instr(NetMsgData(), ",")
			If r <> Null And comma > 0
				r\x = Left(NetMsgData(), comma - 1)
				r\y = Mid(NetMsgData(), comma + 1)
				r\seen = True
			EndIf
		Case 100
			r.Remote = New Remote
			r\id = NetMsgFrom()
			r\name$ = NetPlayerName(r\id)
			; The newcomer has not seen this square yet: tell it once, reliably.
			SendNetMsg 1, x + "," + y, me, r\id, 1
		Case 101
			r.Remote = FindRemote(NetMsgFrom())
			If r <> Null Then Delete r
		Case 102
			status$ = "You are the host now."
		Case 200
			lost = True
		End Select
	Wend
	If lost Then Exit

	Cls
	Color 255,255,255
	Text 10,10,status$ + " Arrow keys move, Esc leaves."
	For r.Remote = Each Remote
		If r\seen
			Color 80,160,255
			Rect r\x, r\y, 20, 20
			Text r\x, r\y - 14, r\name$
		EndIf
	Next
	Color 80,220,120
	Rect x, y, 20, 20
	Text x, y - 14, NetPlayerName(me)
	Flip
Wend

If lost
	Cls
	Color 255,255,255
	Text 10,10,"Session lost. Press a key."
	Flip
	FlushKeys
	WaitKey
EndIf
StopNetGame
End

Function FindRemote.Remote(id)
	For r.Remote = Each Remote
		If r\id = id Then Return r
	Next
	Return Null
End Function
