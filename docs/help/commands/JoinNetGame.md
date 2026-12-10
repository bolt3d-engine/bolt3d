Joins a network game of a given name that another machine hosts.

## Parameters

- `game_name$`: the name of the game, as the host gave it.
- `ip_address$`: where the host is: an IP address or a host name, with or without `:port`. An empty text looks for the game on the local network.

## Returns

1 when this machine joined the game, 0 when it did not: nothing was found, nothing answered, or the host refused (another name, or a full game).

## Things to know

- With an empty address it looks for one second, as `StartNetGame` does, but never hosts: it gives 0 when no game is found.
- Without a port it first asks that address for one second which port its game is on, then tries the ports 47700 to 47707 in turn. When nothing answers there, this can take about 43 seconds, and about 83 seconds when something accepts the connections but never answers.
- Calling it while a game is started stops the program with `Multiplayer game already started`.
- IPv6 addresses do not work with the default settings, since the game listens on IPv4 only.

## See also

- `HostNetGame`
- `StartNetGame`
- `StopNetGame`
- `CreateNetPlayer`

## Example

```bb
Graphics 640,480,0,2
If JoinNetGame("chat", "") = 0 Then RuntimeError "No game named 'chat' was found."
me = CreateNetPlayer("Guest " + Rand(100, 999))
SendNetMsg 1, "Hello", me
Print "Joined. Esc: quit"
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
