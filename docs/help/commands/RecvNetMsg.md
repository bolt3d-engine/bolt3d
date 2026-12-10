Takes the next message of the network game, so that the `NetMsg` functions read it.

## Returns

1 when a message was taken, 0 when none is waiting.

## Things to know

- Call it in a loop every frame until it gives 0. A machine whose program stops taking messages for a long time leaves the game and receives 200.
- Messages come in the order they arrived. The game's own messages are 100 (a player joined; `NetMsgFrom` is the player), 101 (a player left), 102 (this machine is the host now) and 200 (the game is lost: nothing more arrives).
- After 200, sending and creating players fail. Call `StopNetGame` before starting another game.
- When it gives 0, `NetMsgType` gives 0, `NetMsgFrom` gives -1, `NetMsgTo` gives 0 and `NetMsgData` gives an empty text.
- Calling it without a game stops the program with `Multiplayer game not started`.

## See also

- `NetMsgType`
- `NetMsgFrom`
- `NetMsgTo`
- `NetMsgData`
- `SendNetMsg`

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
