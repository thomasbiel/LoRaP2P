using System.Device.Gpio;
using System.IO.Ports;

namespace LoRaP2P.Radio.Waveshare;

internal sealed class WaveshareUart : IWaveshareUart
{
    private const int M0Pin = 22;
    private const int M1Pin = 27;
    private readonly SerialPort serial;
    private readonly GpioController gpio;

    public WaveshareUart(string portName)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException("The Waveshare HAT requires Raspberry Pi GPIO and UART.");
        }

        this.serial = new SerialPort(portName, 9600, Parity.None, 8, StopBits.One);
        try
        {
            this.serial.Open();
            this.gpio = new GpioController();
            try
            {
                this.gpio.OpenPin(M0Pin, PinMode.Output, PinValue.Low);
                this.gpio.OpenPin(M1Pin, PinMode.Output, PinValue.High);
            }
            catch
            {
                this.gpio.Dispose();
                throw;
            }
        }
        catch
        {
            this.serial.Dispose();
            throw;
        }
    }

    public Stream Stream => this.serial.BaseStream;

    public Task SetConfigurationModeAsync(bool enabled, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        this.gpio.Write(M1Pin, enabled ? PinValue.High : PinValue.Low);
        return Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
    }

    public void DiscardInput() => this.serial.DiscardInBuffer();

    public void Dispose()
    {
        try
        {
            this.serial.Dispose();
        }
        finally
        {
            this.gpio.Dispose();
        }
    }
}
