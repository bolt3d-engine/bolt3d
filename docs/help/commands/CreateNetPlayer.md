Adds a player of this machine to the network game and gives back its number.

## Parameters

- `name$`: the player's name, as `NetPlayerName` gives it on every machine.

## Returns

The player's number, or 0 when no player could be made: the name is longer than 255 bytes, this machine already has 64 players, or the game was lost.

## Things to know

- The other machines receive message 100 with the new player's number as `NetMsgFrom`.
- A player number is not 0, and is never given again in the same game.
- A machine may have several players. A message to everyone reaches each machine once, however many players it has.
- Calling it without a game stops the program with `Multiplayer game not started`.

## See also

- `DeleteNetPlayer`
- `NetPlayerName`
- `NetPlayerLocal`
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
