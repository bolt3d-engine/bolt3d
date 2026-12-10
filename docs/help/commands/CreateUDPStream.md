Opens a UDP stream on a port, for sending and receiving single messages without a connection.

## Parameters

- `port`: the port to receive on, from 1 to 65535; only its lowest 16 bits count. Leave it out, or pass 0, to let the system choose a free port, which `UDPStreamPort` then tells.

## Returns

The handle of the stream, or 0 when the port cannot be used, most often because another program already has it.

## Things to know

- The stream receives on every network address of the computer, so other computers can send to it. Windows may ask whether the program may use the network.
- The Write commands (`WriteString`, `WriteInt` and the rest) collect a message; `SendUDPMsg` sends it. `RecvUDPMsg` receives a message, which the Read commands then read.
- A new stream has nothing to read, so its `Eof` gives 1.
- Close the stream with `CloseUDPStream`. A stream still open when the program ends is closed then.

## See also

- `SendUDPMsg`
- `RecvUDPMsg`
- `CloseUDPStream`
- `UDPStreamPort`
- `UDPTimeouts`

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
