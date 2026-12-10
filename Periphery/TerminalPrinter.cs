// ============================================================================
//  TerminalPrinter.cs — терминал вывода (принтер/экран)
//  Модуль 4: Периферия
// ----------------------------------------------------------------------------
//  Порт 0 — вывод символа (одно 16-битное слово UTF-16).
//  Порт 2 — вывод числа в десятичном виде (со знаком).
//
//  Устройство ведёт «протокол печати» — как бумажная лента принтера:
//  всё напечатанное сохраняется и доступно через Transcript.
// ============================================================================

using System.Text;
using EmulatorCPU.Architecture;

namespace EmulatorCPU.Periphery;

/// <summary>Терминал вывода: печать символов и чисел, протокол печати.</summary>
public sealed class TerminalPrinter : IIoDevice
{
    /// <summary>Порт вывода символа.</summary>
    public const int CharPort = 0;

    /// <summary>Порт вывода десятичного числа.</summary>
    public const int NumberPort = 2;

    private readonly StringBuilder _paper = new();   // «бумажная лента» принтера
    private readonly bool _echoToConsole;
    private readonly int _port;

    private TerminalPrinter(int port, bool echoToConsole)
    {
        _port = port;
        _echoToConsole = echoToConsole;
    }

    /// <summary>Создать посимвольный вывод (порт 0).</summary>
    public static TerminalPrinter CreateCharPrinter(bool echoToConsole = true) =>
        new(CharPort, echoToConsole);

    /// <summary>Создать вывод чисел (порт 2).</summary>
    public static TerminalPrinter CreateNumberPrinter(bool echoToConsole = true) =>
        new(NumberPort, echoToConsole);

    public string Name => _port == CharPort
        ? $"Терминал (порт {CharPort}, посимвольный вывод)"
        : $"Терминал (порт {NumberPort}, вывод чисел)";

    public int Port => _port;

    /// <summary>Весь напечатанный текст (протокол печати).</summary>
    public string Transcript => _paper.ToString();

    /// <summary>Терминал — устройство вывода, чтение из него невозможно.</summary>
    public bool TryRead(out ushort value)
    {
        value = 0;
        return false;
    }

    /// <summary>Печать: символ (порт 0) или десятичное число (порт 2).</summary>
    public void Write(ushort value)
    {
        // Слово 16 бит вмещает любой символ Unicode из базовой плоскости (в т.ч. кириллицу).
        string chunk = _port == CharPort
            ? ((char)value).ToString()
            : ((short)value).ToString();

        _paper.Append(chunk);
        if (_echoToConsole) Console.Write(chunk);
    }

    /// <summary>Очистить протокол печати.</summary>
    public void Reset() => _paper.Clear();
}
