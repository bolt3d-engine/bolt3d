Tells whether a player of the network game belongs to this machine.

## Parameters

- `player`: the number of a player.

## Returns

1 when the player was created on this machine with `CreateNetPlayer` and is still there, 0 otherwise (also without a game).

## See also

- `CreateNetPlayer`
- `NetPlayerName`
- `DeleteNetPlayer`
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
Print NetPlayerName(me) + " is local: " + NetPlayerLocal(me)
While Not KeyHit(1)
	While RecvNetMsg()
		If NetMsgType() = 100 Then Print NetPlayerName(NetMsgFrom()) + " joined, local: " + NetPlayerLocal(NetMsgFrom())
	Wend
	Delay 20
Wend
StopNetGame
End
```

This example has no Run button because it opens network ports. Run it twice from the editor or with `bolt run` to see two machines talk.
