Receives the next waiting message on a UDP stream.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'RecvUDPMsg' is not implemented yet", and the editor marks the call.

## Parameters

- `udp_stream`: the handle of a UDP stream.
