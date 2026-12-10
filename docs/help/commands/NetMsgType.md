Gives the kind of the message that `RecvNetMsg` took last.

## Returns

The type the sender gave, or one of the game's own: 100 (a player joined), 101 (a player left), 102 (this machine is the host now), 200 (the game is lost). 0 when no message was taken.

## Things to know

- Types 1 to 99 are free for the program. The type travels as one signed byte, so a type of 128 to 255 arrives as a negative number. 100, 101, 102 and 200 are the game's own messages: a program should not send them.

## See also

- `RecvNetMsg`
- `NetMsgFrom`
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
