// ============================================================================
//  OpCodes.cs — система команд процессора (32 команды)
//  Модуль 1: Архитектура процессора
// ----------------------------------------------------------------------------
//  Разрядность слова:      16 бит
//  Регистры общего назн.:  R0..R7 (8 шт., 16 бит каждый)
//  Регистр R7 по соглашению — указатель стека (SP)
//  Счётчик команд:         PC (16 бит)
//  Флаги:                  Z (ноль), N (знак/меньше), C (перенос)
//  Память:                 4096 слов по 16 бит
//
//  Формат команды (1-е слово):
//    [15..11] код операции (5 бит, 0x00..0x1F)
//    [10.. 8] регистр-приёмник Rd
//    [ 7.. 5] регистр-источник Rs
//    [ 4.. 0] не используется / номер порта (для IN/OUT)
//
//  Команды с непосредственным операндом/адресом занимают 2 слова:
//  во втором слове хранится 16-битное значение (адрес или константа).
// ============================================================================

namespace EmulatorCPU.Architecture;

/// <summary>Коды операций — ровно 32 команды (0x00..0x1F).</summary>
public enum OpCode : byte
{
    // ---- Служебные -------------------------------------------------------
    NOP  = 0x00,   // пустая операция
    HALT = 0x01,   // остановка процессора

    // ---- Пересылка данных -------------------------------------------------
    MOVI = 0x02,   // MOVI Rd, imm16      — загрузка константы (2 слова)
    MOV  = 0x03,   // MOV  Rd, Rs         — копирование регистра
    LDR  = 0x04,   // LDR  Rd, [addr]     — загрузка из ОП по адресу (2 слова)
    STR  = 0x05,   // STR  Rs, [addr]     — запись в ОП по адресу (2 слова)
    LDRR = 0x06,   // LDRR Rd, [Rs]       — загрузка из ОП, адрес в регистре
    STRR = 0x07,   // STRR [Rd], Rs       — запись в ОП, адрес в регистре

    // ---- Арифметика --------------------------------------------------------
    ADD  = 0x08,   // ADD Rd, Rs   Rd = Rd + Rs
    SUB  = 0x09,   // SUB Rd, Rs   Rd = Rd - Rs
    MUL  = 0x0A,   // MUL Rd, Rs   Rd = Rd * Rs (младшие 16 бит)
    DIV  = 0x0B,   // DIV Rd, Rs   Rd = Rd / Rs (целочисленное)
    MOD  = 0x0C,   // MOD Rd, Rs   Rd = Rd % Rs
    INC  = 0x0D,   // INC Rd       Rd = Rd + 1
    NEG  = 0x0E,   // NEG Rd       Rd = -Rd

    // ---- Логика -------------------------------------------------------------
    AND  = 0x0F,   // AND Rd, Rs
    OR   = 0x10,   // OR  Rd, Rs
    XOR  = 0x11,   // XOR Rd, Rs
    NOT  = 0x12,   // NOT Rd
    SHL  = 0x13,   // SHL Rd, Rs   сдвиг влево на Rs бит
    SHR  = 0x14,   // SHR Rd, Rs   логический сдвиг вправо на Rs бит

    // ---- Сравнение ------------------------------------------------------------
    CMP  = 0x15,   // CMP Rd, Rs   установка флагов по результату Rd - Rs

    // ---- Переходы ---------------------------------------------------------------
    JMP  = 0x16,   // JMP  addr    безусловный переход (2 слова)
    JZ   = 0x17,   // JZ   addr    переход, если Z=1 (равно/ноль)
    JNZ  = 0x18,   // JNZ  addr    переход, если Z=0
    JN   = 0x19,   // JN   addr    переход, если N=1 (меньше/отрицательно)
    CALL = 0x1A,   // CALL addr    вызов подпрограммы (адрес возврата в стек)
    RET  = 0x1B,   // RET          возврат из подпрограммы

    // ---- Стек (через R7/SP) ------------------------------------------------------
    PUSH = 0x1C,   // PUSH Rs      положить регистр в стек
    POP  = 0x1D,   // POP  Rd      снять со стека в регистр

    // ---- Ввод/вывод через порты ----------------------------------------------------
    IN   = 0x1E,   // IN  Rd, port   чтение из порта в регистр
    OUT  = 0x1F,   // OUT port, Rs   запись регистра в порт
}

/// <summary>Тип операндов команды — определяет формат кодирования.</summary>
public enum OperandKind
{
    None,        // без операндов (NOP, HALT, RET)
    Reg,         // один регистр-приёмник (INC, NOT, NEG, POP)
    RegSrc,      // один регистр-источник (PUSH)
    RegReg,      // два регистра: Rd, Rs (арифметика, логика, CMP, MOV)
    RegImm,      // регистр + 16-битная константа (MOVI) — 2 слова
    RegAddr,     // регистр + адрес [addr] (LDR) — 2 слова
    AddrReg,     // адрес [addr] + регистр (STR) — 2 слова
    Addr,        // только адрес (переходы, CALL) — 2 слова
    RegIndReg,   // Rd, [Rs] (LDRR)
    IndRegReg,   // [Rd], Rs (STRR)
    RegPort,     // регистр + номер порта (IN)
    PortReg,     // номер порта + регистр (OUT)
}

/// <summary>Описание одной команды системы команд.</summary>
public sealed class OpInfo
{
    public required OpCode Code { get; init; }
    public required string Mnemonic { get; init; }
    public required OperandKind Operands { get; init; }
    public required string Syntax { get; init; }
    public required string Description { get; init; }

    /// <summary>Длина команды в словах (1 или 2).</summary>
    public int Words => Operands is OperandKind.RegImm or OperandKind.RegAddr
        or OperandKind.AddrReg or OperandKind.Addr ? 2 : 1;
}

/// <summary>Таблица всех 32 команд. Используется ассемблером, дизассемблером и декодером.</summary>
public static class OpTable
{
    private static readonly OpInfo[] _ops =
    [
        new() { Code = OpCode.NOP,  Mnemonic = "NOP",  Operands = OperandKind.None,      Syntax = "NOP",            Description = "Пустая операция" },
        new() { Code = OpCode.HALT, Mnemonic = "HALT", Operands = OperandKind.None,      Syntax = "HALT",           Description = "Остановка процессора" },
        new() { Code = OpCode.MOVI, Mnemonic = "MOVI", Operands = OperandKind.RegImm,    Syntax = "MOVI Rd, imm",   Description = "Rd = константа (16 бит)" },
        new() { Code = OpCode.MOV,  Mnemonic = "MOV",  Operands = OperandKind.RegReg,    Syntax = "MOV Rd, Rs",     Description = "Rd = Rs" },
        new() { Code = OpCode.LDR,  Mnemonic = "LDR",  Operands = OperandKind.RegAddr,   Syntax = "LDR Rd, [addr]", Description = "Rd = ОП[addr]" },
        new() { Code = OpCode.STR,  Mnemonic = "STR",  Operands = OperandKind.AddrReg,   Syntax = "STR Rs, [addr]", Description = "ОП[addr] = Rs" },
        new() { Code = OpCode.LDRR, Mnemonic = "LDRR", Operands = OperandKind.RegIndReg, Syntax = "LDRR Rd, [Rs]",  Description = "Rd = ОП[Rs]" },
        new() { Code = OpCode.STRR, Mnemonic = "STRR", Operands = OperandKind.IndRegReg, Syntax = "STRR [Rd], Rs",  Description = "ОП[Rd] = Rs" },
        new() { Code = OpCode.ADD,  Mnemonic = "ADD",  Operands = OperandKind.RegReg,    Syntax = "ADD Rd, Rs",     Description = "Rd = Rd + Rs; флаги Z,N,C" },
        new() { Code = OpCode.SUB,  Mnemonic = "SUB",  Operands = OperandKind.RegReg,    Syntax = "SUB Rd, Rs",     Description = "Rd = Rd - Rs; флаги Z,N,C" },
        new() { Code = OpCode.MUL,  Mnemonic = "MUL",  Operands = OperandKind.RegReg,    Syntax = "MUL Rd, Rs",     Description = "Rd = Rd * Rs (мл. 16 бит); флаги Z,N" },
        new() { Code = OpCode.DIV,  Mnemonic = "DIV",  Operands = OperandKind.RegReg,    Syntax = "DIV Rd, Rs",     Description = "Rd = Rd / Rs; флаги Z,N; при делении на 0 — C=1, Rd=0" },
        new() { Code = OpCode.MOD,  Mnemonic = "MOD",  Operands = OperandKind.RegReg,    Syntax = "MOD Rd, Rs",     Description = "Rd = Rd % Rs; флаги Z,N; при делении на 0 — C=1, Rd=0" },
        new() { Code = OpCode.INC,  Mnemonic = "INC",  Operands = OperandKind.Reg,       Syntax = "INC Rd",         Description = "Rd = Rd + 1; флаги Z,N,C" },
        new() { Code = OpCode.NEG,  Mnemonic = "NEG",  Operands = OperandKind.Reg,       Syntax = "NEG Rd",         Description = "Rd = -Rd; флаги Z,N" },
        new() { Code = OpCode.AND,  Mnemonic = "AND",  Operands = OperandKind.RegReg,    Syntax = "AND Rd, Rs",     Description = "Rd = Rd AND Rs; флаги Z,N" },
        new() { Code = OpCode.OR,   Mnemonic = "OR",   Operands = OperandKind.RegReg,    Syntax = "OR Rd, Rs",      Description = "Rd = Rd OR Rs; флаги Z,N" },
        new() { Code = OpCode.XOR,  Mnemonic = "XOR",  Operands = OperandKind.RegReg,    Syntax = "XOR Rd, Rs",     Description = "Rd = Rd XOR Rs; флаги Z,N" },
        new() { Code = OpCode.NOT,  Mnemonic = "NOT",  Operands = OperandKind.Reg,       Syntax = "NOT Rd",         Description = "Rd = NOT Rd; флаги Z,N" },
        new() { Code = OpCode.SHL,  Mnemonic = "SHL",  Operands = OperandKind.RegReg,    Syntax = "SHL Rd, Rs",     Description = "Rd = Rd << Rs; флаги Z,N,C (выдвинутый бит)" },
        new() { Code = OpCode.SHR,  Mnemonic = "SHR",  Operands = OperandKind.RegReg,    Syntax = "SHR Rd, Rs",     Description = "Rd = Rd >> Rs (логич.); флаги Z,N,C" },
        new() { Code = OpCode.CMP,  Mnemonic = "CMP",  Operands = OperandKind.RegReg,    Syntax = "CMP Rd, Rs",     Description = "Флаги по результату Rd - Rs, регистры не меняются" },
        new() { Code = OpCode.JMP,  Mnemonic = "JMP",  Operands = OperandKind.Addr,      Syntax = "JMP addr",       Description = "PC = addr" },
        new() { Code = OpCode.JZ,   Mnemonic = "JZ",   Operands = OperandKind.Addr,      Syntax = "JZ addr",        Description = "Если Z=1: PC = addr" },
        new() { Code = OpCode.JNZ,  Mnemonic = "JNZ",  Operands = OperandKind.Addr,      Syntax = "JNZ addr",       Description = "Если Z=0: PC = addr" },
        new() { Code = OpCode.JN,   Mnemonic = "JN",   Operands = OperandKind.Addr,      Syntax = "JN addr",        Description = "Если N=1: PC = addr (Rd < Rs после CMP)" },
        new() { Code = OpCode.CALL, Mnemonic = "CALL", Operands = OperandKind.Addr,      Syntax = "CALL addr",      Description = "PUSH PC; PC = addr" },
        new() { Code = OpCode.RET,  Mnemonic = "RET",  Operands = OperandKind.None,      Syntax = "RET",            Description = "POP PC" },
        new() { Code = OpCode.PUSH, Mnemonic = "PUSH", Operands = OperandKind.RegSrc,    Syntax = "PUSH Rs",        Description = "Стек: SP=SP-1; ОП[SP]=Rs" },
        new() { Code = OpCode.POP,  Mnemonic = "POP",  Operands = OperandKind.Reg,       Syntax = "POP Rd",         Description = "Стек: Rd=ОП[SP]; SP=SP+1" },
        new() { Code = OpCode.IN,   Mnemonic = "IN",   Operands = OperandKind.RegPort,   Syntax = "IN Rd, port",    Description = "Rd = порт[port]; если данных нет — Rd=0, Z=1" },
        new() { Code = OpCode.OUT,  Mnemonic = "OUT",  Operands = OperandKind.PortReg,   Syntax = "OUT port, Rs",   Description = "порт[port] = Rs" },
    ];

    /// <summary>Всего команд — строго 32.</summary>
    public const int Count = 32;

    public static IReadOnlyList<OpInfo> All => _ops;

    public static OpInfo Get(OpCode code) => _ops[(int)code];

    public static OpInfo? FindByMnemonic(string mnemonic) =>
        _ops.FirstOrDefault(o => o.Mnemonic.Equals(mnemonic, StringComparison.OrdinalIgnoreCase));

    static OpTable()
    {
        // Контроль целостности системы команд: коды 0x00..0x1F без пропусков и дублей.
        if (_ops.Length != Count)
            throw new InvalidOperationException($"Система команд должна содержать {Count} команд, а содержит {_ops.Length}.");
        for (int i = 0; i < Count; i++)
            if ((int)_ops[i].Code != i)
                throw new InvalidOperationException($"Нарушена нумерация кодов операций в позиции {i}.");
    }
}
