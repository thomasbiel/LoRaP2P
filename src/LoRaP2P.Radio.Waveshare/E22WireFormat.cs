namespace LoRaP2P.Radio.Waveshare;

// Wire format emitted by the E22-900T22S in transparent mode:
//   2C 12 (A0 ^ keyLow ^ xor) (01 ^ keyHigh ^ xor) NETID ADDH ADDL LEN
//   followed by LEN UART bytes XORed with (12 ^ keyHigh ^ keyLow).
// xor is the XOR of all unencrypted UART bytes. Frame length is 8 + LEN.
internal static class E22WireFormat
{
    internal const int HeaderLength = 8;
    internal const int MaximumPayloadLength = 240;

    public static byte[] Encode(ReadOnlySpan<byte> payload, E22CompatibilityConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (payload.Length is < 1 or > MaximumPayloadLength)
        {
            throw new ArgumentOutOfRangeException(nameof(payload),
                $"E22 payloads must contain 1 to {MaximumPayloadLength} bytes.");
        }

        var keyHigh = (byte)(configuration.EncryptionKey >> 8);
        var keyLow = (byte)configuration.EncryptionKey;
        var mask = (byte)(0x12 ^ keyHigh ^ keyLow);
        byte checksum = 0;
        foreach (var value in payload)
        {
            checksum ^= value;
        }

        var frame = new byte[HeaderLength + payload.Length];
        frame[0] = 0x2C;
        frame[1] = 0x12;
        frame[2] = (byte)(0xA0 ^ keyLow ^ checksum);
        frame[3] = (byte)(0x01 ^ keyHigh ^ checksum);
        frame[4] = configuration.NetworkId;
        frame[5] = (byte)(configuration.Address >> 8);
        frame[6] = (byte)configuration.Address;
        frame[7] = (byte)payload.Length;
        for (var index = 0; index < payload.Length; index++)
        {
            frame[HeaderLength + index] = (byte)(payload[index] ^ mask);
        }

        return frame;
    }

    public static bool TryDecode(
        ReadOnlySpan<byte> frame,
        E22CompatibilityConfiguration configuration,
        out byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        payload = [];
        if (frame.Length is < HeaderLength + 1 or > HeaderLength + MaximumPayloadLength
            || frame[0] != 0x2C
            || frame[1] != 0x12
            || frame[4] != configuration.NetworkId
            || frame[5] != (byte)(configuration.Address >> 8)
            || frame[6] != (byte)configuration.Address
            || frame[7] != frame.Length - HeaderLength)
        {
            return false;
        }

        var keyHigh = (byte)(configuration.EncryptionKey >> 8);
        var keyLow = (byte)configuration.EncryptionKey;
        var mask = (byte)(0x12 ^ keyHigh ^ keyLow);
        var decoded = new byte[frame[7]];
        byte checksum = 0;
        for (var index = 0; index < decoded.Length; index++)
        {
            decoded[index] = (byte)(frame[HeaderLength + index] ^ mask);
            checksum ^= decoded[index];
        }

        if (frame[2] != (byte)(0xA0 ^ keyLow ^ checksum)
            || frame[3] != (byte)(0x01 ^ keyHigh ^ checksum))
        {
            return false;
        }

        payload = decoded;
        return true;
    }
}
