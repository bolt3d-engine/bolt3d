Gives the player that the message `RecvNetMsg` took last was sent to.

## Returns

The receiving player's number, or 0 for a message to everyone, for the game's own messages, and when no message was taken.

## See also

- `RecvNetMsg`
- `NetMsgFrom`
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
		If NetMsgType() = 1
			If NetMsgTo() = 0 Then Print "To everyone: " + NetMsgData() Else Print "To " + NetPlayerName(NetMsgTo()) + ": " + NetMsgData()
		EndIf
	Wend
	Delay 20
Wend
StopNetGame
End
```

This example has no Run button because it opens network ports. Run it twice from the editor or with `bolt run` to see two machines talk.
