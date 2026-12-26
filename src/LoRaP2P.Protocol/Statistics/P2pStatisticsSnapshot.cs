namespace LoRaP2P.Protocol.Statistics;

public sealed record P2pStatisticsSnapshot(
    long DataFramesSent,
    long DataFramesReceived,
    long AcksSent,
    long AcksReceived,
    long Retries,
    long AckTimeouts,
    long Duplicates,
    long CrcErrors,
    long InvalidFramesDropped,
    long ForeignFramesDropped,
    long DeliveryFailures);