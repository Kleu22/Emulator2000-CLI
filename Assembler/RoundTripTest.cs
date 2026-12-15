using EmulatorCPU.Architecture;
namespace EmulatorCPU.Assembler;
/// <summary>Автоматическая проверка обратимости машинного кода.</summary>
public static class RoundTripTest
{
    public static void Run(string examplesDirectory)
    {
        // Проверяем все 32 команды с конкретными операндами.
        var source = string.Join("\n", OpTable.All.Select(op => op.Syntax
            .Replace("Rd", "R3").Replace("Rs", "R5")
            .Replace("imm", "0xFFFF").Replace("addr", "0x0123")
            .Replace("port", "31")));
        Check("32 команды", source);
        Check("Данные и адрес загрузки", ".org 100\n.word 0xFFFF, 0x0001, 0x1000");
        var paths = Directory.GetFiles(examplesDirectory, "*.asm");
        if (paths.Length == 0) throw new InvalidOperationException("Нет ASM-примеров для проверки.");
        foreach (var path in paths)
            Check(Path.GetFileName(path), File.ReadAllText(path));
    }
    private static void Check(string name, string source)
    {
        var first = Assembler.Assemble(source);
        var restored = Disassembler.DisassembleSource(first.Words, first.Origin);
        var second = Assembler.Assemble(restored);
        if (first.Origin != second.Origin || !first.Words.SequenceEqual(second.Words))
            throw new InvalidOperationException($"Ошибка ASM → BIN → ASM → BIN: {name}");
    }
}
