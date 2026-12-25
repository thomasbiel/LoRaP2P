namespace LoRaP2P.Radio.Rfm9x;

internal static class Rfm9xBits
{
    public const byte LongRangeMode = 0x80;
    public const byte LowFrequencyMode = 0x08;
    public const byte ModeSleep = 0x00;
    public const byte ModeStandby = 0x01;
    public const byte ModeTransmit = 0x03;
    public const byte ModeReceiveContinuous = 0x05;
    public const byte ModeChannelActivityDetection = 0x07;
    public const byte Dio0RxDone = 0x00;
    public const byte Dio0TxDone = 0x40;
    public const byte Dio0CadDone = 0x80;
    public const byte IrqRxDone = 0x40;
    public const byte IrqPayloadCrcError = 0x20;
    public const byte IrqTxDone = 0x08;
    public const byte IrqCadDone = 0x04;
    public const byte IrqCadDetected = 0x01;
    public const byte IrqClearAll = 0xFF;
    public const byte HopChannelPayloadCrc = 0x40;
    public const byte VersionExpected = 0x12;
}