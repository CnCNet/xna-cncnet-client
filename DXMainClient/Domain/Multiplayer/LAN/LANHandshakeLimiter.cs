#nullable enable
using System.Threading;

namespace DTAClient.Domain.Multiplayer.LAN;

/// <summary>
/// Limits how many LAN clients can be connected at once without having completed the join handshake.
/// </summary>
public sealed class LANHandshakeLimiter
{
    private const int MAX_PENDING_HANDSHAKES = 16;

    private int pendingCount;

    /// <summary>
    /// Reserves a handshake slot.
    /// Returns false if all slots are taken. Call <see cref="End"/> when the handshake is over.
    /// </summary>
    public bool TryBegin()
    {
        if (Interlocked.Increment(ref pendingCount) > MAX_PENDING_HANDSHAKES)
        {
            Interlocked.Decrement(ref pendingCount);
            return false;
        }

        return true;
    }

    public void End() => Interlocked.Decrement(ref pendingCount);
}
