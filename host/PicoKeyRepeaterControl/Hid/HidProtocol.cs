namespace PicoKeyRepeaterControl.Hid;

internal static class HidProtocol
{
    public const int VendorId = 0xCAFE;
    public const int ProductId = 0x4001;

    public const int GenericUsagePage = 0xFF00;
    public const int GenericUsage = 0x01;

    public const int FrameSize = 64;
    public const int FrameHeaderSize = 4;
    public const int PayloadSize = FrameSize - FrameHeaderSize;
    public const int LabelMaxLen = 32;

    public const byte CMD_GET_STATUS = 0x01;
    public const byte CMD_GET_DEVINFO = 0x02;
    public const byte CMD_SET_KEY = 0x10;
    public const byte CMD_SET_INTERVAL = 0x11;
    public const byte CMD_SET_PRESS = 0x12;
    public const byte CMD_SET_ENABLED = 0x13;
    public const byte CMD_SET_LABEL = 0x14;
    public const byte CMD_SET_WATCHDOG = 0x15;
    public const byte CMD_SAVE_CONFIG = 0x20;
    public const byte CMD_LOAD_DEFAULTS = 0x21;
    public const byte CMD_IDENTIFY = 0x30;
    public const byte CMD_RESET = 0x31;
    public const byte CMD_HEARTBEAT = 0x40;

    public const byte STATUS_OK = 0x00;
    public const byte STATUS_ERR_UNKNOWN = 0x01;
    public const byte STATUS_ERR_BAD_PARAM = 0x02;
    public const byte STATUS_ERR_BUSY = 0x03;

    public const ushort IntervalMinMs = 10;
    public const ushort IntervalMaxMs = 10000;
    public const ushort PressMinMs = 1;
    public const ushort WatchdogMaxMs = 60000;
    public const byte IdentifyMaxSec = 10;

    public static string StatusString(byte status) => status switch
    {
        STATUS_OK => "OK",
        STATUS_ERR_UNKNOWN => "不明なコマンド",
        STATUS_ERR_BAD_PARAM => "パラメータ不正",
        STATUS_ERR_BUSY => "デバイスがビジー",
        _ => $"不明なステータス (0x{status:X2})",
    };

    public static string CommandName(byte cmd) => cmd switch
    {
        CMD_GET_STATUS => "GET_STATUS",
        CMD_GET_DEVINFO => "GET_DEVINFO",
        CMD_SET_KEY => "SET_KEY",
        CMD_SET_INTERVAL => "SET_INTERVAL",
        CMD_SET_PRESS => "SET_PRESS",
        CMD_SET_ENABLED => "SET_ENABLED",
        CMD_SET_LABEL => "SET_LABEL",
        CMD_SET_WATCHDOG => "SET_WATCHDOG",
        CMD_SAVE_CONFIG => "SAVE_CONFIG",
        CMD_LOAD_DEFAULTS => "LOAD_DEFAULTS",
        CMD_IDENTIFY => "IDENTIFY",
        CMD_RESET => "RESET",
        CMD_HEARTBEAT => "HEARTBEAT",
        _ => $"CMD_0x{cmd:X2}",
    };
}

internal sealed class HidCommandException : Exception
{
    public byte Status { get; }
    public byte Command { get; }
    public HidCommandException(byte cmd, byte status)
        : base($"{HidProtocol.CommandName(cmd)} failed: {HidProtocol.StatusString(status)}")
    {
        Command = cmd;
        Status = status;
    }
}
