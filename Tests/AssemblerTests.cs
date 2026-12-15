using Xunit;
using EmulatorCPU.Architecture;
using EmulatorCPU.Assembler;
using Asm = EmulatorCPU.Assembler.Assembler;

namespace EmulatorTests;

public class AssemblerTests
{
    [Fact]
    public void MoviEncoding()
    {
        var result = Asm.Assemble("MOVI R3, 42");
        Assert.Equal(new ushort[] { 0x1300, 42 }, result.Words);
    }

    [Fact]
    public void ForwardLabel()
    {
        var result = Asm.Assemble("JMP end\nNOP\nend: HALT");
        Assert.Equal((ushort)3, result.Words[1]);
    }

    [Fact]
    public void UnknownCommand()
    {
        Assert.Throws<AsmException>(() => Asm.Assemble("BOGUS R0"));
    }

    [Fact]
    public void InvalidRegister()
    {
        Assert.Throws<AsmException>(() => Asm.Assemble("MOVI R8, 1"));
    }

    [Fact]
    public void RoundTripWithData()
    {
        var first = Asm.Assemble(".org 100\nMOVI R2, 42\nHALT\n.word 0xFFFF, 0x1000");
        var second = Asm.Assemble(Disassembler.DisassembleSource(first.Words, first.Origin));
        Assert.Equal(first.Origin, second.Origin);
        Assert.Equal(first.Words, second.Words);
    }
}
