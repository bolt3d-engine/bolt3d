Waits for a program on another computer to connect to a TCP server, and gives a stream for talking to it.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'AcceptTCPStream' is not implemented yet", and the editor marks the call.

## Parameters

- `tcp_server`: the handle of a TCP server.
