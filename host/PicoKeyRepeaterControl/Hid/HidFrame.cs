using System.Buffers.Binary;
using System.Text;

namespace PicoKeyRepeaterControl.Hid;

internal static class HidFrame
{
    public static byte[] Build(byte cmd, byte seq, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > HidProtocol.PayloadSize)
            throw new ArgumentException($"payload too long: {payload.Length}", nameof(payload));

        var buf = new byte[HidProtocol.FrameSize + 1];
        buf[0] = 0x00; // Report ID
        buf[1] = cmd;
        buf[2] = seq;
        buf[3] = 0;    // status (0 on OUT)
        buf[4] = (byte)payload.Length;
        payload.CopyTo(buf.AsSpan(5));
        return buf;
    }

    public static byte[] BuildEmpty(byte cmd, byte seq) => Build(cmd, seq, ReadOnlySpan<byte>.Empty);

    public static byte[] BuildByte(byte cmd, byte seq, byte value)
    {
        Span<byte> p = stackalloc byte[1];
        p[0] = value;
        return Build(cmd, seq, p);
    }

    public static byte[] BuildUInt16(byte cmd, byte seq, ushort value)
    {
        Span<byte> p = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(p, value);
        return Build(cmd, seq, p);
    }

    public static byte[] BuildLabel(byte cmd, byte seq, string label)
    {
        var bytes = Encoding.UTF8.GetBytes(label ?? string.Empty);
        Span<byte> p = stackalloc byte[HidProtocol.LabelMaxLen];
        int copy = Math.Min(bytes.Length, HidProtocol.LabelMaxLen - 1);
        bytes.AsSpan(0, copy).CopyTo(p);
        p[copy] = 0;
        return Build(cmd, seq, p);
    }

    public sealed class Response
    {
        public byte Cmd { get; init; }
        public byte Seq { get; init; }
        public byte Status { get; init; }
        public byte Len { get; init; }
        public byte[] Payload { get; init; } = Array.Empty<byte>();
    }

    public static Response Parse(ReadOnlySpan<byte> readBuf)
    {
        // readBuf is 65 bytes: [0]=ReportID, [1..]=frame
        if (readBuf.Length < 1 + HidProtocol.FrameHeaderSize)
            throw new InvalidDataException($"response too short: {readBuf.Length}");
        var frame = readBuf[1..];
        byte cmd = frame[0];
        byte seq = frame[1];
        byte status = frame[2];
        byte len = frame[3];
        int payloadLen = Math.Min((int)len, HidProtocol.PayloadSize);
        return new Response
        {
            Cmd = cmd,
            Seq = seq,
            Status = status,
            Len = len,
            Payload = frame.Slice(4, payloadLen).ToArray(),
        };
    }
}
