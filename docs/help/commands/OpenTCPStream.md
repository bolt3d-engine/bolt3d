Connects to a TCP server and gives a stream for talking to it.

## Parameters

- `server$`: the server's address as text, such as "127.0.0.1", or a name such as "localhost", which is looked up.
- `server_port`: the port the server listens on, from 1 to 65535.
- `local_port`: the port to send from on this computer. Leave it out, or pass 0, to let the system choose.

## Returns

The handle of a new TCP stream, or 0 when no connection was made: the name has no IPv4 address, nothing listens on the port, `local_port` is in use, or the server did not answer in time.

## Things to know

- The program waits until the connection is made or has failed. A port where nothing listens fails quickly, after about 2 seconds on Windows.
- Only IPv4 addresses are used. A name with several takes the first.
- Ports keep only their lowest 16 bits.
- The stream reads and writes like a file: `WriteLine`, `ReadLine`, `ReadAvail`, `Eof` and the other stream commands. How long a read waits is set by `TCPTimeouts`.
- `Eof` gives 1 once the server has closed the connection and everything sent has been read, and -1 once the stream has failed.
- Close the stream with `CloseTCPStream`. A stream still open when the program ends is closed then.
- In Blitz3D the command waits as long as the system does. In Bolt it gives up after 21 seconds and returns 0.

## See also

- `CloseTCPStream`
- `CreateTCPServer`
- `AcceptTCPStream`
- `TCPTimeouts`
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
