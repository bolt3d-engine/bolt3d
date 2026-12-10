Starts a network game for several players: it looks for a game of this program on the local network and joins it, or hosts one when there is none.

## Returns

2 when this machine hosts the game, 1 when it joined one, 0 when it could do neither.

## Things to know

- Blitz3D shows a dialog here. Bolt shows none. It names the game after `AppTitle`, or after the program's file name when there is no title, and looks for a game of that name for one second.
- No game found: it hosts one and gives 2. One found: it joins it and gives 1. Several found: it lists their addresses and asks for a number at the text cursor; anything but a number of the list gives 0.
- `bolt run` can skip the search: `--net-host` hosts at once, `--net-join <address>` joins the game at that address, and `--net-port <n>` sets the first port.
- Two copies started on one machine within the same second both host, because neither has found the other yet.
- The game runs over TCP on port 47700, or the next free port up to 47707. Windows may ask whether the program may use the network.
- Calling it while a game is started, even one that was lost with message 200, stops the program with `Multiplayer game already started`. Call `StopNetGame` first.

## See also

- `HostNetGame`
- `JoinNetGame`
- `StopNetGame`
- `CreateNetPlayer`
- `RecvNetMsg`

## Example

```bb
Graphics 640,480,0,2
result = StartNetGame()
If result = 0 Then RuntimeError "No net game could be hosted or joined."
If result = 2 Then Print "Hosting the game." Else Print "Joined a game."
me = CreateNetPlayer("Player " + Rand(100, 999))
SendNetMsg 1, "Hello", me
Print "Esc: quit"
While Not KeyHit(1)
	While RecvNetMsg()
		Select NetMsgType()
		Case 1
			Print NetPlayerName(NetMsgFrom()) + ": " + NetMsgData()
		Case 100
			Print NetPlayerName(NetMsgFrom()) + " joined"
		Case 101
			Print "A player left"
		Case 102
			Print "This machine is the host now"
		Case 200
			Print "The game is lost"
		End Select
	Wend
	Delay 20
Wend
StopNetGame
End
```

This example has no Run button because it opens network ports. Run it twice from the editor or with `bolt run` to see two machines talk.
