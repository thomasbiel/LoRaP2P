using System.Globalization;
using NUnit.Framework;

namespace LoRaP2P.TestSupport;

public static class CliCultureAssert
{
    public static async Task UsesEnglishUiWithoutChangingNumericCultureAsync(Func<string[], Task<int>> run)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        var previousDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
        var previousOutput = Console.Out;
        var previousError = Console.Error;
        
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.DefaultThreadCurrentUICulture = null;
            Console.SetOut(output);
            Console.SetError(error);

            var exitCode = await run(["--help"]);
            Assert.Multiple(() =>
            {
                Assert.That(exitCode, Is.Zero);
                Assert.That(CultureInfo.DefaultThreadCurrentUICulture?.Name, Is.EqualTo("en-US"));
                Assert.That(CultureInfo.CurrentCulture.Name, Is.EqualTo("de-DE"));
                Assert.That(output.ToString() + error, Does.Contain("--help"));
            });
        }
        finally
        {
            Console.SetOut(previousOutput);
            Console.SetError(previousError);
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
            CultureInfo.DefaultThreadCurrentUICulture = previousDefaultUiCulture;
        }
    }
}
