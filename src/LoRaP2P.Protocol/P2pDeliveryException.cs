using LoRaP2P.Protocol.Frames;

namespace LoRaP2P.Protocol;

public sealed class P2pDeliveryException : Exception
{
    public P2pDeliveryException(P2pNodeId peer, uint sequenceNumber, int attempts)
        : base($"Peer {peer} did not acknowledge sequence {sequenceNumber} after {attempts} attempts.")
    {
        this.Peer = peer;
        this.SequenceNumber = sequenceNumber;
        this.Attempts = attempts;
    }

    public P2pNodeId Peer { get; }

    public uint SequenceNumber { get; }

    public int Attempts { get; }
}