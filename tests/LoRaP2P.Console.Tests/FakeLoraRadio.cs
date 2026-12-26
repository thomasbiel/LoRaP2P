using LoRaP2P.Protocol.Frames;
using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;
using LoRaP2P.TestSupport;

namespace LoRaP2P.Console.Tests;

internal sealed class FakeLoraRadio : FakeRadio, IRfm9xRadio
{
    public RadioConfiguration Configuration { get; private set; } = new();

    public (byte StartAddress, int Count)? RegisterRead { get; private set; }

    public int ResetCount { get; private set; }

    public int ProbeCount { get; private set; }

    public int StatusCount { get; private set; }

    public bool AutoAcknowledgeP2p { get; set; }

    public Task ResetAsync(CancellationToken cancellationToken = default)
    {
        this.ResetCount++;
        return Task.CompletedTask;
    }

    public Task<byte> ProbeAsync(CancellationToken cancellationToken = default)
    {
        this.ProbeCount++;
        return Task.FromResult((byte)0x12);
    }

    public Task ConfigureAsync(RadioConfiguration configuration, CancellationToken cancellationToken = default)
    {
        this.Configuration = configuration;
        return Task.CompletedTask;
    }

    protected override void OnTransmit(ReadOnlySpan<byte> payload)
    {
        if (this.AutoAcknowledgeP2p)
        {
            var frame = P2pFrameCodec.Decode(payload);
            if (frame.Type == P2pMessageType.Data && !frame.Recipient.IsBroadcast)
            {
                var ack = P2pFrame.CreateAck(
                    frame.Recipient.AsNodeId(),
                    frame.Sender,
                    frame.SequenceNumber);
                this.QueueReceivedPacket(
                    new ReceivedPacket(P2pFrameCodec.Encode(ack), true, -60, 5));
            }
        }
    }

    public Task<ChannelActivityResult> ObserveChannelActivityAsync(TimeSpan duration, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ChannelActivityResult(1, 0));

    public Task<RadioStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        this.StatusCount++;
        return Task.FromResult(new RadioStatus(0x12, RadioMode.Standby, 0, this.Configuration));
    }

    public Task<IReadOnlyDictionary<byte, byte>> ReadRegistersAsync(
        byte startAddress,
        int count,
        CancellationToken cancellationToken = default)
    {
        this.RegisterRead = (startAddress, count);
        return Task.FromResult<IReadOnlyDictionary<byte, byte>>(new Dictionary<byte, byte> { [startAddress] = 0x12 });
    }
}
