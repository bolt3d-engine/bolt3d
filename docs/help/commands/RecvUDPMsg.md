Receives the next message waiting at a UDP stream, so that the Read commands read it.

## Parameters

- `udp_stream`: the handle that `CreateUDPStream` gave.

## Returns

The address of the computer that sent the message, as one number, or 0 when no message came in time. 127.0.0.1 is 2130706433, so a message from this computer never gives 0.

## Things to know

- How long it waits is set by `UDPTimeouts`. It starts at 0, so the command only looks and returns at once. Call it in a loop until it gives 0 to take every waiting message.
- Read the message with `ReadString`, `ReadInt` and the other Read commands, in the order it was written. `ReadAvail` gives the bytes left and `Eof` gives 1 once it is all read.
- Each message replaces the one before, even a part not yet read. When no message comes, the one before stays as it was.
- `UDPMsgIP` and `UDPMsgPort` tell where the message came from, to send an answer there.
- Once the stream has failed, it gives 0 every time.
- A handle that is not an open UDP stream stops the program with `UDP Stream does not exist`. In Blitz3D only debug mode checks the handle.

## See also

- `SendUDPMsg`
- `UDPTimeouts`
- `UDPMsgIP`
- `UDPMsgPort`
- `ReadAvail`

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
