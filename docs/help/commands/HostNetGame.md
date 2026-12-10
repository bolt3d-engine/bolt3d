Hosts a network game of a given name, which other machines can then join.

## Parameters

- `game_name$`: the name of the game. A machine that joins must give the same name.

## Returns

2 when the game is hosted, 0 when it could not be: no port was free, or the name is longer than 255 bytes.

## Things to know

- The host listens on TCP port 47700, or the next free port up to 47707, and answers searches of `StartNetGame` and `JoinNetGame` on the UDP port of the same number. Windows may ask whether the program may use the network.
- A game holds up to 32 machines. Anyone on the network who knows the name can join.
- When the host leaves or its machine is lost, the game goes on: the remaining machine with the lowest number becomes host and receives message 102.
- Calling it while a game is started stops the program with `Multiplayer game already started`.

## See also

- `StartNetGame`
- `JoinNetGame`
- `StopNetGame`
- `CreateNetPlayer`

## Example

```bb
Graphics 640,480,0,2
If HostNetGame("chat") = 0 Then RuntimeError "The game could not be hosted."
me = CreateNetPlayer("Host")
Print "Hosting the game 'chat'. Esc: quit"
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
