namespace LoRaP2P.Protocol.Reliability;

public sealed class SequenceNumberGenerator
{
    private readonly Lock syncLock = new();
    private uint next;

    public SequenceNumberGenerator(IP2pRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        this.next = random.NextUInt32();
    }

    public SequenceNumberGenerator(uint initialValue)
    {
        this.next = initialValue;
    }

    public uint Next()
    {
        lock (this.syncLock)
        {
            var value = this.next;
            this.next = unchecked(this.next + 1);
            return value;
        }
    }
}
