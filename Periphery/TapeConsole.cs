namespace EmulatorCPU.Periphery;

// Файлы образов и команды демонстрации движения головки.
public static class TapeConsole
{
    public static MagneticTapeStorage Open(string image) => MagneticTapeStorage.LoadImage(ImagePath(image));

    public static void AddProgram(string image, string name, ushort[] words)
    {
        string path = ImagePath(image);
        var tape = File.Exists(path) ? MagneticTapeStorage.LoadImage(path) : new MagneticTapeStorage();
        tape.WriteBlock(name, words);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        tape.SaveImage(path);
        Console.WriteLine($"Блок {name} записан в {path}.");
    }

    public static void Inspect(string image)
    {
        var tape = Open(image);
        Console.WriteLine(tape);
        ShowHelp();
        while (true)
        {
            Console.Write("лента> ");
            var command = Console.ReadLine()?.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (command is null || command is ["exit"]) return;
            if (command.Length == 0) continue;
            switch (command)
            {
                case ["show"]:
                    Console.WriteLine(string.Join(", ", tape.Catalog));
                    break;
                case ["forward", var n] when int.TryParse(n, out int forward) && forward >= 0:
                    tape.SeekForward(forward);
                    break;
                case ["back", var n] when int.TryParse(n, out int back) && back >= 0:
                    tape.SeekBackward(back);
                    break;
                case ["rewind"]:
                    tape.Rewind();
                    break;
                case ["read"]:
                    var block = tape.ReadBlock();
                    Console.WriteLine(block is null ? "Конец ленты." : $"{block.Name}, слов: {block.Words.Length}");
                    break;
                case ["help"]:
                    ShowHelp();
                    continue;
                default:
                    Console.WriteLine("Неверная команда. Введи help.");
                    continue;
            }
            Console.WriteLine(tape);
        }
    }

    private static void ShowHelp() => Console.WriteLine("""
      show       показать блоки и позицию головки
      forward N  прокрутить вперёд на N блоков
      back N     прокрутить назад на N блоков
      rewind     вернуться к началу ленты
      read       прочитать текущий блок и продвинуть головку
      help       показать справку
      exit       закрыть просмотр
    """);

    private static string ImagePath(string name) =>
        Path.GetFullPath(string.IsNullOrEmpty(Path.GetDirectoryName(name)) ? Path.Combine("tapes", name) : name);
}
