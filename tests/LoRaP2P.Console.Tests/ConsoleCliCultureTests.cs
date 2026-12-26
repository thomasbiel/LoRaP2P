using LoRaP2P.TestSupport;

namespace LoRaP2P.Console.Tests;

[TestFixture]
internal sealed class ConsoleCliCultureTests
{
    [Test]
    [NonParallelizable]
    public Task CliUsesEnglishUiLanguageWithoutChangingNumericCulture() =>
        CliCultureAssert.UsesEnglishUiWithoutChangingNumericCultureAsync(Program.Main);
}
