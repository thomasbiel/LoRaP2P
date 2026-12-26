using LoRaP2P.Protocol.Frames;

namespace LoRaP2P.Protocol.Peers;

public sealed record PeerSnapshot(
    P2pNodeId NodeId,
    DateTimeOffset? LastReceivedAt,
    int? LastRssiDbm,
    double? LastSnrDb,
    uint? LastSequenceNumber);