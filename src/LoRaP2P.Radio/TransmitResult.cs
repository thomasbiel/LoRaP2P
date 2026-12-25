namespace LoRaP2P.Radio;

public sealed record TransmitResult(TimeSpan? TimeOnAir, DateTimeOffset CompletedAt);