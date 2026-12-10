//  Disassembler.cs — дизассемблер: машинный код -> текст программы
//  Модуль 2: Ассемблер / Дизассемблер
//  Преобразует массив 16-битных слов обратно в текст на ассемблере.
//  Двусловные команды распознаются по таблице команд (OpTable).
//  Слова вне команд выводятся как директивы .word (данные).
using System.Text;
using EmulatorCPU.Architecture;
namespace EmulatorCPU.Assembler;
/// <summary>Дизассемблер: машинный код -> исходный текст.</summary>
public static class Disassembler
{
    /// <summary>Дизассемблировать массив слов. baseAddress — адрес первого слова в памяти.</summary>
    public static string Disassemble(ushort[] words, ushort baseAddress = 0)
    {
        var sb = new StringBuilder();
        int pc = 0;
        while (pc < words.Length)
        {
            ushort word = words[pc];
            int addr = baseAddress + pc;
            var head = InstructionCodec.DecodeWord(word);
            // Если код операции двусловный, а второго слова нет — трактуем как данные.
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
    /// <summary>Восстановить собираемый ASM без потери машинных слов.</summary>
    public static string DisassembleSource(ushort[] words, ushort origin = 0)
    {
        var sb = new StringBuilder();
        sb.AppendLine($".org 0x{origin:X4}");
        for (int pc = 0; pc < words.Length;)
        {
            var head = InstructionCodec.DecodeWord(words[pc]);
            if (pc + head.Words <= words.Length)
            {
                ushort? second = head.Words == 2 ? words[pc + 1] : null;
                string text = FormatInstruction(InstructionCodec.Decode(words[pc], second));
                var encoded = Assembler.Assemble(text).Words;
                if (encoded.AsSpan().SequenceEqual(words.AsSpan(pc, head.Words)))
                {
                    sb.AppendLine(text);
                    pc += head.Words;
                    continue;
                }
            }
            // Данные или нестандартные биты: сохраняем исходное слово.
            sb.AppendLine($".word 0x{words[pc++]:X4}");
        }
        return sb.ToString();
    }
    /// <summary>Дизассемблировать диапазон оперативной памяти.</summary>
    public static string Disassemble(Memory memory, int from, int count, ushort baseAddress = 0) =>
        Disassemble(memory.Dump(from, count), (ushort)(baseAddress + from));
    /// <summary>Дизассемблировать шестнадцатеричный текст (по слову на строку).</summary>
    public static string DisassembleHex(string hexText)
    {
        var words = new List<ushort>();
        foreach (var rawLine in hexText.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
            words.Add(Convert.ToUInt16(line, 16));
        }
        return Disassemble(words.ToArray());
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
    /// <summary>Константа в удобном виде: маленькие — десятичные, большие — шестнадцатеричные.</summary>
    private static string Signed(ushort value)
    {
        short s = (short)value;
        return s is >= -99 and <= 99 ? s.ToString() : $"0x{value:X4}";
    }
}
/// <summary>Построитель листинга сборки: адрес + машинный код + строка исходника.</summary>
public static class Listing
{
    public static string Render(string source, AssemblyResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Адрес  Код         Исходник");
        sb.AppendLine(new string('-', 60));
        var rawLines = source.Split('\n');
        // Для каждой строки исходника — адрес её первого слова
        var lineToAddr = new Dictionary<int, int>();
        foreach (var (addr, lineNo) in result.AddressToLine)
            if (!lineToAddr.ContainsKey(lineNo))
                lineToAddr[lineNo] = addr;
        foreach (var (lineNo, addr) in lineToAddr.OrderBy(kv => kv.Key))
        {
            // Сколько слов занимает эта строка: до адреса следующей строки
            int next = lineToAddr.Where(kv => kv.Value > addr).Select(kv => kv.Value).DefaultIfEmpty(result.Origin + result.Words.Length).Min();
            int count = next - addr;
            var codes = new List<string>();
            for (int k = 0; k < count && addr + k < result.Words.Length + result.Origin; k++)
                codes.Add(result.Words[addr - result.Origin + k].ToString("X4"));
            string src = lineNo - 1 < rawLines.Length ? rawLines[lineNo - 1].Trim() : "";
            sb.AppendLine($"{addr:X4}:  {string.Join(' ', codes),-11} {src}");
        }
        if (result.Labels.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Метки:");
            foreach (var (name, addr) in result.Labels.OrderBy(kv => kv.Value))
                sb.AppendLine($"  {name,-20} = 0x{addr:X4} ({addr})");
        }
        return sb.ToString();
    }
}
