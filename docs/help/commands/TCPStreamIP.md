Gives the network address of the program at the other end of a TCP stream, as one number.

## Parameters

- `tcp_stream`: the handle that `OpenTCPStream` or `AcceptTCPStream` gave.

## Returns

The address as one whole number, its first byte highest: 127.0.0.1 is 2130706433. `DottedIP` turns it into text.

## Things to know

- For a stream from `AcceptTCPStream` it is the address of the client that connected; for one from `OpenTCPStream` it is the server's.
- The address is read once, when the stream is made, so it stays the same after the other end closes.
- Addresses from 128.0.0.0 upwards give negative numbers.
- A handle that is not an open TCP stream stops the program with `TCP Stream does not exist`. In Blitz3D only debug mode checks the handle.

## See also

- `TCPStreamPort`
- `DottedIP`
- `AcceptTCPStream`
- `OpenTCPStream`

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
