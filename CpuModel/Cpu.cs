using System.Text;
using EmulatorCPU.Architecture;

namespace EmulatorCPU.CpuModel;

/// <summary>Состояние процессора после шага исполнения.</summary>
public enum CpuStatus
{
    Running,        // работает, можно делать следующий шаг
    Halted,         // остановлен командой HALT
    Error,          // аварийная остановка (неверная команда и т.п.)
}

/// <summary>Исключение времени исполнения процессора.</summary>
public sealed class CpuException(string message) : Exception(message);

/// <summary>Модель процессора: 8 регистров, PC, флаги, память, шина ввода/вывода.</summary>
public sealed class Cpu
{
    /// <summary>Номер регистра, используемого как указатель стека (SP).</summary>
    public const int StackPointerReg = 7;

    /// <summary>Частота процессора в герцах (условная — для оценки времени).</summary>
    public const long ClockHz = 1_000_000;   // 1 МГц, как у ранних микроЭВМ

    // ------------------------- Регистровый файл ------------------------------

    /// <summary>Регистры общего назначения R0..R7 (R7 = SP).</summary>
    public ushort[] R { get; } = new ushort[8];

    /// <summary>Счётчик команд.</summary>
    public ushort PC { get; private set; }

    /// <summary>Флаги Z, N, C.</summary>
    public Flags Flags { get; private set; }

    /// <summary>Текущее состояние процессора.</summary>
    public CpuStatus Status { get; private set; } = CpuStatus.Halted;

    /// <summary>Сообщение об ошибке (если Status == Error).</summary>
    public string? LastError { get; private set; }

    /// <summary>Счётчик исполненных команд.</summary>
    public long InstructionsExecuted { get; private set; }

    /// <summary>Счётчик тактов (сумма «цен» исполненных команд).</summary>
    public long Cycles { get; private set; }

    // ------------------------- Внешние блоки ---------------------------------

    /// <summary>Оперативная память.</summary>
    public Memory Ram { get; }

    /// <summary>Шина ввода/вывода (порты 0..31).</summary>
    public IoBus Bus { get; }

    // ------------------------- Отладка и обвязка ------------------------------

    /// <summary>Счётчики исполнений по каждой команде (индекс = код операции).</summary>
    private readonly long[] _opcodeStats = new long[OpTable.Count];

    /// <summary>Число выполненных переходов (для статистики).</summary>
    public long JumpsExecuted { get; private set; }

    /// <summary>Число обращений к памяти (чтение + запись данных, без выборки).</summary>
    public long MemoryAccesses { get; private set; }

    /// <summary>Число обращений к портам ввода/вывода.</summary>
    public long IoAccesses { get; private set; }

    public Cpu(Memory? ram = null, IoBus? bus = null)
    {
        Ram = ram ?? new Memory();
        Bus = bus ?? new IoBus();
        Reset();
    }

    // ============================ УПРАВЛЕНИЕ =================================

    /// <summary>Сброс процессора: регистры и PC в ноль, SP = вершина стека, флаги сняты.</summary>
    public void Reset()
    {
        Array.Clear(R);
        R[StackPointerReg] = Memory.StackTop;
        PC = 0;
        Flags = new Flags();
        Status = CpuStatus.Running;
        LastError = null;
        InstructionsExecuted = 0;
        Cycles = 0;
        JumpsExecuted = 0;
        MemoryAccesses = 0;
        IoAccesses = 0;
        Array.Clear(_opcodeStats);
    }

    // ======================= ЗАГРУЗЧИК (ОП <-> код) ==========================

    /// <summary>Загрузить машинный код в оперативную память и сбросить CPU.</summary>
    public void LoadProgram(ushort[] words, ushort startAddress = 0)
    {
        Ram.LoadProgram(words, startAddress);
        Reset();
        PC = startAddress;
    }

    /// <summary>Загрузить программу из двоичного файла (младший байт первым).</summary>
    public void LoadProgramFromBytes(byte[] bytes, ushort startAddress = 0)
    {
        if (bytes.Length % 2 != 0) throw new FormatException("Нечётный размер BIN.");
        var words = new ushort[bytes.Length / 2];
        for (int i = 0; i < words.Length; i++)
            words[i] = (ushort)(bytes[i * 2] | (bytes[i * 2 + 1] << 8));
        LoadProgram(words, startAddress);
    }

    // ============================ ЦИКЛ ПРОЦЕССОРА ==============================

    /// <summary>Выборка следующего слова по PC с инкрементом PC.</summary>
    private ushort Fetch()
    {
        ushort word = Ram.Read(PC);
        PC = (ushort)(PC + 1);
        return word;
    }

    /// <summary>
    /// Выполнить одну команду (выборка -> декодирование -> исполнение).
    /// Возвращает декодированную команду (для трассировки) или null при останове.
    /// </summary>
    public DecodedInstruction? Step()
    {
        if (Status != CpuStatus.Running) return null;

        DecodedInstruction instr;
        ushort firstWord;
        ushort? secondWord = null;
        try
        {
            // --- Выборка и декодирование ---
            firstWord = Fetch();
            var head = InstructionCodec.DecodeWord(firstWord);
            if (head.Words == 2)
                secondWord = Fetch();
            instr = InstructionCodec.Decode(firstWord, secondWord);

            // --- Исполнение ---
            Execute(instr);
            InstructionsExecuted++;
            Cycles += CycleCost(instr.Code);
            _opcodeStats[(int)instr.Code]++;
        }
        catch (CpuException ex)
        {
            Status = CpuStatus.Error;
            LastError = ex.Message;
            return null;
        }

        return instr;
    }

    /// <summary>Запуск программы до HALT, ошибки или лимита команд.</summary>
    public CpuStatus Run(long maxInstructions = 1_000_000)
    {
        while (Status == CpuStatus.Running)
        {
            Step();
            if (InstructionsExecuted >= maxInstructions && Status == CpuStatus.Running)
            {
                Status = CpuStatus.Error;
                LastError = $"Превышен лимит в {maxInstructions} команд — вероятно, программа зациклилась.";
            }
        }
        return Status;
    }


    /// <summary>Тактовая «цена» команды: память и порты медленнее АЛУ.</summary>
    public static int CycleCost(OpCode code) => code switch
    {
        OpCode.NOP or OpCode.HALT => 1,
        OpCode.MOV or OpCode.INC or OpCode.NEG or OpCode.NOT => 2,
        OpCode.ADD or OpCode.SUB or OpCode.AND or OpCode.OR
            or OpCode.XOR or OpCode.SHL or OpCode.SHR or OpCode.CMP => 2,
        OpCode.MOVI => 3,                       // два слова: лишняя выборка
        OpCode.MUL or OpCode.DIV or OpCode.MOD => 8,
        OpCode.LDR or OpCode.STR => 5,          // обращение к ОП + два слова
        OpCode.LDRR or OpCode.STRR => 4,        // обращение к ОП
        OpCode.PUSH or OpCode.POP => 4,
        OpCode.JMP or OpCode.JZ or OpCode.JNZ or OpCode.JN => 3,
        OpCode.CALL or OpCode.RET => 6,
        OpCode.IN or OpCode.OUT => 6,           // порты — самые медленные
        _ => 2
    };

    // ==================== ДЕКОДЕР: switch/case по коду операции ==============

    private void Execute(DecodedInstruction i)
    {
        switch (i.Code)
        {
            // ---------------------- служебные --------------------------------
            case OpCode.NOP:
                break;

            case OpCode.HALT:
                Status = CpuStatus.Halted;
                break;

            // ---------------------- пересылка данных --------------------------
            case OpCode.MOVI:   // MOVI Rd, imm16
                R[i.Rd] = Imm(i);
                break;

            case OpCode.MOV:    // MOV Rd, Rs
                R[i.Rd] = R[i.Rs];
                break;

            case OpCode.LDR:    // LDR Rd, [addr] — загрузка из ОП
                R[i.Rd] = Ram.Read(Imm(i));
                MemoryAccesses++;
                break;

            case OpCode.STR:    // STR Rs, [addr] — запись в ОП
                Ram.Write(Imm(i), R[i.Rs]);
                MemoryAccesses++;
                break;

            case OpCode.LDRR:   // LDRR Rd, [Rs] — загрузка по адресу из регистра
                R[i.Rd] = Ram.Read(R[i.Rs]);
                MemoryAccesses++;
                break;

            case OpCode.STRR:   // STRR [Rd], Rs — запись по адресу из регистра
                Ram.Write(R[i.Rd], R[i.Rs]);
                MemoryAccesses++;
                break;

            // ---------------------- арифметика (АЛУ) --------------------------
            case OpCode.ADD: (R[i.Rd], Flags) = Alu.Add(R[i.Rd], R[i.Rs]); break;
            case OpCode.SUB: (R[i.Rd], Flags) = Alu.Sub(R[i.Rd], R[i.Rs]); break;
            case OpCode.MUL: (R[i.Rd], Flags) = Alu.Mul(R[i.Rd], R[i.Rs]); break;
            case OpCode.DIV: (R[i.Rd], Flags) = Alu.Div(R[i.Rd], R[i.Rs]); break;
            case OpCode.MOD: (R[i.Rd], Flags) = Alu.Mod(R[i.Rd], R[i.Rs]); break;
            case OpCode.INC: (R[i.Rd], Flags) = Alu.Inc(R[i.Rd]);          break;
            case OpCode.NEG: (R[i.Rd], Flags) = Alu.Neg(R[i.Rd]);          break;

            // ---------------------- логика (АЛУ) ------------------------------
            case OpCode.AND: (R[i.Rd], Flags) = Alu.And(R[i.Rd], R[i.Rs]); break;
            case OpCode.OR:  (R[i.Rd], Flags) = Alu.Or(R[i.Rd], R[i.Rs]);  break;
            case OpCode.XOR: (R[i.Rd], Flags) = Alu.Xor(R[i.Rd], R[i.Rs]); break;
            case OpCode.NOT: (R[i.Rd], Flags) = Alu.Not(R[i.Rd]);          break;
            case OpCode.SHL: (R[i.Rd], Flags) = Alu.Shl(R[i.Rd], R[i.Rs]); break;
            case OpCode.SHR: (R[i.Rd], Flags) = Alu.Shr(R[i.Rd], R[i.Rs]); break;

            // ---------------------- сравнение ---------------------------------
            case OpCode.CMP:  // CMP Rd, Rs — только флаги, регистры не меняются
                Flags = Alu.Cmp(R[i.Rd], R[i.Rs]);
                break;

            // ---------------------- переходы ----------------------------------
            case OpCode.JMP:
                PC = Imm(i);
                JumpsExecuted++;
                break;

            case OpCode.JZ:
                if (Flags.Z) { PC = Imm(i); JumpsExecuted++; }
                break;

            case OpCode.JNZ:
                if (!Flags.Z) { PC = Imm(i); JumpsExecuted++; }
                break;

            case OpCode.JN:
                if (Flags.N) { PC = Imm(i); JumpsExecuted++; }
                break;

            case OpCode.CALL:           // CALL addr: адрес возврата — в стек
                Push(PC);
                PC = Imm(i);
                JumpsExecuted++;
                break;

            case OpCode.RET:            // RET: адрес возврата — из стека
                PC = Pop();
                JumpsExecuted++;
                break;

            // ---------------------- стек ---------------------------------------
            case OpCode.PUSH:
                Push(R[i.Rs]);
                break;

            case OpCode.POP:
                R[i.Rd] = Pop();
                break;

            // ---------------------- ввод/вывод ---------------------------------
            case OpCode.IN:             // IN Rd, port
                IoAccesses++;
                if (Bus.TryRead(i.Port, out ushort input))
                {
                    R[i.Rd] = input;
                    Flags = new Flags { Z = input == 0, N = (input & 0x8000) != 0, C = Flags.C };
                }
                else
                {
                    R[i.Rd] = 0;
                    Flags = new Flags { Z = true, N = false, C = Flags.C }; // данных нет: Z=1
                }
                break;

            case OpCode.OUT:            // OUT port, Rs
                Bus.Write(i.Port, R[i.Rs]);
                IoAccesses++;
                break;

            // ---------------------- неизвестный код ----------------------------
            default:
                throw new CpuException($"Неизвестный код операции 0x{(int)i.Code:X2} по адресу {PC - 1}.");
        }
    }

    // ============================ Стек (через R7) ==============================

    /// <summary>Положить слово в стек: SP = SP - 1; ОП[SP] = value.</summary>
    private void Push(ushort value)
    {
        ushort sp = (ushort)(R[StackPointerReg] - 1);
        R[StackPointerReg] = sp;
        Ram.Write(sp, value);
        MemoryAccesses++;
    }

    /// <summary>Снять слово со стека: value = ОП[SP]; SP = SP + 1.</summary>
    private ushort Pop()
    {
        ushort sp = R[StackPointerReg];
        if (sp >= Memory.StackTop)
            throw new CpuException("Стек пуст — POP/RET при пустом стеке.");
        ushort value = Ram.Read(sp);
        R[StackPointerReg] = (ushort)(sp + 1);
        MemoryAccesses++;
        return value;
    }


    /// <summary>Второе слово команды (адрес/константа) с проверкой наличия.</summary>
    private static ushort Imm(DecodedInstruction i) =>
        i.Immediate ?? throw new CpuException($"Команда {i.Code} без второго слова (адрес/константа).");


    /// <summary>Текстовое представление состояния регистров и флагов (для отладчика).</summary>
    public string DumpRegisters()
    {
        var sb = new StringBuilder();
        for (int r = 0; r < 8; r += 4)
        {
            for (int k = r; k < r + 4; k++)
                sb.Append($"  R{k}=0x{R[k]:X4} ({(short)R[k],6})");
            sb.AppendLine();
        }
        sb.AppendLine($"  PC=0x{PC:X4}   SP(R7)=0x{R[StackPointerReg]:X4}   флаги: {Flags}");
        sb.AppendLine($"  Состояние: {Status}   исполнено команд: {InstructionsExecuted}   тактов: {Cycles}");
        if (LastError is not null) sb.AppendLine($"  Ошибка: {LastError}");
        return sb.ToString();
    }

    /// <summary>Статистика исполнения: сколько раз выполнялась каждая команда.</summary>
    public string DumpStatistics()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Статистика исполнения:");
        sb.AppendLine($"  Всего команд:        {InstructionsExecuted}");
        sb.AppendLine($"  Всего тактов:        {Cycles} (≈{(double)Cycles / ClockHz * 1000:F3} мс при {ClockHz / 1_000_000} МГц)");
        sb.AppendLine($"  Переходов:           {JumpsExecuted}");
        sb.AppendLine($"  Обращений к ОП:      {MemoryAccesses} (без выборки команд)");
        sb.AppendLine($"  Обращений к портам:  {IoAccesses}");
        sb.AppendLine("  По командам:");
        for (int i = 0; i < OpTable.Count; i++)
            if (_opcodeStats[i] > 0)
                sb.AppendLine($"    {OpTable.Get((OpCode)i).Mnemonic,-6} × {_opcodeStats[i]}");
        return sb.ToString();
    }

}
