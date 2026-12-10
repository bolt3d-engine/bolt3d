Gives the text of the message that `RecvNetMsg` took last.

## Returns

The text the sender gave. It is empty for the game's own messages and when no message was taken.

## Things to know

- The text arrives as the sender wrote it, one byte per character. To send numbers, join them into a text and cut it apart with `Instr`, `Left` and `Mid`.

## See also

- `RecvNetMsg`
- `SendNetMsg`
- `NetMsgType`
- `NetMsgFrom`

## Example

```bb
Graphics 640,480,0,2
result = StartNetGame()
If result = 0 Then RuntimeError "No net game could be hosted or joined."
If result = 2 Then Print "Hosting the game." Else Print "Joined a game."
me = CreateNetPlayer("Player " + Rand(100, 999))
SendNetMsg 1, "Hello", me
Print "Esc: quit"
SendNetMsg 2, "320,240", me
While Not KeyHit(1)
	While RecvNetMsg()
		If NetMsgType() = 2
			comma = Instr(NetMsgData(), ",")
			If comma > 0 Then Print "At " + Left(NetMsgData(), comma - 1) + " " + Mid(NetMsgData(), comma + 1)
		EndIf
	Wend
	Delay 20
Wend
StopNetGame
End
```

This example has no Run button because it opens network ports. Run it twice from the editor or with `bolt run` to see two machines talk.
