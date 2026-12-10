// ============================================================================
//  Memory.cs — модель оперативной памяти
//  Модуль 1: Архитектура процессора (модель памяти)
// ----------------------------------------------------------------------------
//  Память адресуется словами по 16 бит, всего 4096 слов (адреса 0..4095).
//  Стек располагается в старших адресах и растёт вниз (SP стартует с 4095).
// ============================================================================

namespace EmulatorCPU.Architecture;

/// <summary>Модель оперативной памяти: 4096 слов по 16 бит.</summary>
public sealed class Memory
{
    /// <summary>Размер памяти в словах.</summary>
    public const int Size = 4096;

    /// <summary>Адрес вершины стека при сбросе (стек растёт вниз).</summary>
    public const ushort StackTop = Size - 1;

    private readonly ushort[] _cells = new ushort[Size];

    /// <summary>Чтение слова из памяти. Адрес приводится к диапазону памяти.</summary>
    public ushort Read(ushort address) => _cells[address % Size];

    /// <summary>Запись слова в память. Адрес приводится к диапазону памяти.</summary>
    public void Write(ushort address, ushort value) => _cells[address % Size] = value;

    /// <summary>Прямой доступ к ячейке (для дампа памяти в отладчике).</summary>
    public ushort this[int address]
    {
        get => _cells[address % Size];
        set => _cells[address % Size] = value;
    }

    /// <summary>Загрузка массива слов в память с указанного адреса.</summary>
    public void LoadProgram(ushort[] words, ushort startAddress = 0)
    {
        if (startAddress + words.Length > Size)
            throw new ArgumentOutOfRangeException(nameof(words),
                $"Программа из {words.Length} слов не помещается в память с адреса {startAddress}.");
        Array.Clear(_cells);
        Array.Copy(words, 0, _cells, startAddress, words.Length);
    }

    /// <summary>Полная очистка памяти (сброс).</summary>
    public void Clear() => Array.Clear(_cells);

    /// <summary>Дамп диапазона памяти (для консольного отладчика).</summary>
    public ushort[] Dump(int from, int count)
    {
        var result = new ushort[count];
        for (int i = 0; i < count; i++)
            result[i] = _cells[(from + i) % Size];
        return result;
    }
}
