Sets how long `RecvUDPMsg` waits for a message before it gives up and returns 0.

## Parameters

- `recv_timeout`: the time to wait, in milliseconds. 0 or less only looks for a message that has already arrived.

## Things to know

- Until this is called, the time is 0: `RecvUDPMsg` does not wait.
- The time applies at once to every UDP stream, those already open included, until the next call.
- The program waits while `RecvUDPMsg` waits: the window does not answer then. In a main loop, keep the time at 0 and call `RecvUDPMsg` each time round.
- It does not change how long `SendUDPMsg` may wait; that is the read time of `TCPTimeouts`.

## See also

- `RecvUDPMsg`
- `TCPTimeouts`
- `CreateUDPStream`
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
