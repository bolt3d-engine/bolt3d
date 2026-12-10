Sends the contents of a UDP stream as one message to another computer.

Bolt does not have this command. A program that calls it stops at that line with the error "Command 'SendUDPMsg' is not implemented yet", and the editor marks the call.

## Parameters

- `udp_stream`: the handle of a UDP stream.
- `dest_ip`: the address of the computer to send to.
- `dest_port`: the port to send to; 0 uses the stream's own port.
