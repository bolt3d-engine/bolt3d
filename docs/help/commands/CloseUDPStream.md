Closes a UDP stream, which is used to send and receive messages without a connection.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'CloseUDPStream' is not implemented yet", and the editor marks the call.

## Parameters

- `udp_stream`: the handle of a UDP stream.
