// ============================================================================
//  InstructionCodec.cs — кодирование и декодирование машинных слов
//  Модуль 1: Архитектура процессора (форматы команд)
// ----------------------------------------------------------------------------
//  Первое слово команды:
//    [15..11] код операции (5 бит)
//    [10.. 8] Rd  (3 бита)
//    [ 7.. 5] Rs  (3 бита)
//    [ 4.. 0] не используется, кроме IN/OUT: здесь номер порта (0..31)
//  Второе слово (для 2-словных команд): адрес или 16-битная константа.
// ============================================================================

namespace EmulatorCPU.Architecture;

/// <summary>Декодированная команда: код, регистры, порт и необязательный операнд-константа.</summary>
public readonly record struct DecodedInstruction(
    OpCode Code,
    int Rd,
    int Rs,
    int Port,
    ushort? Immediate)
{
    /// <summary>Длина команды в словах.</summary>
    public int Words => OpTable.Get(Code).Words;
}

/// <summary>Кодер/декодер машинных слов. Общий для процессора, ассемблера и дизассемблера.</summary>
public static class InstructionCodec
{
    private const int OpcodeShift = 11;
    private const int RdShift = 8;
    private const int RsShift = 5;

    /// <summary>Собрать первое слово команды.</summary>
    public static ushort EncodeWord(OpCode code, int rd = 0, int rs = 0, int port = 0)
    {
        if (rd is < 0 or > 7) throw new ArgumentOutOfRangeException(nameof(rd), "Регистр должен быть R0..R7.");
        if (rs is < 0 or > 7) throw new ArgumentOutOfRangeException(nameof(rs), "Регистр должен быть R0..R7.");
        if (port is < 0 or > 31) throw new ArgumentOutOfRangeException(nameof(port), "Порт должен быть 0..31.");
        return (ushort)(((int)code << OpcodeShift) | (rd << RdShift) | (rs << RsShift) | (port & 0x1F));
    }

    /// <summary>Разобрать первое слово команды (без операнда-константы).</summary>
    public static DecodedInstruction DecodeWord(ushort word)
    {
        var code = (OpCode)((word >> OpcodeShift) & 0x1F);
        int rd = (word >> RdShift) & 0x7;
        int rs = (word >> RsShift) & 0x7;
        int port = word & 0x1F;
        return new DecodedInstruction(code, rd, rs, port, null);
    }

    /// <summary>Разобрать команду целиком, зная первое слово и (для 2-словных) второе.</summary>
    public static DecodedInstruction Decode(ushort word, ushort? secondWord)
    {
        var d = DecodeWord(word);
        return d.Words == 2 ? d with { Immediate = secondWord } : d;
    }

    /// <summary>Собрать команду полностью (1 или 2 слова).</summary>
    public static ushort[] Encode(OpCode code, int rd = 0, int rs = 0, int port = 0, ushort? imm = null)
    {
        ushort first = EncodeWord(code, rd, rs, port);
        var info = OpTable.Get(code);
        if (info.Words == 2)
        {
            if (imm is null)
                throw new ArgumentException($"Команда {info.Mnemonic} требует второе слово (адрес/константа).");
            return [first, imm.Value];
        }
        return [first];
    }
}
