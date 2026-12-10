Sets how long TCP reads and accepts wait before they give up.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'TCPTimeouts' is not implemented yet", and the editor marks the call.

## Parameters

- `read_millis`: the time to wait for data, in milliseconds.
- `accept_millis`: the time to wait for a connection, in milliseconds.
