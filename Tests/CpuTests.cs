using Xunit;
using EmulatorCPU.CpuModel;
using Asm = EmulatorCPU.Assembler.Assembler;

namespace EmulatorTests;

public class CpuTests
{
    private static Cpu Execute(string source)
    {
        var program = Asm.Assemble(source);
        var cpu = new Cpu();
        cpu.LoadProgram(program.Words, program.Origin);
        cpu.Run(100);
        return cpu;
    }

    [Fact]
    public void AdditionAndHalt()
    {
        var cpu = Execute("MOVI R0, 5\nMOVI R1, 3\nADD R0, R1\nHALT");
        Assert.Equal((ushort)8, cpu.R[0]);
        Assert.Equal(CpuStatus.Halted, cpu.Status);
    }

    [Fact]
    public void OverflowSetsCarry()
    {
        var cpu = Execute("MOVI R0, 0xFFFF\nMOVI R1, 1\nADD R0, R1\nHALT");
        Assert.Equal((ushort)0, cpu.R[0]);
        Assert.True(cpu.Flags.C);
        Assert.True(cpu.Flags.Z);
    }

    [Fact]
    public void StoreAndLoad()
    {
        var cpu = Execute("MOVI R0, 1234\nSTR R0, [100]\nLDR R1, [100]\nHALT");
        Assert.Equal((ushort)1234, cpu.R[1]);
        Assert.Equal((ushort)1234, cpu.Ram.Read(100));
    }

    [Fact]
    public void EmptyStackFails()
    {
        var cpu = Execute("POP R0\nHALT");
        Assert.Equal(CpuStatus.Error, cpu.Status);
        Assert.NotNull(cpu.LastError);
    }
}
