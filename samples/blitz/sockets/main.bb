; sockets - a Bolt example program, written for this project (Apache 2.0 licence, like the rest of the repository).
;
; Shows: TCP and UDP sockets. One program is both ends of a TCP connection over 127.0.0.1, this computer's own
; address: it starts a server (CreateTCPServer), connects to it (OpenTCPStream), takes the connection on the server's
; side (AcceptTCPStream) and sends lines each way (WriteLine, ReadLine). Then it sends one UDP message to itself
; (CreateUDPStream, WriteString, SendUDPMsg, RecvUDPMsg, ReadString). Nothing leaves this computer, but the server
; listens on port 40123, so Windows may ask whether the program may use the network. Keys: Esc quits.
;
; Run it from the repository root:
;   dotnet run --project tools/Bolt.Cli -- run samples/blitz/sockets/main.bb

Graphics 640, 480, 0, 2
SetBuffer BackBuffer()
AppTitle "Bolt sockets example"

Const PORT = 40123, UDP_PORT = 40124
Dim lines$(20)
count = 0

; TCP: a server, a client connected to it, and the server's end of that connection.
TCPTimeouts 2000, 2000                          ; reads and AcceptTCPStream wait up to 2 seconds
server = CreateTCPServer(PORT)
If server = 0 Then RuntimeError "Port " + PORT + " is in use by another program."
client = OpenTCPStream("127.0.0.1", PORT)
If client = 0 Then RuntimeError "The connection to the server failed."
other = AcceptTCPStream(server)
If other = 0 Then RuntimeError "The server saw no connection."
lines(count) = "TCP: the server sees a client at " + DottedIP(TCPStreamIP(other)) + ", port " + TCPStreamPort(other) : count = count + 1

For i = 1 To 3
	WriteLine client, "Line " + i + " from the client"
	lines(count) = "Server read:  " + ReadLine(other) : count = count + 1
	WriteLine other, "Reply " + i + " from the server"
	lines(count) = "Client read:  " + ReadLine(client) : count = count + 1
Next
CloseTCPStream client
CloseTCPServer server                           ; also closes the stream it accepted

; UDP: one stream sends a message, the other receives it.
UDPTimeouts 2000                                ; RecvUDPMsg waits up to 2 seconds
receiver = CreateUDPStream(UDP_PORT)
sender = CreateUDPStream()                      ; the system chooses this one's port
If receiver = 0 Or sender = 0 Then RuntimeError "A UDP stream could not be made."
n = CountHostIPs("127.0.0.1")
loopback = HostIP(1)                            ; 127.0.0.1 as one number
WriteString sender, "Hello over UDP"
SendUDPMsg sender, loopback, UDP_PORT
If RecvUDPMsg(receiver)
	lines(count) = "UDP: a message from port " + UDPMsgPort(receiver) + ": " + ReadString(receiver)
Else
	lines(count) = "UDP: no message came."
EndIf
count = count + 1
CloseUDPStream sender
CloseUDPStream receiver

While Not KeyHit(1)
	Cls
	Color 255, 255, 255
	Text 20, 15, "One program, both ends of the connection (127.0.0.1)"
	Text 20, 35, "Esc: quit"
	Color 200, 255, 200
	For i = 0 To count - 1
		Text 20, 70 + i * 20, lines(i)
	Next
	Flip
Wend
End
