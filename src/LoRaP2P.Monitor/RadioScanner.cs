using LoRaP2P.Radio;

namespace LoRaP2P.Monitor;

internal sealed class RadioScanner(
    CaptureFile capture,
    TimeSpan dwell,
    TimeProvider timeProvider,
    bool singlePass = false,
    Action<ScanStatus>? reportStatus = null)
{
    public async Task<long> RunAsync(ILoraRadio radio, IEnumerable<ScanStep> steps, CancellationToken cancellationToken)
    {
        CaptureProfile? activeProfile = null;
        var status = new ScanStatus();
        var entries = new List<CaptureEntry>();
        long completedProfiles = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            foreach (var step in steps)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return completedProfiles;
                }

                if (activeProfile != step.Profile)
                {
                    await step.TuneAsync(cancellationToken);
                    activeProfile = step.Profile;
                    if (status.FrequencyHertz != activeProfile.FrequencyHertz)
                    {
                        status = status with { FrequencyHertz = activeProfile.FrequencyHertz };
                        reportStatus?.Invoke(status);
                    }
                }

                var started = timeProvider.GetTimestamp();
                var remaining = dwell;
                try
                {
                    while (remaining > TimeSpan.Zero && !cancellationToken.IsCancellationRequested)
                    {
                        var packet = await radio.ReceiveSingleAsync(remaining, cancellationToken);
                        if (packet is null)
                        {
                            break;
                        }

                        entries.Add(CaptureEntry.FromPacket(timeProvider.GetUtcNow(), step.Profile, packet));
                        status = status with
                        {
                            LastSnrDb = packet.PacketSnrDb ?? status.LastSnrDb,
                            PacketsFound = status.PacketsFound + 1,
                            PacketsValid = status.PacketsValid + (packet.IsCrcValid == true ? 1 : 0)
                        };
                        reportStatus?.Invoke(status);
                        remaining = dwell - timeProvider.GetElapsedTime(started);
                    }
                }
                finally
                {
                    if (entries.Count > 0)
                    {
                        // Complete the current batch even when Ctrl+C interrupted the receive window.
                        await capture.AppendAsync(entries, CancellationToken.None);
                        entries.Clear();
                    }
                }

                if (!cancellationToken.IsCancellationRequested)
                {
                    completedProfiles++;
                }
            }

            if (singlePass)
            {
                break;
            }
        }

        return completedProfiles;
    }
}
