namespace LoRaP2P.Protocol.Reliability;

public interface IP2pRandom
{
    uint NextUInt32();

    int NextInt32(int minimumInclusive, int maximumExclusive);
}