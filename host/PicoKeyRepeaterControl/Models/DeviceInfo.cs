using System.Text;

namespace PicoKeyRepeaterControl.Models;

internal sealed class DeviceInfo
{
    public byte[] UniqueId { get; init; } = Array.Empty<byte>();
    public string SerialHex { get; init; } = "";
    public string Label { get; set; } = "";
    public byte FwMajor { get; init; }
    public byte FwMinor { get; init; }

    public string FirmwareVersion => $"{FwMajor}.{FwMinor}";

    public static DeviceInfo Parse(ReadOnlySpan<byte> p)
    {
        // devinfo_payload_t (LE):
        //  0..7  : unique_id[8]
        //  8..24 : serial_hex[17]  (NUL terminated)
        // 25..56 : label[32]       (NUL terminated)
        // 57     : fw_major
        // 58     : fw_minor
        // 59     : reserved[1]
        if (p.Length < 59)
            throw new InvalidDataException($"devinfo payload too short: {p.Length}");

        var info = new DeviceInfo
        {
            UniqueId = p[..8].ToArray(),
            SerialHex = ReadCString(p.Slice(8, 17)),
            Label = ReadCString(p.Slice(25, 32)),
            FwMajor = p[57],
            FwMinor = p[58],
        };
        return info;
    }

    private static string ReadCString(ReadOnlySpan<byte> span)
    {
        int n = span.IndexOf((byte)0);
        if (n < 0) n = span.Length;
        return Encoding.UTF8.GetString(span[..n]);
    }
}
