using LoRaP2P.Protocol.Frames;

namespace LoRaP2P.Protocol;

public sealed record P2pReceivedMessage(
    P2pNodeId Sender,
    P2pAddress Recipient,
    uint SequenceNumber,
    byte[] Payload,
    int? RssiDbm,
    double? SnrDb,
    DateTimeOffset ReceivedAt,
    bool IsDuplicate);