using System.Text;
using EmulatorCPU.Architecture;
namespace EmulatorCPU.Assembler;
public static class Disassembler
{
    public static string Disassemble(ushort[] words, ushort baseAddress = 0)
    {
        var sb = new StringBuilder();
        int pc = 0;
        while (pc < words.Length)
        {
            ushort word = words[pc];
            int addr = baseAddress + pc;
            var head = InstructionCodec.DecodeWord(word);
            if (head.Words == 2 && pc + 1 >= words.Length)
            {
                sb.AppendLine(FormatLine(addr, word, null, $".word 0x{word:X4}"));
                pc++;
                continue;
            }
            ushort? second = head.Words == 2 ? words[pc + 1] : null;
            var instr = InstructionCodec.Decode(word, second);
            string text = FormatInstruction(instr);
            sb.AppendLine(FormatLine(addr, word, second, text));
            pc += head.Words;
        }
        return sb.ToString();
    }
    private static string FormatLine(int addr, ushort word, ushort? second, string text)
    {
        string code = second.HasValue
            ? $"{word:X4} {second.Value:X4}"
            : $"{word:X4}      ";
        return $"{addr:X4}:  {code}   {text}";
    }

    private static string FormatInstruction(DecodedInstruction i)
    {
        var info = OpTable.Get(i.Code);
        string m = info.Mnemonic;
        return info.Operands switch
        {
            OperandKind.None       => m,
            OperandKind.Reg        => $"{m} R{i.Rd}",
            OperandKind.RegSrc     => $"{m} R{i.Rs}",
            OperandKind.RegReg     => $"{m} R{i.Rd}, R{i.Rs}",
            OperandKind.RegImm     => $"{m} R{i.Rd}, {Signed(i.Immediate!.Value)}",
            OperandKind.RegAddr    => $"{m} R{i.Rd}, [0x{i.Immediate!.Value:X4}]",
            OperandKind.AddrReg    => $"{m} R{i.Rs}, [0x{i.Immediate!.Value:X4}]",
            OperandKind.Addr       => $"{m} 0x{i.Immediate!.Value:X4}",
            OperandKind.RegIndReg  => $"{m} R{i.Rd}, [R{i.Rs}]",
            OperandKind.IndRegReg  => $"{m} [R{i.Rd}], R{i.Rs}",
            OperandKind.RegPort    => $"{m} R{i.Rd}, {i.Port}",
            OperandKind.PortReg    => $"{m} {i.Port}, R{i.Rs}",
            _ => $".word 0x????"
        };
    }
    private static string Signed(ushort value)
    {
        short s = (short)value;
        return s is >= -99 and <= 99 ? s.ToString() : $"0x{value:X4}";
    }
}
