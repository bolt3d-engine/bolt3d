# TCP and UDP over this computer's own address

One program plays both ends of a network connection. It starts a TCP server, connects to it as a client and takes the connection on the server's side, then the two ends send three lines each way. After that it sends one UDP message from one UDP stream to another. The window lists what each end read.

## What it uses of the network

Everything goes through 127.0.0.1, the address by which a computer reaches itself, so nothing leaves the computer. The server listens on TCP port 40123 and the receiving UDP stream on port 40124; while it runs, Windows may ask whether the program may use the network. If another program holds port 40123, the program stops with a message saying so. All connections are closed before the window shows the result, and the program writes no files.

## Keys

- Esc: quit.

## Commands to read about

- [CreateTCPServer](command:CreateTCPServer): starts a server on a port; [CloseTCPServer](command:CloseTCPServer) stops it.
- [OpenTCPStream](command:OpenTCPStream): connects to a server; [CloseTCPStream](command:CloseTCPStream) closes the connection.
- [AcceptTCPStream](command:AcceptTCPStream): takes a waiting connection on the server's side.
- [TCPTimeouts](command:TCPTimeouts): how long reads and accepts wait.
- [WriteLine](command:WriteLine): sends a line of text, read at the other end with [ReadLine](command:ReadLine).
- [TCPStreamIP](command:TCPStreamIP): with [TCPStreamPort](command:TCPStreamPort), who is at the other end; [DottedIP](command:DottedIP) shows the address as text.
- [CreateUDPStream](command:CreateUDPStream): a UDP stream on a port; [CloseUDPStream](command:CloseUDPStream) closes it.
- [SendUDPMsg](command:SendUDPMsg): sends what was written as one message; [RecvUDPMsg](command:RecvUDPMsg) receives one.
- [UDPTimeouts](command:UDPTimeouts): how long `RecvUDPMsg` waits.
- [CountHostIPs](command:CountHostIPs): with [HostIP](command:HostIP), turns "127.0.0.1" into the number `SendUDPMsg` needs.
- [UDPMsgPort](command:UDPMsgPort): the port the last message came from.
