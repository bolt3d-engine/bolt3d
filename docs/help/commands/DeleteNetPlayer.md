Takes a player out of the network game.

## Parameters

- `player`: the number of a player, as `CreateNetPlayer` or `NetMsgFrom` gave it.

## Things to know

- A player of this machine leaves the game: the other machines receive message 101 for it.
- A player of another machine is only forgotten here. It stays in the game for the others.
- A number that is no player does nothing.
- Calling it without a game stops the program with `Multiplayer game not started`.

## See also

- `CreateNetPlayer`
- `NetPlayerLocal`
- `StopNetGame`
- `NetPlayerName`

## Example

```bb
Graphics 640,480,0,2
result = StartNetGame()
If result = 0 Then RuntimeError "No net game could be hosted or joined."
If result = 2 Then Print "Hosting the game." Else Print "Joined a game."
me = CreateNetPlayer("Player " + Rand(100, 999))
SendNetMsg 1, "Hello", me
Print "Esc: quit"
Print "Space: leave and come back as a new player"
While Not KeyHit(1)
	If KeyHit(57)
		DeleteNetPlayer me
		me = CreateNetPlayer("Player " + Rand(100, 999))
		Print "Now " + NetPlayerName(me)
	EndIf
	While RecvNetMsg()
		If NetMsgType() = 100 Then Print NetPlayerName(NetMsgFrom()) + " joined"
		If NetMsgType() = 101 Then Print "A player left"
	Wend
	Delay 20
Wend
StopNetGame
End
```

This example has no Run button because it opens network ports. Run it twice from the editor or with `bolt run` to see two machines talk.
