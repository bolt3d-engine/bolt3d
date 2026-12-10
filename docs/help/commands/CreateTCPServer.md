Starts a TCP server that listens on a port for connections, and gives its handle.

## Parameters

- `port`: the port to listen on, from 1 to 65535. Only the lowest 16 bits count, so 65536 more than a port is the same port.

## Returns

The handle of the server, or 0 when it cannot listen on the port, most often because another program already uses it.

## Things to know

- The server listens on every network address of the computer, so other computers can connect as well as this one. Windows may ask whether the program may use the network.
- Connections wait until `AcceptTCPStream` takes them, one at a time, as streams.
- A port of 0 makes the system choose a free port, but no command tells which, so a client cannot find it. Choose a port yourself.
- Close the server with `CloseTCPServer`. A server still open when the program ends is closed then.

## See also

- `AcceptTCPStream`
- `CloseTCPServer`
- `OpenTCPStream`
- `TCPTimeouts`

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
