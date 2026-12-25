namespace LoRaP2P.Radio.Waveshare;

// The UART is a byte stream. Delimit each packet with zeroes and use COBS to
// encode the length byte and payload without any embedded zeroes.
internal sealed class WaveshareFraming
{
    private const int EncodedPacketLimit = 238;
    internal const int MaximumPayloadLength = EncodedPacketLimit - 2;
    private readonly byte[] encoded = new byte[EncodedPacketLimit];
    private int count;
    private bool inFrame;

    public static bool TryDecode(ReadOnlySpan<byte> wire, out byte[] payload)
    {
        payload = [];
        var framing = new WaveshareFraming();
        byte[]? result = null;
        foreach (var value in wire)
        {
            if (framing.Append(value) is { } decoded)
            {
                if (result is not null)
                {
                    return false;
                }

                result = decoded;
            }
        }

        if (result is null || framing.count != 0 || !framing.inFrame)
        {
            return false;
        }

        payload = result;
        return true;
    }

    public static byte[] Encode(ReadOnlySpan<byte> payload)
    {
        if (payload.Length is < 1 or > MaximumPayloadLength)
        {
            throw new ArgumentOutOfRangeException(nameof(payload), $"Waveshare packets must contain 1 to {MaximumPayloadLength} bytes.");
        }

        // All supported packets fit in one COBS block between successive zeroes.
        var wire = new byte[payload.Length + 4];
        var codePosition = 1;
        wire[2] = checked((byte)payload.Length);
        for (var index = 0; index < payload.Length; index++)
        {
            var position = index + 3;
            if (payload[index] == 0)
            {
                wire[codePosition] = checked((byte)(position - codePosition));
                codePosition = position;
            }
            else
            {
                wire[position] = payload[index];
            }
        }

        wire[codePosition] = checked((byte)(wire.Length - 1 - codePosition));
        return wire;
    }

    public byte[]? Append(byte value)
    {
        if (value == 0)
        {
            var packet = this.inFrame && this.count > 0 ? Decode(this.encoded.AsSpan(0, this.count)) : null;
            this.count = 0;
            this.inFrame = true;
            return packet;
        }

        if (this.count == this.encoded.Length)
        {
            this.Reset();
        }

        if (this.inFrame)
        {
            this.encoded[this.count++] = value;
        }

        return null;
    }

    public void Reset()
    {
        this.count = 0;
        this.inFrame = false;
    }

    private static byte[]? Decode(ReadOnlySpan<byte> source)
    {
        Span<byte> decoded = stackalloc byte[EncodedPacketLimit - 1];
        var length = 0;
        while (!source.IsEmpty)
        {
            var blockLength = source[0] - 1;
            if (blockLength >= source.Length)
            {
                return null;
            }

            source.Slice(1, blockLength).CopyTo(decoded[length..]);
            length += blockLength;
            source = source[(blockLength + 1)..];
            if (!source.IsEmpty)
            {
                decoded[length++] = 0;
            }
        }

        return length > 1 && decoded[0] == length - 1 ? decoded[1..length].ToArray() : null;
    }
}
