using Xunit;
using EmulatorCPU.Architecture;

namespace EmulatorTests;

public class ArchitectureTests
{
    [Fact]
    public void AddressWrapsAt4096()
    {
        var memory = new Memory();
        memory.Write(4096, 42);
        Assert.Equal((ushort)42, memory.Read(0));
        memory.Write(4095, 7);
        Assert.Equal((ushort)7, memory.Read(4095));
    }

    [Fact]
    public void OversizedProgramRejected()
    {
        var memory = new Memory();
        Assert.Throws<ArgumentOutOfRangeException>(() => memory.LoadProgram(new ushort[2], 4095));
    }
}
