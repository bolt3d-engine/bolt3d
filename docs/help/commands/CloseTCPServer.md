Closes a TCP server, so that it takes no more connections, and closes every stream it accepted.

## Parameters

- `tcp_server`: the handle that `CreateTCPServer` gave.

## Things to know

- The streams that `AcceptTCPStream` gave from this server are closed too, and their handles no longer exist: using one stops the program with `TCP Stream does not exist`. Streams opened with `OpenTCPStream` are not touched.
- A handle that is not an open TCP server stops the program with `TCP Server does not exist`.
- A server still open when the program ends is closed then.
- In Blitz3D only debug mode checks the handle.

## See also

- `CreateTCPServer`
- `AcceptTCPStream`
- `CloseTCPStream`

## Example

```bb
TCPTimeouts 10000, 2000            ; AcceptTCPStream waits up to 2 seconds
server = CreateTCPServer(40123)
If server = 0 Then RuntimeError "Port 40123 is in use."
client = OpenTCPStream("127.0.0.1", 40123)
If client = 0 Then RuntimeError "The connection failed."
other = AcceptTCPStream(server)
If other = 0 Then RuntimeError "No connection came."

Print "The client is connected to " + DottedIP(TCPStreamIP(client)) + ", port " + TCPStreamPort(client)
Print "The server sees the client at " + DottedIP(TCPStreamIP(other)) + ", port " + TCPStreamPort(other)

WriteLine client, "Hello, server"
Print "The server read: " + ReadLine(other)
WriteLine other, "Hello, client"
Print "The client read: " + ReadLine(client)

CloseTCPStream client
CloseTCPServer server              ; closes the accepted stream too
```

This example has no Run button because it opens a network port. It connects only to itself, through 127.0.0.1.
