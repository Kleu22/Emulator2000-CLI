// ============================================================================
//  MagneticTapeStorage.cs — накопитель на магнитной ленте (стример/магнитофон)
//  Модуль 4: Периферия — эмуляция устройства постоянной памяти
// ----------------------------------------------------------------------------
//  Лента — устройство ПОСЛЕДОВАТЕЛЬНОГО доступа: данные записаны блоками
//  друг за другом, чтобы прочитать нужный блок, ленту надо перемотать.
//
//  Поддерживаемые операции (как у реального магнитофона):
//    Rewind()          — перемотка к началу ленты
//    SeekForward(n)    — промотка вперёд на n блоков
//    SeekBackward(n)   — перемотка назад на n блоков
//    ReadBlock()       — чтение блока под головкой (с продвижением ленты)
//    Find(name)        — поиск блока по имени (перемотка + последовательный поиск)
//
//  Образ ленты хранится в файле *.tape (текстовый формат):
//    # комментарий
//    [имя_блока]
//    0041 0042 ...   — слова блока в hex, можно в несколько строк
// ============================================================================

using System.Text;

namespace EmulatorCPU.Periphery;

/// <summary>Один блок на ленте: имя и массив 16-битных слов.</summary>
public sealed record TapeBlock(string Name, ushort[] Words);

/// <summary>Накопитель на магнитной ленте с последовательным доступом и перемоткой.</summary>
public sealed class MagneticTapeStorage
{
    private readonly List<TapeBlock> _blocks = new();

    /// <summary>Текущая позиция головки: индекс блока, который будет прочитан следующим.</summary>
    public int HeadPosition { get; private set; }

    /// <summary>Количество блоков на ленте.</summary>
    public int BlockCount => _blocks.Count;

    /// <summary>Имена всех блоков на ленте (каталог читается перемоткой).</summary>
    public IReadOnlyList<string> Catalog => _blocks.Select(b => b.Name).ToList();

    /// <summary>Счётчик перемоток (для демонстрации «механики» ленты).</summary>
    public int RewindOperations { get; private set; }

    // ======================= «Механика» ленты =================================

    /// <summary>Перемотка ленты к самому началу.</summary>
    public void Rewind()
    {
        HeadPosition = 0;
        RewindOperations++;
    }

    /// <summary>Промотка вперёд на count блоков (не дальше конца ленты).</summary>
    public void SeekForward(int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        HeadPosition += Math.Min(count, BlockCount - HeadPosition);
    }

    /// <summary>Перемотка назад на count блоков (не раньше начала ленты).</summary>
    public void SeekBackward(int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        HeadPosition -= Math.Min(count, HeadPosition);
        RewindOperations++;
    }

    /// <summary>
    /// Прочитать блок под головкой и продвинуть ленту на один блок вперёд.
    /// Возвращает null, если лента кончилась.
    /// </summary>
    public TapeBlock? ReadBlock()
    {
        if (HeadPosition >= _blocks.Count) return null;
        return _blocks[HeadPosition++];
    }

    /// <summary>
    /// Найти блок по имени: полная перемотка к началу + последовательный поиск.
    /// После вызова головка стоит СРАЗУ ПОСЛЕ найденного блока (или null — не найден).
    /// </summary>
    public TapeBlock? Find(string name)
    {
        Rewind();
        while (ReadBlock() is { } block)
            if (block.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return block;
        return null;
    }

    // ======================= Запись на ленту ==================================

    /// <summary>Записать новый блок в конец ленты (дописывание).</summary>
    public void WriteBlock(string name, ushort[] words)
    {
        if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.IndexOfAny(['[', ']', '\r', '\n']) >= 0)
            throw new ArgumentException("Недопустимое имя блока.");
        if (words.Length == 0 || words.Length > EmulatorCPU.Architecture.Memory.Size)
            throw new ArgumentException("Размер блока должен быть от 1 до 4096 слов.");
        if (_blocks.Any(block => block.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Блок {name} уже есть на ленте.");
        _blocks.Add(new TapeBlock(name, (ushort[])words.Clone()));
    }

    // ======================= Файловый образ ленты =============================

    /// <summary>Сохранить ленту в файл образа (*.tape).</summary>
    public void SaveImage(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Образ магнитной ленты EmulatorCPU");
        foreach (var block in _blocks)
        {
            sb.AppendLine($"[{block.Name}]");
            for (int i = 0; i < block.Words.Length; i++)
            {
                sb.Append(block.Words[i].ToString("X4"));
                sb.Append((i + 1) % 8 == 0 || i == block.Words.Length - 1 ? '\n' : ' ');
            }
        }
        File.WriteAllText(path, sb.ToString());
    }

    /// <summary>Загрузить ленту из файла образа (*.tape).</summary>
    public static MagneticTapeStorage LoadImage(string path)
    {
        var tape = new MagneticTapeStorage();
        string? currentName = null;
        var words = new List<ushort>();

        void FlushBlock()
        {
            if (currentName is not null)
                tape.WriteBlock(currentName, words.ToArray());
            words.Clear();
        }

        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                FlushBlock();
                currentName = line[1..^1].Trim();
                continue;
            }
            if (currentName is null) throw new FormatException("Перед словами блока требуется строка [имя].");
            foreach (var token in line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                words.Add(Convert.ToUInt16(token, 16));
        }
        FlushBlock();
        return tape;
    }

    /// <summary>Краткое состояние устройства (для консоли).</summary>
    public override string ToString() =>
        $"Магнитная лента: блоков {BlockCount}, головка на блоке {HeadPosition}, перемоток {RewindOperations}";
}
