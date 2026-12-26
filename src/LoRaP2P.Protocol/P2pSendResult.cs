using LoRaP2P.Protocol.Frames;

namespace LoRaP2P.Protocol;

public sealed record P2pSendResult(
    P2pNodeId Peer,
    uint SequenceNumber,
    int Attempts,
    TimeSpan? LastTimeOnAir,
    TimeSpan AckLatency);