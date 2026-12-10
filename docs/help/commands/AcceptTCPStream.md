Takes the next connection waiting at a TCP server and gives a stream for talking to the program at the other end.

## Parameters

- `tcp_server`: the handle that `CreateTCPServer` gave.

## Returns

The handle of a new TCP stream, or 0 when no connection came within the accept timeout.

## Things to know

- The accept timeout is the second value of `TCPTimeouts`. It starts at 0, so the command only looks and returns at once. Call it once each time round the main loop to take new players as they come.
- Each call takes one connection. When several wait, call it again for each.
- Before it looks, it lets the window take care of its events, as `Delay` does.
- The stream reads and writes like a file: `WriteLine`, `ReadLine`, `ReadAvail` and the other stream commands. `TCPStreamIP` and `TCPStreamPort` tell who connected.
- Close the stream with `CloseTCPStream` when done. `CloseTCPServer` also closes every stream the server accepted.
- A handle that is not an open TCP server stops the program with `TCP Server does not exist`.
- In Blitz3D a negative accept timeout breaks the server for good. In Bolt it acts as 0. Blitz3D also checks the handle only in debug mode.

## See also

- `CreateTCPServer`
- `OpenTCPStream`
- `TCPTimeouts`
- `CloseTCPStream`
- `TCPStreamIP`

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
