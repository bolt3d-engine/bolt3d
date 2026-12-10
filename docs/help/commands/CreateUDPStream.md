Opens a UDP stream, which sends and receives separate messages without a connection.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'CreateUDPStream' is not implemented yet", and the editor marks the call.

## Parameters

- `port`: the port to use on this computer; 0 lets the system choose.
