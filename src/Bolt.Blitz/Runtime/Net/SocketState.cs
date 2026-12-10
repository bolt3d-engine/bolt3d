namespace Bolt.Blitz;

/// <summary>What a run's socket commands share; made only when one of them runs.</summary>
internal sealed class SocketState
{
    public SocketTimeouts Timeouts { get; } = new();

    /// <summary>The addresses CountHostIPs found last, which HostIP indexes (from 1).</summary>
    public List<int> HostIps { get; } = new();
}
