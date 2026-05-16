namespace PicoKeyRepeaterControl.Util;

internal static class HidKeycodes
{
    public sealed record Entry(byte Code, string Name);

    public static readonly IReadOnlyList<Entry> All = BuildAll();

    private static readonly Dictionary<byte, string> _byCode = All.ToDictionary(e => e.Code, e => e.Name);

    public static string NameOf(byte code)
        => _byCode.TryGetValue(code, out var n) ? n : $"0x{code:X2}";

    private static List<Entry> BuildAll()
    {
        var list = new List<Entry>();

        // Letters a-z : 0x04..0x1D
        for (byte c = 0x04; c <= 0x1D; c++)
            list.Add(new Entry(c, ((char)('a' + (c - 0x04))).ToString()));

        // Top-row digits 1-9,0 : 0x1E..0x27
        for (byte c = 0x1E; c <= 0x26; c++)
            list.Add(new Entry(c, ((char)('1' + (c - 0x1E))).ToString()));
        list.Add(new Entry(0x27, "0"));

        list.Add(new Entry(0x28, "Enter"));
        list.Add(new Entry(0x29, "Escape"));
        list.Add(new Entry(0x2A, "Backspace"));
        list.Add(new Entry(0x2B, "Tab"));
        list.Add(new Entry(0x2C, "Space"));

        // F1..F12 : 0x3A..0x45
        for (byte c = 0x3A; c <= 0x45; c++)
            list.Add(new Entry(c, $"F{c - 0x3A + 1}"));

        list.Add(new Entry(0x49, "Insert"));
        list.Add(new Entry(0x4A, "Home"));
        list.Add(new Entry(0x4B, "PageUp"));
        list.Add(new Entry(0x4C, "Delete"));
        list.Add(new Entry(0x4D, "End"));
        list.Add(new Entry(0x4E, "PageDown"));
        list.Add(new Entry(0x4F, "Right"));
        list.Add(new Entry(0x50, "Left"));
        list.Add(new Entry(0x51, "Down"));
        list.Add(new Entry(0x52, "Up"));

        // F13..F24 : 0x68..0x73
        for (byte c = 0x68; c <= 0x73; c++)
            list.Add(new Entry(c, $"F{c - 0x68 + 13}"));

        return list;
    }
}
