Sends everything written to a UDP stream since the last send as one message to an address and port.

## Parameters

- `udp_stream`: the handle that `CreateUDPStream` gave.
- `dest_ip`: the address to send to, as one number. `HostIP` after `CountHostIPs("127.0.0.1")` gives this computer's own address; `UDPMsgIP` gives the sender of the last message received.
- `dest_port`: the port to send to. Leave it out, or pass 0, to send to the same port as this stream's own. Only its lowest 16 bits count.

## Things to know

- Write the message first with the Write commands (`WriteString`, `WriteInt` and the rest). A send empties what was written, so the next message starts afresh.
- A message is one piece: it arrives whole or not at all. Over a real network a message can be lost, and two can arrive in another order than they were sent.
- When a send fails, `Eof` of the stream gives -1, and the stream sends and receives nothing more. An address of 0 always fails.
- A send waits when the system has no room for the message, at most the read time of `TCPTimeouts` (10 seconds when that is 0 or less), and then fails. In Blitz3D it can wait forever.
- In Blitz3D, leaving out the port sends to a different port than the stream's own (8080 goes to 36895); Bolt sends to the stream's own port.
- A handle that is not an open UDP stream stops the program with `UDP Stream does not exist`. In Blitz3D only debug mode checks the handle.

## See also

- `RecvUDPMsg`
- `CreateUDPStream`
- `UDPMsgIP`
- `HostIP`
- `WriteString`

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
