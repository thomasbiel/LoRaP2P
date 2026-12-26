namespace LoRaP2P.Protocol;

public sealed record P2pBroadcastResult(
    uint SequenceNumber,
    TimeSpan? TimeOnAir,
    DateTimeOffset CompletedAt);