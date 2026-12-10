Opens a TCP connection to a server on another computer and gives a stream for it.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'OpenTCPStream' is not implemented yet", and the editor marks the call.

## Parameters

- `server$`: the address of the server.
- `server_port`: the port the server listens on.
- `local_port`: the port to use on this computer; 0 lets the system choose.
