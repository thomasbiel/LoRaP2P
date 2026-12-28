namespace LoRaP2P.Monitor;

internal sealed record ScanStep(CaptureProfile Profile, Func<CancellationToken, Task> TuneAsync);