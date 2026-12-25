namespace LoRaP2P.Radio;

public sealed record ReceivedPacket(byte[] Payload, bool? IsCrcValid, int? PacketRssiDbm, double? PacketSnrDb);