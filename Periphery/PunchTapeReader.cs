// ============================================================================
//  PunchTapeReader.cs — лента ввода (перфолента)
//  Модуль 4: Периферия
// ----------------------------------------------------------------------------
//  Порт 1 — последовательный ввод слов с ленты.
//  Лента загружается из текстового файла (по символам) или из массива слов.
//  Чтение посимвольное, без возврата назад — как у реальной перфоленты.
//  Когда лента кончилась, TryRead возвращает false, а процессор
//  выставляет флаг Z=1 и кладёт в регистр 0 — программа может это проверить.
// ============================================================================

using EmulatorCPU.Architecture;

namespace EmulatorCPU.Periphery;

/// <summary>Лента ввода: очередь 16-битных слов с последовательным доступом.</summary>
public sealed class PunchTapeReader : IIoDevice
{
    /// <summary>Порт ленты ввода.</summary>
    public const int InputPort = 1;

    private readonly Queue<ushort> _cells = new();
    private int _totalLoaded;

    public string Name => $"Лента ввода (порт {InputPort})";
    public int Port => InputPort;

    /// <summary>Сколько слов было загружено на ленту.</summary>
    public int TotalLoaded => _totalLoaded;

    /// <summary>Сколько слов осталось непрочитанными.</summary>
    public int Remaining => _cells.Count;

    // --------------------------- Заправка ленты -------------------------------

    /// <summary>Заправить ленту текстом: каждый символ — одно слово (код символа).</summary>
    public void LoadText(string text)
    {
        foreach (char c in text)
            _cells.Enqueue(c);
        _totalLoaded = _cells.Count;
    }

    /// <summary>Заправить ленту массивом слов.</summary>
    public void LoadWords(IEnumerable<ushort> words)
    {
        foreach (var w in words)
            _cells.Enqueue(w);
        _totalLoaded = _cells.Count;
    }

    /// <summary>Заправить ленту из файла (текст — посимвольно).</summary>
    public void LoadFromFile(string path) => LoadText(File.ReadAllText(path));

    // --------------------------- Работа устройства ----------------------------

    /// <summary>Прочитать следующее слово с ленты. false — лента кончилась.</summary>
    public bool TryRead(out ushort value)
    {
        if (_cells.Count == 0)
        {
            value = 0;
            return false;
        }
        value = _cells.Dequeue();
        return true;
    }

    /// <summary>Лента ввода — только чтение, запись игнорируется.</summary>
    public void Write(ushort value) { }

    /// <summary>Снять ленту (очистить).</summary>
    public void Reset()
    {
        _cells.Clear();
        _totalLoaded = 0;
    }
}
