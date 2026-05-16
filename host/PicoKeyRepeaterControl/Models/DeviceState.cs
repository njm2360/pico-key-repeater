using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Buffers.Binary;

namespace PicoKeyRepeaterControl.Models;

internal sealed class DeviceState : INotifyPropertyChanged
{
    private bool _enabled;
    private byte _keycode;
    private ushort _intervalMs;
    private ushort _pressMs;
    private byte _fwMajor;
    private byte _fwMinor;
    private bool _configDirty;
    private ushort _watchdogMs;
    private ushort _watchdogRemainMs;

    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public byte Keycode { get => _keycode; set => Set(ref _keycode, value); }
    public ushort IntervalMs { get => _intervalMs; set => Set(ref _intervalMs, value); }
    public ushort PressMs { get => _pressMs; set => Set(ref _pressMs, value); }
    public byte FwMajor { get => _fwMajor; set => Set(ref _fwMajor, value); }
    public byte FwMinor { get => _fwMinor; set => Set(ref _fwMinor, value); }
    public bool ConfigDirty { get => _configDirty; set => Set(ref _configDirty, value); }
    public ushort WatchdogMs { get => _watchdogMs; set => Set(ref _watchdogMs, value); }
    public ushort WatchdogRemainMs { get => _watchdogRemainMs; set => Set(ref _watchdogRemainMs, value); }

    public string FirmwareVersion => $"{FwMajor}.{FwMinor}";

    public event PropertyChangedEventHandler? PropertyChanged;

    public void UpdateFromPayload(ReadOnlySpan<byte> p)
    {
        // status_payload_t (LE):
        //  0: enabled u8
        //  1: keycode u8
        //  2-3: interval_ms u16
        //  4-5: press_ms u16
        //  6: fw_major u8
        //  7: fw_minor u8
        //  8: config_dirty u8
        //  9-10: watchdog_ms u16
        // 11-12: watchdog_remain_ms u16
        // 13-15: reserved
        if (p.Length < 13)
            throw new InvalidDataException($"status payload too short: {p.Length}");

        Enabled = p[0] != 0;
        Keycode = p[1];
        IntervalMs = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(2, 2));
        PressMs = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(4, 2));
        FwMajor = p[6];
        FwMinor = p[7];
        ConfigDirty = p[8] != 0;
        WatchdogMs = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(9, 2));
        WatchdogRemainMs = BinaryPrimitives.ReadUInt16LittleEndian(p.Slice(11, 2));
        OnPropertyChanged(nameof(FirmwareVersion));
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        OnPropertyChanged(name);
    }

    private void OnPropertyChanged(string? name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
