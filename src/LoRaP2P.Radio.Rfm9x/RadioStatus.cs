namespace LoRaP2P.Radio.Rfm9x;

public sealed record RadioStatus(byte ChipVersion, RadioMode Mode, byte IrqFlags, RadioConfiguration Configuration);