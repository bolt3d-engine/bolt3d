Sets how long a UDP receive waits for a message before it gives up.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'UDPTimeouts' is not implemented yet", and the editor marks the call.

## Parameters

- `recv_timeout`: the time to wait, in milliseconds.
