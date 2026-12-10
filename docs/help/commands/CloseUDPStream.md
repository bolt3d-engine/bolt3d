Closes a UDP stream and frees its port.

## Parameters

- `udp_stream`: the handle that `CreateUDPStream` gave.

## Things to know

- Anything written but not yet sent with `SendUDPMsg` is dropped, and so is the rest of the last message received.
- The handle no longer exists afterwards: using it again stops the program with `UDP Stream does not exist`. The same message comes for any handle that is not an open UDP stream.
- A stream still open when the program ends is closed then.
- In Blitz3D only debug mode checks the handle.

## See also

- `CreateUDPStream`
- `SendUDPMsg`
- `RecvUDPMsg`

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
