Gives the name of a player of the network game.

## Parameters

- `player`: the number of a player.

## Returns

The name the player was created with. Player 0 gives `<all>`, and a number this machine does not know gives `<unknown>`.

## Things to know

- A player of another machine is known from the moment `RecvNetMsg` gave its message 100 until the message 101 for it.
- It works without a game too, and then gives `<all>` or `<unknown>`.

## See also

- `CreateNetPlayer`
- `NetPlayerLocal`
- `NetMsgFrom`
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
