using System.Text;
using LoRaP2P.Radio;

namespace LoRaP2P.Monitor;

internal sealed record CaptureEntry(
    DateTime Timestamp,
    CaptureProfile Profile,
    string PayloadHex,
    string? Text,
    bool? CrcValid,
    int? RssiDbm,
    double? SnrDb)
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static CaptureEntry FromPacket(DateTimeOffset receivedAt, CaptureProfile profile, ReceivedPacket packet) => new(
        receivedAt.UtcDateTime,
        profile,
        Convert.ToHexString(packet.Payload),
        packet.IsCrcValid == false ? null : DecodeText(packet.Payload),
        packet.IsCrcValid,
        packet.PacketRssiDbm,
        packet.PacketSnrDb);

    private static string? DecodeText(byte[] payload)
    {
        try
        {
            var text = StrictUtf8.GetString(payload);
            return text.Any(character => char.IsControl(character) && character is not ('\r' or '\n' or '\t')) ? null : text;
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}