Leaves the network game, so that another can be started or joined afterwards.

## Things to know

- The other machines receive message 101 for every player of this machine. When this machine was the host, another becomes host.
- It waits up to about a second for what was sent to go out.
- The players of the game are forgotten: `NetPlayerName` gives `<unknown>` for them afterwards.
- Without a game it does nothing. The end of the program leaves the game too.

## See also

- `StartNetGame`
- `HostNetGame`
- `JoinNetGame`
- `DeleteNetPlayer`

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
