Gives the port that a UDP stream receives on.

## Parameters

- `udp_stream`: the handle that `CreateUDPStream` gave.

## Returns

The port as a whole number.

## Things to know

- When the stream was made with port 0, or without one, this tells the port the system chose. Another program needs it to send here.
- A message sent from this stream carries this port as its sender's port, which the receiver reads with `UDPMsgPort`.
- A handle that is not an open UDP stream stops the program with `UDP Stream does not exist`. In Blitz3D only debug mode checks the handle.

## See also

- `CreateUDPStream`
- `UDPStreamIP`
- `UDPMsgPort`
- `SendUDPMsg`

## Example

```bb
UDPTimeouts 1000                   ; RecvUDPMsg waits up to 1 second
receiver = CreateUDPStream(40124)
sender = CreateUDPStream()         ; the system chooses its port
If receiver = 0 Or sender = 0 Then RuntimeError "A UDP stream could not be made."
n = CountHostIPs("127.0.0.1")
loopback = HostIP(1)               ; 127.0.0.1 as one number

Print "The sender has port " + UDPStreamPort(sender) + " and address " + UDPStreamIP(sender)
WriteString sender, "Hello"
WriteInt sender, 42
SendUDPMsg sender, loopback, 40124

If RecvUDPMsg(receiver)
	Print "A message from " + DottedIP(UDPMsgIP(receiver)) + ", port " + UDPMsgPort(receiver)
	Print ReadString(receiver) + " " + ReadInt(receiver)
Else
	Print "No message came within a second."
EndIf

CloseUDPStream sender
CloseUDPStream receiver
```

This example has no Run button because it opens network ports. It sends only to itself, through 127.0.0.1.
