Closes a TCP stream, ending the connection to the program at the other end.

## Parameters

- `tcp_stream`: the handle that `OpenTCPStream` or `AcceptTCPStream` gave.

## Things to know

- What was already written still goes out. The other end can read it, and its `Eof` then gives 1.
- The handle no longer exists afterwards: using it again stops the program with `TCP Stream does not exist`.
- The same message comes for a handle that is not an open TCP stream, including one closed by `CloseTCPServer`.
- A stream still open when the program ends is closed then.
- In Blitz3D only debug mode checks the handle.

## See also

- `OpenTCPStream`
- `AcceptTCPStream`
- `CloseTCPServer`
- `Eof`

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
