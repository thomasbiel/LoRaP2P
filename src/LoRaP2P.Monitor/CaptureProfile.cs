using System.Text.Json.Serialization;

namespace LoRaP2P.Monitor;

[JsonDerivedType(typeof(Rfm9xCaptureProfile))]
[JsonDerivedType(typeof(WaveshareCaptureProfile))]
internal abstract record CaptureProfile(MonitorHat Hat, double FrequencyHertz);