Gives the port used by the computer at the other end of a TCP stream.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'TCPStreamPort' is not implemented yet", and the editor marks the call.

## Parameters

- `tcp_stream`: the handle of a TCP stream.
