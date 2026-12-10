using System.Text;
using EmulatorCPU.Architecture;
using EmulatorCPU.Assembler;
using EmulatorCPU.CpuModel;
using EmulatorCPU.Periphery;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

try
{
    string command = args.Length == 0 ? "--help" : args[0].ToLowerInvariant();
    switch (command)
    {
        case "--help" when args.Length <= 1:
            ShowHelp();
            break;
        case "run" or "step" when args.Length is 2 or 3:
            RunProgram(ReadProgram(args[1]), args.ElementAtOrDefault(2), step: command == "step");
            break;
        case "asm" when args.Length == 3:
            var program = ReadProgram(args[1]);
            CheckStorageProgram(program);
            using (var file = new BinaryWriter(File.Create(args[2])))
                foreach (ushort word in program.Words) file.Write(word);
            Console.WriteLine($"Записано {program.Words.Length} слов в {args[2]}.");
            break;
        case "disasm" when args.Length == 2:
            Console.Write(Disassembler.Disassemble(ReadBinary(args[1])));
            break;
        case "tape-add" when args.Length == 4:
            var stored = ReadProgram(args[3]);
            CheckStorageProgram(stored);
            TapeConsole.AddProgram(args[1], args[2], stored.Words);
            break;
        case "tape" when args.Length == 2:
            TapeConsole.Inspect(args[1]);
            break;
        case "run-tape" when args.Length is 3 or 4:
            var tape = TapeConsole.Open(args[1]);
            var block = tape.Find(args[2]) ?? throw new InvalidOperationException("На ленте нет такого блока.");
            Console.WriteLine($"Магнитная лента. Найден блок {block.Name}, слов: {block.Words.Length}.");
            RunProgram((block.Words, 0), args.ElementAtOrDefault(3), step: false);
            break;
        default:
            throw new ArgumentException("Неверная команда или число аргументов. Используй --help.");
    }
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine($"Ошибка. {error.Message}");
    return 1;
}

static (ushort[] Words, ushort Origin) ReadProgram(string path)
{
    switch (Path.GetExtension(path).ToLowerInvariant())
    {
        case ".asm":
            var program = Assembler.Assemble(File.ReadAllText(path));
            return (program.Words, program.Origin);
        case ".bin":
            return (ReadBinary(path), 0);
        default:
            throw new ArgumentException("Укажи файл ASM или BIN.");
    }
}

static ushort[] ReadBinary(string path)
{
    using var file = new BinaryReader(File.OpenRead(path));
    long length = file.BaseStream.Length;
    if (length % 2 != 0) throw new FormatException("Нечётный размер BIN.");
    if (length > Memory.Size * sizeof(ushort))
        throw new FormatException("Файл BIN не помещается в ОП.");
    var words = new ushort[length / sizeof(ushort)];
    for (int i = 0; i < words.Length; i++) words[i] = file.ReadUInt16();
    return words;
}

static void CheckStorageProgram((ushort[] Words, ushort Origin) program)
{
    if (program.Origin != 0)
        throw new InvalidOperationException("BIN и блоки ленты загружаются с адреса 0. Для них требуется .org 0.");
    if (program.Words.Length is 0 or > Memory.Size)
        throw new InvalidOperationException($"Программа должна занимать от 1 до {Memory.Size} слов.");
}

static void RunProgram((ushort[] Words, ushort Origin) program, string? text, bool step)
{
    if (program.Words.Length == 0) throw new InvalidOperationException("Программа пуста.");

    var cpu = new Cpu();
    var input = new PunchTapeReader();
    var punch = new TapePunch();
    if (text is not null) input.LoadText(text);
    cpu.Bus.Attach(input);
    cpu.Bus.Attach(punch);
    cpu.Bus.Attach(TerminalPrinter.CreateCharPrinter());
    cpu.Bus.Attach(TerminalPrinter.CreateNumberPrinter());
    cpu.LoadProgram(program.Words, program.Origin);
    Console.WriteLine($"В ОП загружено {program.Words.Length} слов. PC={cpu.PC}, первое слово: 0x{cpu.Ram.Read(cpu.PC):X4}.");

    if (step)
    {
        while (cpu.Status == CpuStatus.Running)
        {
            Console.Write($"PC=0x{cpu.PC:X4}. Enter — шаг, q — выход: ");
            string? line = Console.ReadLine();
            if (line is null || line.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
            if (line.Trim().Length != 0) continue;
            ushort address = cpu.PC;
            ushort firstWord = cpu.Ram.Read(address);
            var decoded = InstructionCodec.DecodeWord(firstWord);
            ushort[] words = decoded.Words == 2 ? [firstWord, cpu.Ram.Read((ushort)(address + 1))] : [firstWord];
            Console.WriteLine($"\n---------------- Шаг {cpu.InstructionsExecuted + 1} ----------------");
            Console.Write(Disassembler.Disassemble(words, address));
            Console.WriteLine($"Код операции: 0x{(int)decoded.Code:X2}");
            cpu.Step();
            if (decoded.Code == OpCode.OUT) Console.WriteLine();
            Console.WriteLine(cpu.DumpRegisters());
        }
    }
    else
    {
        cpu.Run();
        Console.WriteLine($"\n{cpu.DumpRegisters()}");
    }

    if (punch.PunchedCount > 0) Console.WriteLine(punch.Render());
    if (cpu.LastError is { } error) throw new InvalidOperationException(error);
}

static void ShowHelp() => Console.WriteLine("""
    Emulator2000 — команды PowerShell после dotnet run --
      run <файл.asm|файл.bin> [текст]         выполнить программу
      step <файл.asm|файл.bin> [текст]        выполнить по шагам
      asm <файл.asm> <выход.bin>             собрать BIN
      disasm <файл.bin>                      показать машинные команды
      tape-add <образ.tape> <блок> <файл>    записать ASM или BIN на магнитную ленту
      tape <образ.tape>                      показать и перемотать магнитную ленту
      run-tape <образ.tape> <блок> [текст]   загрузить программу с ленты в ОП и запустить
      --help                                показать справку
    """);
