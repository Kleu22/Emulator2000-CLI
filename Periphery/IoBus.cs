// ============================================================================
//  IoBus.cs — шина ввода/вывода и интерфейс периферийного устройства
//  Модуль 1: Архитектура процессора (точка сопряжения CPU и периферии)
// ----------------------------------------------------------------------------
//  Команды IN/OUT обращаются к портам 0..31. Каждый порт может иметь
//  подключённое устройство (терминал, лента и т.д.). Шина лишь маршрутизирует
//  обращения — так ядро процессора не зависит от конкретной периферии.
// ============================================================================

namespace EmulatorCPU.Architecture;

/// <summary>
/// Периферийное устройство, подключаемое к порту ввода/вывода.
/// Реализуется модулем периферии (терминал, лента, принтер...).
/// </summary>
public interface IIoDevice
{
    /// <summary>Название устройства (для отладки и списка устройств).</summary>
    string Name { get; }

    /// <summary>Номер порта, к которому подключено устройство.</summary>
    int Port { get; }

    /// <summary>
    /// Чтение значения из устройства (команда IN).
    /// Возвращает false, если данных нет — тогда процессор выставит Z=1 и запишет 0.
    /// </summary>
    bool TryRead(out ushort value);

    /// <summary>Запись значения в устройство (команда OUT).</summary>
    void Write(ushort value);

    /// <summary>Сброс устройства в начальное состояние.</summary>
    void Reset();
}

/// <summary>Шина ввода/вывода: таблица портов 0..31.</summary>
public sealed class IoBus
{
    public const int PortCount = 32;

    private readonly IIoDevice?[] _devices = new IIoDevice?[PortCount];

    /// <summary>Подключить устройство к его порту.</summary>
    public void Attach(IIoDevice device)
    {
        if (device.Port is < 0 or >= PortCount)
            throw new ArgumentOutOfRangeException(nameof(device), $"Порт должен быть 0..{PortCount - 1}.");
        _devices[device.Port] = device;
    }

    /// <summary>Отключить устройство от порта.</summary>
    public void Detach(int port) => _devices[port] = null;

    /// <summary>Устройство на порту (или null, если порт свободен).</summary>
    public IIoDevice? this[int port] => port is >= 0 and < PortCount ? _devices[port] : null;

    /// <summary>Список подключённых устройств.</summary>
    public IEnumerable<IIoDevice> AttachedDevices =>
        _devices.Where(d => d is not null).Cast<IIoDevice>();

    /// <summary>Чтение из порта. Свободный порт: данных нет (Z=1, значение 0).</summary>
    public bool TryRead(int port, out ushort value)
    {
        value = 0;
        return this[port]?.TryRead(out value) ?? false;
    }

    /// <summary>Запись в порт. Запись в свободный порт игнорируется.</summary>
    public void Write(int port, ushort value) => this[port]?.Write(value);

    /// <summary>Сброс всех подключённых устройств.</summary>
    public void ResetAll()
    {
        foreach (var d in AttachedDevices)
            d.Reset();
    }
}
