namespace LoRaP2P.Protocol.Tests;

internal sealed class StubRandom(uint nextUInt32 = 0, int nextInt32 = 0) : Reliability.IP2pRandom
{
    public uint NextUInt32() => nextUInt32;

    public int NextInt32(int minimumInclusive, int maximumExclusive) => Math.Clamp(nextInt32, minimumInclusive, maximumExclusive - 1);
}