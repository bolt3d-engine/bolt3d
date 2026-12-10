Sends a message from a player of this machine to another player, or to all players.

## Parameters

- `type`: what kind of message it is. The receiver reads it with `NetMsgType`. Types 1 to 99 are free for the program.
- `msg$`: the text of the message, up to 1 MiB.
- `from_player`: the sending player, which must belong to this machine.
- `to_player`: the receiving player; 0, or leaving it out, sends to every player on the other machines.
- `reliable`: 1, or leaving it out, makes sure the message arrives; 0 lets it be dropped when the receiver falls behind.

## Returns

1 when the message was accepted for sending, 0 when it was not: the sender is not a player of this machine, the receiver is unknown, the text is too long, or the game was lost.

## Things to know

- Messages from one player arrive in the order they were sent. They travel through the host.
- The type travels as one signed byte, so 128 to 255 arrive as negative numbers. 100, 101, 102 and 200 are the game's own messages: a program should not send them. Type 0 is never handed out by `RecvNetMsg`.
- A message to a player of this machine gives 1 but is not delivered. A message to everyone does not come back to the sending machine.
- The text travels as one byte per character: a character beyond those of Latin-1 arrives as `?`.
- Calling it without a game stops the program with `Multiplayer game not started`.

## See also

- `RecvNetMsg`
- `NetMsgType`
- `NetMsgData`
- `CreateNetPlayer`

## Example

```bb
Graphics 640,480,0,2
result = StartNetGame()
If result = 0 Then RuntimeError "No net game could be hosted or joined."
If result = 2 Then Print "Hosting the game." Else Print "Joined a game."
me = CreateNetPlayer("Player " + Rand(100, 999))
SendNetMsg 1, "Hello", me
Print "Esc: quit"
Print "Space: say hello to everyone"
While Not KeyHit(1)
	If KeyHit(57) Then SendNetMsg 1, "Hello at " + CurrentTime$(), me
	While RecvNetMsg()
		If NetMsgType() = 1 Then Print NetPlayerName(NetMsgFrom()) + ": " + NetMsgData()
	Wend
	Delay 20
Wend
StopNetGame
End
```

This example has no Run button because it opens network ports. Run it twice from the editor or with `bolt run` to see two machines talk.
