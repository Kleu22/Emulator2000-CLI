// ============================================================================
//  Alu.cs — арифметико-логическое устройство
//  Модуль 1: Архитектура процессора (АЛУ: арифметика, логика, сравнения)
// ----------------------------------------------------------------------------
//  АЛУ работает с 16-битными словами и выставляет флаги:
//    Z (Zero)   — результат равен нулю / операнды равны
//    N (Neg)    — старший бит результата / Rd < Rs при CMP (знаковое)
//    C (Carry)  — перенос/заём / ошибка деления на ноль
// ============================================================================

namespace EmulatorCPU.Architecture;

/// <summary>Набор флагов процессора.</summary>
public struct Flags
{
    public bool Z;   // ноль
    public bool N;   // знак (отрицательный результат / "меньше" при CMP)
    public bool C;   // перенос / заём / ошибка

    public override string ToString() =>
        $"Z={(Z ? 1 : 0)} N={(N ? 1 : 0)} C={(C ? 1 : 0)}";
}

/// <summary>
/// Арифметико-логическое устройство. Все операции — статические,
/// результат возвращается вместе с обновлёнными флагами.
/// </summary>
public static class Alu
{
    /// <summary>Установка флагов Z и N по значению результата.</summary>
    private static Flags Zn(ushort result) => new()
    {
        Z = result == 0,
        N = (result & 0x8000) != 0,
        C = false
    };

    // ============================ АРИФМЕТИКА =================================

    /// <summary>Сложение: a + b. C — перенос из 16-го разряда.</summary>
    public static (ushort Result, Flags F) Add(ushort a, ushort b)
    {
        int r = a + b;
        return ((ushort)r, new Flags { Z = (ushort)r == 0, N = ((ushort)r & 0x8000) != 0, C = r > 0xFFFF });
    }

    /// <summary>Вычитание: a - b. C — заём (a &lt; b беззнаковое).</summary>
    public static (ushort Result, Flags F) Sub(ushort a, ushort b)
    {
        int r = a - b;
        return ((ushort)r, new Flags { Z = (ushort)r == 0, N = ((ushort)r & 0x8000) != 0, C = a < b });
    }

    /// <summary>Умножение: a * b (младшие 16 бит результата).</summary>
    public static (ushort Result, Flags F) Mul(ushort a, ushort b)
    {
        uint r = (uint)a * b;
        ushort low = (ushort)r;
        return (low, new Flags { Z = low == 0, N = (low & 0x8000) != 0, C = r > 0xFFFF });
    }

    /// <summary>Деление: a / b. При b = 0: результат 0, флаг C = 1 (ошибка).</summary>
    public static (ushort Result, Flags F) Div(ushort a, ushort b)
    {
        if (b == 0) return (0, new Flags { Z = true, C = true });
        ushort r = (ushort)(a / b);
        return (r, Zn(r));
    }

    /// <summary>Остаток: a % b. При b = 0: результат 0, флаг C = 1 (ошибка).</summary>
    public static (ushort Result, Flags F) Mod(ushort a, ushort b)
    {
        if (b == 0) return (0, new Flags { Z = true, C = true });
        ushort r = (ushort)(a % b);
        return (r, Zn(r));
    }

    /// <summary>Инкремент: a + 1.</summary>
    public static (ushort Result, Flags F) Inc(ushort a) => Add(a, 1);

    /// <summary>Смена знака: -a (дополнительный код).</summary>
    public static (ushort Result, Flags F) Neg(ushort a)
    {
        ushort r = (ushort)(-(short)a);
        return (r, Zn(r));
    }

    // ============================ ЛОГИКА =====================================

    public static (ushort Result, Flags F) And(ushort a, ushort b) => Let((ushort)(a & b));
    public static (ushort Result, Flags F) Or(ushort a, ushort b)  => Let((ushort)(a | b));
    public static (ushort Result, Flags F) Xor(ushort a, ushort b) => Let((ushort)(a ^ b));
    public static (ushort Result, Flags F) Not(ushort a)           => Let((ushort)~a);

    /// <summary>Сдвиг влево на n бит. C — последний выдвинутый бит.</summary>
    public static (ushort Result, Flags F) Shl(ushort a, int n)
    {
        bool carry = false;
        int value = a;
        for (int i = 0; i < n && i < 32; i++)
        {
            carry = (value & 0x8000) != 0;
            value = (value << 1) & 0xFFFF;
        }
        return ((ushort)value, new Flags { Z = (ushort)value == 0, N = ((ushort)value & 0x8000) != 0, C = carry });
    }

    /// <summary>Логический сдвиг вправо на n бит. C — последний выдвинутый бит.</summary>
    public static (ushort Result, Flags F) Shr(ushort a, int n)
    {
        bool carry = false;
        int value = a;
        for (int i = 0; i < n && i < 32; i++)
        {
            carry = (value & 1) != 0;
            value >>= 1;
        }
        return ((ushort)value, new Flags { Z = (ushort)value == 0, N = false, C = carry });
    }

    // ============================ СРАВНЕНИЕ ==================================

    /// <summary>
    /// Сравнение a и b (как вычитание без записи результата).
    /// Z=1 если равны; N=1 если a &lt; b (знаковое); C=1 если a &lt; b (беззнаковое, заём).
    /// </summary>
    public static Flags Cmp(ushort a, ushort b)
    {
        var (_, f) = Sub(a, b);
        // N по знаковому сравнению, а не просто по старшему биту разности:
        f.N = (short)a < (short)b;
        return f;
    }

    // ------------------------- вспомогательное -------------------------------

    private static (ushort, Flags) Let(ushort r) => (r, Zn(r));
}
