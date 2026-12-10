Gives the network address that sent the last message `RecvUDPMsg` received on a UDP stream.

## Parameters

- `udp_stream`: the handle that `CreateUDPStream` gave.

## Returns

The address as one whole number, its first byte highest: 127.0.0.1 is 2130706433. `DottedIP` turns it into text.

## Things to know

- It is the same number that `RecvUDPMsg` returned for the message. Pass it to `SendUDPMsg`, with `UDPMsgPort`, to answer the sender.
- Before the first message it gives the stream's own address, as `UDPStreamIP` does. A call of `RecvUDPMsg` that finds no message leaves it unchanged.
- A handle that is not an open UDP stream stops the program with `UDP Stream does not exist`. In Blitz3D only debug mode checks the handle.

## See also

- `UDPMsgPort`
- `RecvUDPMsg`
- `SendUDPMsg`
- `DottedIP`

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
