//  Assembler.cs — ассемблер: перевод текста программы в машинный код
//  Модуль 2: Ассемблер / Дизассемблер
//  Синтаксис исходника:
//      ; комментарий до конца строки
//      метка:                  — метка (своей строкой или перед командой)
//      MOVI R0, 10             — регистры R0..R7, числа: 10, 0x0A, 0b101, -3
//      MOVI R1, 'A'            — символьный литерал
//      LDR  R1, [buf]          — адрес: число, метка или выражение buf+2
//      STRR [R2], R3           — косвенная адресация
//      IN   R1, 1 / OUT 0, R1  — порт: число 0..31
//      .word 72, 'H', msg, 0   — слова данных (числа/символы/метки/выражения)
//      .word "Привет", 0       — строковый литерал раскладывается по словам
//      .org 100                — адрес размещения программы (по умолчанию 0)
//      .equ CR, 13             — именованная константа
//
//  Сборка двухпроходная: 1-й проход — таблица меток, 2-й — генерация кода.
using System.Text;
using EmulatorCPU.Architecture;
namespace EmulatorCPU.Assembler;
/// <summary>Ошибка ассемблирования с указанием строки исходника.</summary>
public sealed class AsmException(string message, int line)
    : Exception($"Строка {line}: {message}")
{
    public int Line { get; } = line;
}
/// <summary>Результат сборки: машинный код, адрес загрузки и карта строк (для отладки).</summary>
public sealed class AssemblyResult
{
    public required ushort[] Words { get; init; }
    public required ushort Origin { get; init; }
    /// <summary>Соответствие: адрес слова -> строка исходника (для дизассемблера/отладки).</summary>
    public required IReadOnlyDictionary<int, int> AddressToLine { get; init; }
    /// <summary>Таблица меток: имя -> адрес.</summary>
    public required IReadOnlyDictionary<string, ushort> Labels { get; init; }
    /// <summary>Именованные константы (.equ).</summary>
    public required IReadOnlyDictionary<string, ushort> Constants { get; init; }
    /// <summary>Листинг: адрес, машинный код, исходная строка.</summary>
    public string BuildListing(string source) => Listing.Render(source, this);
}
/// <summary>Ассемблер: текст -> машинный код (двухпроходный).</summary>
public static class Assembler
{
    // Одна разобранная строка исходника (внутреннее представление).
    private sealed record ParsedLine(
        int LineNumber,
        string? Label,
        string? Mnemonic,
        string[] Operands,
        string RawText);
    // Таблица символов: метки (адреса) + константы (.equ).
    private sealed class SymbolTable
    {
        public readonly Dictionary<string, ushort> Labels = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, ushort> Constants = new(StringComparer.OrdinalIgnoreCase);
        public bool TryGet(string name, out ushort value) =>
            Labels.TryGetValue(name, out value) || Constants.TryGetValue(name, out value);
        public bool Contains(string name) =>
            Labels.ContainsKey(name) || Constants.ContainsKey(name);
    }
    /// <summary>Собрать программу из текста на ассемблере.</summary>
    public static AssemblyResult Assemble(string source)
    {
        var lines = ParseLines(source);
        var symbols = new SymbolTable();
        ushort origin = 0;
        ushort pc = 0;
        foreach (var line in lines)
        {
            if (IsDirective(line, ".org"))
            {
                origin = unchecked((ushort)ParseNumber(RequireOperands(line, 1)[0], line.LineNumber));
                pc = origin;
                continue;
            }
            if (IsDirective(line, ".equ"))
            {
                var ops = RequireOperands(line, 2);
                var name = ops[0];
                if (!IsValidLabel(name))
                    throw new AsmException($"Недопустимое имя константы '{name}'.", line.LineNumber);
                if (symbols.Contains(name))
                    throw new AsmException($"Имя '{name}' уже используется.", line.LineNumber);
                symbols.Constants[name] = unchecked((ushort)ParseNumber(ops[1], line.LineNumber));
                continue;
            }
            if (line.Label is not null)
            {
                if (symbols.Contains(line.Label))
                    throw new AsmException($"Метка '{line.Label}' определена дважды.", line.LineNumber);
                symbols.Labels[line.Label] = pc;
            }
            if (line.Mnemonic is null) continue;
            pc = (ushort)(pc + SizeOf(line));
        }
        var words = new List<ushort>();
        var addressToLine = new Dictionary<int, int>();
        pc = origin;
        foreach (var line in lines)
        {
            if (line.Mnemonic is null || IsDirective(line, ".org") || IsDirective(line, ".equ"))
                continue;
            if (IsDirective(line, ".word"))
            {
                foreach (var w in EmitDataWords(line, symbols))
                {
                    addressToLine[pc] = line.LineNumber;
                    words.Add(w);
                    pc++;
                }
                continue;
            }
            addressToLine[pc] = line.LineNumber;
            foreach (var w in EncodeInstruction(line, symbols))
            {
                words.Add(w);
                pc++;
            }
        }
        return new AssemblyResult
        {
            Words = words.ToArray(),
            Origin = origin,
            AddressToLine = addressToLine,
            Labels = symbols.Labels,
            Constants = symbols.Constants
        };
    }
    /// <summary>Собрать и сразу получить шестнадцатеричный текст (по слову на строку).</summary>
    public static string AssembleToHex(string source)
    {
        var result = Assemble(source);
        var sb = new StringBuilder();
        foreach (var w in result.Words)
            sb.AppendLine(w.ToString("X4"));
        return sb.ToString();
    }
    /// <summary>Проверить исходник без генерации кода: вернуть список ошибок.</summary>
    public static IReadOnlyList<string> Validate(string source)
    {
        try
        {
            Assemble(source);
            return [];
        }
        catch (AsmException ex)
        {
            return [ex.Message];
        }
    }
    private static List<ParsedLine> ParseLines(string source)
    {
        var result = new List<ParsedLine>();
        var rawLines = source.Split('\n');
        for (int n = 0; n < rawLines.Length; n++)
        {
            // Убираем комментарий (но не внутри строкового литерала)
            var text = StripComment(rawLines[n]).Trim();
            if (text.Length == 0) continue;
            // Метка: отдельной строкой или перед командой ("start: MOV R0, R1")
            string? label = null;
            int colonAt = FindLabelColon(text);
            if (colonAt >= 0)
            {
                label = text[..colonAt].Trim();
                if (!IsValidLabel(label))
                    throw new AsmException($"Недопустимое имя метки '{label}'.", n + 1);
                text = text[(colonAt + 1)..].Trim();
            }
            if (text.Length == 0)
            {
                result.Add(new ParsedLine(n + 1, label, null, [], rawLines[n].Trim()));
                continue;
            }
            // Мнемоника — первое слово, дальше операнды через запятую
            int sp = text.IndexOfAny([' ', '\t']);
            string mnemonic = (sp < 0 ? text : text[..sp]).ToUpperInvariant();
            string operandsText = sp < 0 ? "" : text[(sp + 1)..];
            var operands = SplitOperands(operandsText);
            result.Add(new ParsedLine(n + 1, label, mnemonic, operands, rawLines[n].Trim()));
        }
        return result;
    }
    /// <summary>Удалить комментарий, не трогая ; внутри "строки" и 'символа'.</summary>
    private static string StripComment(string line)
    {
        bool inString = false, inChar = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"' && !inChar) inString = !inString;
            else if (c == '\'' && !inString) inChar = !inChar;
            else if (c == ';' && !inString && !inChar) return line[..i];
        }
        return line;
    }
    /// <summary>Найти двоеточие метки, не путаясь в литералах.</summary>
    private static int FindLabelColon(string text)
    {
        bool inString = false, inChar = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"' && !inChar) inString = !inString;
            else if (c == '\'' && !inString) inChar = !inChar;
            else if (c == ':' && !inString && !inChar) return i;
            else if (c is ' ' or '\t' && !inString && !inChar) return -1; // метка — первое слово
        }
        return -1;
    }
    /// <summary>Разбить операнды по запятым, не разрывая строковые литералы.</summary>
    private static string[] SplitOperands(string text)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        bool inString = false, inChar = false;
        int brackets = 0;
        foreach (char c in text)
        {
            if (c == '"' && !inChar) inString = !inString;
            else if (c == '\'' && !inString) inChar = !inChar;
            else if (c == '[' && !inString && !inChar) brackets++;
            else if (c == ']' && !inString && !inChar) brackets--;
            if (c == ',' && !inString && !inChar && brackets == 0)
            {
                parts.Add(current.ToString().Trim());
                current.Clear();
            }
            else current.Append(c);
        }
        if (current.ToString().Trim().Length > 0)
            parts.Add(current.ToString().Trim());
        return parts.ToArray();
    }
    private static bool IsValidLabel(string label) =>
        label.Length > 0 && (char.IsLetter(label[0]) || label[0] == '_')
        && label.All(c => char.IsLetterOrDigit(c) || c == '_');
    private static bool IsDirective(ParsedLine line, string directive) =>
        line.Mnemonic?.Equals(directive, StringComparison.OrdinalIgnoreCase) == true;
    /// <summary>Размер строки в словах (для расчёта адресов меток).</summary>
    private static int SizeOf(ParsedLine line)
    {
        if (IsDirective(line, ".word"))
            return CountDataWords(line);
        var info = FindOp(line);
        return info.Words;
    }
    /// <summary>Сколько слов займёт директива .word (строка = по слову на символ).</summary>
    private static int CountDataWords(ParsedLine line)
    {
        int total = 0;
        foreach (var op in line.Operands)
        {
            if (IsStringLiteral(op, out var s))
                total += s.Length;
            else
                total += 1;
        }
        return total;
    }
    private static OpInfo FindOp(ParsedLine line) =>
        OpTable.FindByMnemonic(line.Mnemonic!)
        ?? throw new AsmException($"Неизвестная команда '{line.Mnemonic}'.", line.LineNumber);
    private static string[] RequireOperands(ParsedLine line, int count)
    {
        if (line.Operands.Length != count)
            throw new AsmException(
                $"Команда {line.Mnemonic} требует {count} операнд(а), указано {line.Operands.Length}.",
                line.LineNumber);
        return line.Operands;
    }
    /// <summary>Сгенерировать слова данных для .word (числа, символы, метки, строки).</summary>
    private static IEnumerable<ushort> EmitDataWords(ParsedLine line, SymbolTable symbols)
    {
        if (line.Operands.Length == 0)
            throw new AsmException("Директива .word требует хотя бы один операнд.", line.LineNumber);
        foreach (var op in line.Operands)
        {
            if (IsStringLiteral(op, out var s))
            {
                foreach (char c in s)
                    yield return c;   // каждый символ строки — отдельное слово
            }
            else
            {
                yield return ParseValue(op, symbols, line.LineNumber);
            }
        }
    }
    private static ushort[] EncodeInstruction(ParsedLine line, SymbolTable symbols)
    {
        var info = FindOp(line);
        var ops = line.Operands;
        int ln = line.LineNumber;
        switch (info.Operands)
        {
            case OperandKind.None:
                RequireOperands(line, 0);
                return InstructionCodec.Encode(info.Code);
            case OperandKind.Reg:                                   // INC Rd, NOT Rd, NEG Rd, POP Rd
                return InstructionCodec.Encode(info.Code, rd: ParseRegister(RequireOperands(line, 1)[0], ln));
            case OperandKind.RegSrc:                                // PUSH Rs
                return InstructionCodec.Encode(info.Code, rs: ParseRegister(RequireOperands(line, 1)[0], ln));
            case OperandKind.RegReg:                                // ADD Rd, Rs и т.п.
            {
                var o = RequireOperands(line, 2);
                return InstructionCodec.Encode(info.Code, rd: ParseRegister(o[0], ln), rs: ParseRegister(o[1], ln));
            }
            case OperandKind.RegImm:                                // MOVI Rd, imm/метка/выражение
            {
                var o = RequireOperands(line, 2);
                return InstructionCodec.Encode(info.Code, rd: ParseRegister(o[0], ln), imm: ParseValue(o[1], symbols, ln));
            }
            case OperandKind.RegAddr:                               // LDR Rd, [addr/метка]
            {
                var o = RequireOperands(line, 2);
                return InstructionCodec.Encode(info.Code, rd: ParseRegister(o[0], ln), imm: ParseAddress(o[1], symbols, ln));
            }
            case OperandKind.AddrReg:                               // STR Rs, [addr/метка]
            {
                var o = RequireOperands(line, 2);
                return InstructionCodec.Encode(info.Code, rs: ParseRegister(o[0], ln), imm: ParseAddress(o[1], symbols, ln));
            }
            case OperandKind.Addr:                                  // JMP/JZ/JNZ/JN/CALL addr
                return InstructionCodec.Encode(info.Code, imm: ParseValue(RequireOperands(line, 1)[0], symbols, ln));
            case OperandKind.RegIndReg:                             // LDRR Rd, [Rs]
            {
                var o = RequireOperands(line, 2);
                return InstructionCodec.Encode(info.Code, rd: ParseRegister(o[0], ln), rs: ParseIndirectRegister(o[1], ln));
            }
            case OperandKind.IndRegReg:                             // STRR [Rd], Rs
            {
                var o = RequireOperands(line, 2);
                return InstructionCodec.Encode(info.Code, rd: ParseIndirectRegister(o[0], ln), rs: ParseRegister(o[1], ln));
            }
            case OperandKind.RegPort:                               // IN Rd, port
            {
                var o = RequireOperands(line, 2);
                return InstructionCodec.Encode(info.Code, rd: ParseRegister(o[0], ln), port: ParsePort(o[1], symbols, ln));
            }
            case OperandKind.PortReg:                               // OUT port, Rs
            {
                var o = RequireOperands(line, 2);
                return InstructionCodec.Encode(info.Code, rs: ParseRegister(o[1], ln), port: ParsePort(o[0], symbols, ln));
            }
            default:
                throw new AsmException($"Неизвестный формат команды {info.Mnemonic}.", ln);
        }
    }
    /// <summary>Регистр: R0..R7 (регистронезависимо).</summary>
    private static int ParseRegister(string text, int line)
    {
        if (text.Length == 2 && (text[0] is 'R' or 'r') && char.IsDigit(text[1]))
        {
            int r = text[1] - '0';
            if (r is >= 0 and <= 7) return r;
        }
        throw new AsmException($"Ожидался регистр R0..R7, получено '{text}'.", line);
    }
    /// <summary>Косвенная адресация: [R0]..[R7].</summary>
    private static int ParseIndirectRegister(string text, int line)
    {
        if (text.StartsWith('[') && text.EndsWith(']'))
            return ParseRegister(text[1..^1].Trim(), line);
        throw new AsmException($"Ожидалась косвенная адресация вида [R0], получено '{text}'.", line);
    }
    /// <summary>Адрес в квадратных скобках: [100], [0x64], [метка], [метка+2].</summary>
    private static ushort ParseAddress(string text, SymbolTable symbols, int line)
    {
        if (text.StartsWith('[') && text.EndsWith(']'))
            return ParseValue(text[1..^1].Trim(), symbols, line);
        throw new AsmException($"Ожидался адрес в квадратных скобках, получено '{text}'.", line);
    }
    /// <summary>Порт ввода/вывода: 0..31 (число или .equ-константа).</summary>
    private static int ParsePort(string text, SymbolTable symbols, int line)
    {
        int port = symbols.Constants.TryGetValue(text, out ushort c) ? c : ParseNumber(text, line);
        if (port is < 0 or > 31)
            throw new AsmException($"Номер порта должен быть 0..31, получено {port}.", line);
        return port;
    }
    /// <summary>
    /// Значение: число, символьный литерал ('A'), метка, константа .equ
    /// или простое выражение вида «метка+2» / «метка-1».
    /// </summary>
    private static ushort ParseValue(string text, SymbolTable symbols, int line)
    {
        // Выражение: терм [+|- число]
        int plusAt = FindTopLevelSign(text);
        if (plusAt > 0)
        {
            string left = text[..plusAt].Trim();
            char sign = text[plusAt];
            string right = text[(plusAt + 1)..].Trim();
            int baseValue = symbols.TryGet(left, out ushort sv)
                ? sv
                : TryParseNumber(left, out int nv) ? nv
                : throw new AsmException($"Неизвестный символ '{left}' в выражении '{text}'.", line);
            int delta = TryParseNumber(right, out int dv)
                ? dv
                : throw new AsmException($"После '{sign}' ожидалось число, получено '{right}'.", line);
            return unchecked((ushort)(sign == '+' ? baseValue + delta : baseValue - delta));
        }
        // Символьный литерал 'A'
        if (IsCharLiteral(text, out char ch))
            return ch;
        // Метка или константа
        if (symbols.TryGet(text, out ushort value))
            return value;
        // Число
        if (TryParseNumber(text, out int num))
            return unchecked((ushort)num);
        throw new AsmException($"Неизвестное значение или метка '{text}'.", line);
    }
    /// <summary>Найти + или - верхнего уровня (не первый символ, не в литерале).</summary>
    private static int FindTopLevelSign(string text)
    {
        for (int i = 1; i < text.Length; i++)
            if (text[i] is '+' or '-' && text[i - 1] != 'x' && text[i - 1] != 'X')
                return i;
        return -1;
    }
    /// <summary>Символьный литерал: 'A', '\n', '\r', '\t', '\0', '\\', '\''.</summary>
    private static bool IsCharLiteral(string text, out char value)
    {
        value = '\0';
        if (text.Length < 3 || text[0] != '\'' || text[^1] != '\'') return false;
        var body = text[1..^1];
        if (body.Length == 1) { value = body[0]; return true; }
        if (body.Length == 2 && body[0] == '\\')
        {
            value = body[1] switch
            {
                'n' => '\n', 'r' => '\r', 't' => '\t', '0' => '\0',
                '\\' => '\\', '\'' => '\'', '"' => '"',
                _ => '\0'
            };
            return value != '\0' || body[1] == '0';
        }
        return false;
    }
    /// <summary>Строковый литерал: "текст" с \n \r \t \0 \\ \".</summary>
    private static bool IsStringLiteral(string text, out string value)
    {
        value = "";
        if (text.Length < 2 || text[0] != '"' || text[^1] != '"') return false;
        var body = text[1..^1];
        var sb = new StringBuilder();
        for (int i = 0; i < body.Length; i++)
        {
            if (body[i] == '\\' && i + 1 < body.Length)
            {
                sb.Append(body[i + 1] switch
                {
                    'n' => '\n', 'r' => '\r', 't' => '\t', '0' => '\0',
                    '\\' => '\\', '"' => '"', '\'' => '\'',
                    _ => body[i + 1]
                });
                i++;
            }
            else sb.Append(body[i]);
        }
        value = sb.ToString();
        return true;
    }
    /// <summary>Число: десятичное, 0x… (шестнадцатеричное), 0b… (двоичное), 0o…, отрицательное.</summary>
    private static int ParseNumber(string text, int line) =>
        TryParseNumber(text, out int value)
            ? value
            : throw new AsmException($"Ожидалось число, получено '{text}'.", line);
    private static bool TryParseNumber(string text, out int value)
    {
        value = 0;
        if (text.Length == 0) return false;
        try
        {
            bool negative = text.StartsWith('-');
            var body = negative ? text[1..] : text;
            int v = body switch
            {
                _ when body.StartsWith("0x", StringComparison.OrdinalIgnoreCase) => Convert.ToInt32(body[2..], 16),
                _ when body.StartsWith("0b", StringComparison.OrdinalIgnoreCase) => Convert.ToInt32(body[2..], 2),
                _ when body.StartsWith("0o", StringComparison.OrdinalIgnoreCase) => Convert.ToInt32(body[2..], 8),
                _ when body.All(char.IsDigit) => int.Parse(body),
                _ => throw new FormatException()
            };
            value = negative ? -v : v;
            return true;
        }
        catch (Exception) { return false; }
    }
}
