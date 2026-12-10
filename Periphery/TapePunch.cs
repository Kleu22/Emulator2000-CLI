// ============================================================================
//  TapePunch.cs — перфоратор (вывод на перфоленту)
//  Модуль 4: Периферия
// ----------------------------------------------------------------------------
//  Порт 3 — пословный вывод на перфоленту: каждая команда OUT «пробивает»
//  одно слово (ряд отверстий). Пробитая лента накапливается в устройстве,
//  её можно посмотреть (визуализация рядов отверстий) и сохранить в файл,
//  а затем заправить обратно в ленту ввода — так замыкается круг
//  «вывод -> носитель -> ввод», как на реальных машинах.
//
//  Визуализация одного слова (16 дорожек):  ● — пробито, ○ — не пробито.
// ============================================================================

using System.Text;
using EmulatorCPU.Architecture;

namespace EmulatorCPU.Periphery;

/// <summary>Перфоратор: пословная запись на выходную перфоленту.</summary>
public sealed class TapePunch : IIoDevice
{
    /// <summary>Порт перфоратора.</summary>
    public const int PunchPort = 3;

    private readonly List<ushort> _cells = new();

    public string Name => $"Перфоратор (порт {PunchPort}, вывод на перфоленту)";
    public int Port => PunchPort;

    /// <summary>Пробитые слова (выходная лента).</summary>
    public IReadOnlyList<ushort> Cells => _cells;

    /// <summary>Сколько слов пробито.</summary>
    public int PunchedCount => _cells.Count;

    /// <summary>Перфоратор — устройство вывода, чтение из него невозможно.</summary>
    public bool TryRead(out ushort value)
    {
        value = 0;
        return false;
    }

    /// <summary>Пробить одно слово на ленте.</summary>
    public void Write(ushort value) => _cells.Add(value);

    /// <summary>Снять готовую ленту (очистить устройство).</summary>
    public void Reset() => _cells.Clear();

    // --------------------------- Готовая лента --------------------------------

    /// <summary>Снять ленту как массив слов (например, чтобы заправить в ленту ввода).</summary>
    public ushort[] TakeTape()
    {
        var result = _cells.ToArray();
        _cells.Clear();
        return result;
    }

    /// <summary>Сохранить пробитую ленту в hex-файл (по слову на строку).</summary>
    public void SaveToFile(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Перфолента, пробитая перфоратором EmulatorCPU");
        foreach (var w in _cells)
            sb.AppendLine(w.ToString("X4"));
        File.WriteAllText(path, sb.ToString());
    }

    // --------------------------- Визуализация ---------------------------------

    /// <summary>Нарисовать ряд отверстий для одного слова: ● пробито, ○ нет.</summary>
    public static string RenderRow(ushort word)
    {
        var sb = new StringBuilder(16);
        for (int bit = 15; bit >= 0; bit--)
            sb.Append((word & (1 << bit)) != 0 ? '●' : '○');
        return sb.ToString();
    }

    /// <summary>Нарисовать фрагмент ленты (первые count слов).</summary>
    public string Render(int count = 16)
    {
        if (_cells.Count == 0) return "(лента пуста — ничего не пробито)";
        var sb = new StringBuilder();
        sb.AppendLine("Перфолента (16 дорожек, ● = пробито):");
        int shown = Math.Min(count, _cells.Count);
        for (int i = 0; i < shown; i++)
            sb.AppendLine($"  {i,3}: {RenderRow(_cells[i])}  0x{_cells[i]:X4}");
        if (_cells.Count > shown)
            sb.AppendLine($"  ... ещё {_cells.Count - shown} слов");
        return sb.ToString();
    }
}
