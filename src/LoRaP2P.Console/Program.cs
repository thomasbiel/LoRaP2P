using System.Globalization;
using System.Text.Json;
using CommandLine;
using LoRaP2P.Protocol;
using LoRaP2P.Protocol.Frames;
using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;
using LoRaP2P.Radio.Rfm9x.Transport;
using LoRaP2P.Radio.Waveshare;

namespace LoRaP2P.Console;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture;
        using var shutdown = new CancellationTokenSource();
        ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            shutdown.Cancel();
        };

        System.Console.CancelKeyPress += cancelHandler;
        try
        {
            using Parser parser = new(settings =>
            {
                settings.CaseSensitive = false;
                settings.HelpWriter = System.Console.Error;
            });

            var parseResult = parser.ParseArguments<StartupOptions>(args);
            return await parseResult.MapResult(options => RunAsync(options, shutdown.Token), HandleParseErrors);
        }
        finally
        {
            System.Console.CancelKeyPress -= cancelHandler;
        }
    }

    private static async Task<int> RunAsync(StartupOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var settings = await ConsoleConfiguration.LoadAsync(options.ResolveConfigurationPath(), cancellationToken);
            if (settings.Waveshare is { } waveshare)
            {
                await using var waveshareRadio = new WaveshareRadio(waveshare);
                var channel = await waveshareRadio.ProbeAsync(cancellationToken);
                if (options.Check)
                {
                    System.Console.WriteLine(
                        $"Waveshare SX1262 UART check passed on {waveshare.PortName} (channel {channel}, {850.125 + channel:F3} MHz).");
                    return 0;
                }

                await waveshareRadio.ConfigureAsync(cancellationToken);
                System.Console.WriteLine(
                    $"Waveshare SX1262 detected on {waveshare.PortName}. LoRa UART console ready.");
                return await RunConsoleAsync(options, waveshareRadio, null, null, cancellationToken);
            }

            var configuration = settings.RadioBonnet ?? throw new JsonException("Missing Radio Bonnet configuration.");
            configuration.Validate();
            if (settings.E22Compatibility is not null)
            {
                E22InteropProfile.Validate(configuration);
            }

            if (options.Check)
            {
                return await RunHardwareCheckAsync(configuration, cancellationToken);
            }

            using var transport = new SystemDeviceRfm9xTransport(configuration);
            await using var radio = new Rfm9xRadio(transport);
            await radio.ResetAsync(cancellationToken);
            var version = await radio.ProbeAsync(cancellationToken);
            await radio.ConfigureAsync(configuration, cancellationToken);

            using var bonnet = new SystemRadioBonnetCheckUi();
            System.Console.WriteLine($"RFM95 detected (version 0x{version:X2}). Raw LoRa EU868 console ready.");
            ILoraRadio sessionRadio = settings.E22Compatibility is { } e22
                ? new E22CompatibilityRadio(radio, e22)
                : radio;
            return await RunConsoleAsync(options, sessionRadio, configuration, bonnet, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            if (!System.Console.IsOutputRedirected)
            {
                // Clear the current console line before exiting (suppress "^C")
                System.Console.Write("\r\u001b[2K");
            }

            return 130;
        }
        catch (Exception exception) when (IsExpectedStartupException(exception))
        {
            await System.Console.Error.WriteLineAsync($"Startup failed: {exception.Message}");
            return 1;
        }
    }

    private static async Task<int> RunConsoleAsync(
        StartupOptions options,
        ILoraRadio radio,
        RadioConfiguration? configuration,
        IRadioBonnetDisplay? display,
        CancellationToken cancellationToken)
    {
        var p2pStore = new P2pConfigurationStore(options.ResolvePeerConfigurationPath());
        var p2pConfiguration = await p2pStore.LoadAsync(cancellationToken)
            ?? new P2pConfiguration { LocalNodeId = new P2pNodeId(1) };
        using var p2p = new P2pConsoleSession(radio, p2pConfiguration, p2pStore, display: display);
        System.Console.WriteLine("Enter 'help' for commands. Ctrl+C exits safely.");
        return await InteractiveConsole.RunAsync(
            radio, configuration, p2p, System.Console.In, System.Console.Out, System.Console.Error, cancellationToken);
    }

    private static async Task<int> RunHardwareCheckAsync(
        RadioConfiguration configuration,
        CancellationToken cancellationToken)
    {
        using var bonnet = new SystemRadioBonnetCheckUi();
        try
        {
            using var transport = new SystemDeviceRfm9xTransport(
                configuration,
                enableDio0Events: false);
            await using var radio = new Rfm9xRadio(transport);
            await RadioHardwareCheck.RunAsync(
                radio,
                configuration,
                bonnet,
                System.Console.Out,
                cancellationToken);
            return 0;
        }
        catch (Exception exception) when (IsExpectedStartupException(exception))
        {
            bonnet.ShowRadioStatus(detected: false);
            throw;
        }
    }

    private static Task<int> HandleParseErrors(IEnumerable<Error> errors)
    {
        var informationRequested = errors.All(error => error is HelpRequestedError or VersionRequestedError);
        return Task.FromResult(informationRequested ? 0 : 1);
    }

    private static bool IsExpectedStartupException(Exception exception) =>
        exception is IOException
            or UnauthorizedAccessException
            or JsonException
            or ArgumentException
            or TimeoutException
            or PlatformNotSupportedException
            or Rfm9xException;
}
