using Xunit;
using EmulatorCPU.Periphery;

namespace EmulatorTests;

public class PeripheryTests
{
    [Fact]
    public void PrinterOutput()
    {
        var printer = TerminalPrinter.CreateCharPrinter(false);
        printer.Write('A');
        Assert.Equal("A", printer.Transcript);
    }

    [Fact]
    public void PunchTapeReadAndEof()
    {
        var punch = new TapePunch();
        punch.Write(65);
        punch.Write(0);
        var reader = new PunchTapeReader();
        reader.LoadWords(punch.TakeTape());
        Assert.True(reader.TryRead(out var first));
        Assert.Equal((ushort)65, first);
        Assert.True(reader.TryRead(out var zero));
        Assert.Equal((ushort)0, zero);
        Assert.False(reader.TryRead(out var eof));
        Assert.Equal((ushort)0, eof);
    }

    [Fact]
    public void MagneticTapeFileRoundTrip()
    {
        var path = Path.GetTempFileName();
        try
        {
            var tape = new MagneticTapeStorage();
            tape.WriteBlock("first", new ushort[] { 1 });
            tape.WriteBlock("second", new ushort[] { 2, 3 });
            tape.SaveImage(path);
            var loaded = MagneticTapeStorage.LoadImage(path);
            Assert.Equal(2, loaded.BlockCount);
            Assert.Equal(new ushort[] { 2, 3 }, loaded.Find("SECOND")!.Words);
            Assert.Null(loaded.ReadBlock());
            Assert.Null(loaded.Find("missing"));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void InvalidTapeBlocksRejected()
    {
        var tape = new MagneticTapeStorage();
        Assert.Throws<ArgumentException>(() => tape.WriteBlock("empty", Array.Empty<ushort>()));
        Assert.Throws<ArgumentException>(() => tape.WriteBlock("large", new ushort[4097]));
        tape.WriteBlock("demo", new ushort[] { 1 });
        Assert.Throws<ArgumentException>(() => tape.WriteBlock("DEMO", new ushort[] { 2 }));
    }
}
