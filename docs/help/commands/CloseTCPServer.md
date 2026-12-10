Closes a TCP server so that it takes no more connections.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'CloseTCPServer' is not implemented yet", and the editor marks the call.

## Parameters

- `tcp_server`: the handle of a TCP server.
