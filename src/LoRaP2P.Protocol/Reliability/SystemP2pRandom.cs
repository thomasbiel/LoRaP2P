using System.Security.Cryptography;

namespace LoRaP2P.Protocol.Reliability;

public sealed class SystemP2pRandom : IP2pRandom
{
    public uint NextUInt32()
    {
        Span<byte> bytes = stackalloc byte[sizeof(uint)];
        RandomNumberGenerator.Fill(bytes);
        return BitConverter.ToUInt32(bytes);
    }

    public int NextInt32(int minimumInclusive, int maximumExclusive) =>
        RandomNumberGenerator.GetInt32(minimumInclusive, maximumExclusive);
}