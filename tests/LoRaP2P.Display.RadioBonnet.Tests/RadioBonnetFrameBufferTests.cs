namespace LoRaP2P.Display.RadioBonnet.Tests;

[TestFixture]
internal sealed class RadioBonnetFrameBufferTests
{
    [Test]
    public void FrameBufferClipsTextAndClearsPreviousFrame()
    {
        var frame = new RadioBonnetFrameBuffer();
        frame.Render([new string('A', 30), "B", "C", "D", "E"]);
        Assert.Multiple(() =>
        {
            Assert.That(frame.Pixels, Has.Length.EqualTo(512));
            Assert.That(frame.Pixels[126], Is.Zero);
            Assert.That(frame.Pixels[128], Is.EqualTo(0x7F));
            Assert.That(frame.Pixels[384], Is.EqualTo(0x7F));
        });

        frame.Render([]);
        Assert.That(frame.Pixels, Is.All.Zero);
    }

    [Test]
    public void FrameBufferUsesQuestionMarkForUnsupportedCharacter()
    {
        var frame = new RadioBonnetFrameBuffer();
        frame.Render(["\u2603"]);
        Assert.That(frame.Pixels.Take(5), Is.EqualTo(RadioBonnetFont.Glyphs['?']));
    }
}
