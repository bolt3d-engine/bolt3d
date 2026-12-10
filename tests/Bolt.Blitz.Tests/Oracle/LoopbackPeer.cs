using System.Net.Sockets;
using Bolt.Blitz.Tests.Net;

namespace Bolt.Blitz.Tests.Oracle;

/// <summary>The other end of one program run's TCP stream: listens on 127.0.0.1 with a port the system chose, accepts one
/// connection, runs a script on it, then keeps what the program sent. One peer per run.</summary>
sealed class LoopbackPeer : IDisposable
{
    /// <summary>How long the peer waits for the program to connect, and then for it to close after the script.</summary>
    public const int LimitMillis = 30000;

    readonly Socket listener = LoopbackSockets.Listen();
    readonly MemoryStream received = new();

    public int Port => LoopbackSockets.PortOf(listener);

    /// <summary>Everything the program sent, read after the script until the program closed (or the script closed the
    /// connection itself). Complete once <see cref="Serve"/> has finished.</summary>
    public byte[] Received => received.ToArray();

    /// <summary>Accepts one connection (failing after <see cref="LimitMillis"/>), runs the script on it, then reads what the
    /// program sends until it closes.</summary>
    public async Task Serve(Func<Socket, Task> script)
    {
        Socket connection;
        using (var accept = new CancellationTokenSource(LimitMillis))
        {
            try { connection = await listener.AcceptAsync(accept.Token); }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"the program did not connect to the peer within {LimitMillis} ms");
            }
        }
        using (connection)
        {
            await script(connection);
            using var limit = new CancellationTokenSource(LimitMillis);
            var buffer = new byte[4096];
            try
            {
                for (int n; (n = await connection.ReceiveAsync(buffer, SocketFlags.None, limit.Token)) > 0;)
                    received.Write(buffer, 0, n);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"the program did not close its stream within {LimitMillis} ms after the script");
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException)
            {
                // the script closed or reset the connection, or the program's end reset it
            }
        }
    }

    public void Dispose() => listener.Dispose();
}
