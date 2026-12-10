Sets how long reads from TCP streams wait for data and how long `AcceptTCPStream` waits for a connection.

## Parameters

- `read_millis`: how long one read may wait for its data, in milliseconds. 0 or less reads only what has already arrived.
- `accept_millis`: how long `AcceptTCPStream` waits for a connection, in milliseconds. 0 or less only looks.

## Things to know

- Until this is called, reads wait up to 10000 milliseconds and `AcceptTCPStream` does not wait.
- The times apply at once to every TCP stream and server, those already open included, until the next call.
- The program waits during a read: a long timeout stops the window from answering while no data comes.
- A read that does not get all its data in time fails the stream. It gives what it got (0 for a number when nothing arrived), `Eof` gives -1, and every later read of that stream gives 0 or an empty string.
- A write gives up when none of it can go out for the read time (10 seconds when that is 0 or less), and fails the stream the same way. A reader that is slow but keeps reading never makes a write give up. In Blitz3D a write can wait forever on a peer that stops reading.
- In Blitz3D a negative accept time breaks the server for good. In Bolt it acts as 0.

## See also

- `AcceptTCPStream`
- `OpenTCPStream`
- `UDPTimeouts`
- `Eof`
- `ReadAvail`

## Example

```bb
TCPTimeouts 500, 2000              ; reads wait 0.5 seconds, AcceptTCPStream 2 seconds
server = CreateTCPServer(40123)
If server = 0 Then RuntimeError "Port 40123 is in use."
client = OpenTCPStream("127.0.0.1", 40123)
other = AcceptTCPStream(server)
If client = 0 Or other = 0 Then RuntimeError "The connection failed."

WriteInt client, 7
Print "First read: " + ReadInt(other) + ", Eof " + Eof(other)

start = MilliSecs()
value = ReadInt(other)             ; nothing more was sent
Print "Second read: " + value + " after " + (MilliSecs() - start) + " ms, Eof " + Eof(other)

CloseTCPStream client
CloseTCPServer server
```

This example has no Run button because it opens a network port. It connects only to itself, through 127.0.0.1.
