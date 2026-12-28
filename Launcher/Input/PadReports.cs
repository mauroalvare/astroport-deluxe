namespace Astroport.Input;

/// <summary>What the launcher understands of a controller.</summary>
[Flags]
public enum PadKeys { None = 0, Up = 1, Down = 2, Left = 4, Right = 8, Accept = 16, Back = 32, Restore = 64, Previous = 128, Next = 256, Start = 512 }

/// <summary>Reads the reports of the controllers that Windows does not translate: DualSense, DualShock 4 and Switch Pro.</summary>
internal static class PadReports
{
    /// <summary>Null when the report is not one of buttons.</summary>
    public static PadKeys? Read(ushort vendor, ushort product, ReadOnlySpan<byte> r)
    {
        if (r.Length < 10) return null;
        if (vendor == 0x054C)
        {
            var five = product is 0x0CE6 or 0x0DF2;
            // By cable the DualSense sends 64 bytes; by Bluetooth, 10 (the same as a DualShock 4) or the long 0x31.
            if (five && r[0] == 0x31) return Sony(r[2], r[3], r[9], r[10]);
            if (five && r[0] == 0x01 && r.Length >= 64) return Sony(r[1], r[2], r[8], r[9]);
            if (!five && r[0] == 0x11 && r.Length >= 12) return Sony(r[3], r[4], r[7], r[8]);
            return r[0] == 0x01 ? Sony(r[1], r[2], r[5], r[6]) : null;
        }
        if (vendor != 0x057E) return null;
        if (r[0] == 0x3F)
        {
            var keys = Hat(r[3] & 0x0F);
            // The button on the right accepts and the one below goes back, as on the console.
            if ((r[1] & 0x02) != 0) keys |= PadKeys.Accept;
            if ((r[1] & 0x01) != 0) keys |= PadKeys.Back;
            if ((r[1] & 0x04) != 0) keys |= PadKeys.Restore;
            if ((r[1] & 0x10) != 0) keys |= PadKeys.Previous;
            if ((r[1] & 0x20) != 0) keys |= PadKeys.Next;
            if ((r[2] & 0x02) != 0) keys |= PadKeys.Start;
            return keys;
        }
        if (r[0] == 0x30 && r.Length >= 12)
        {
            var keys = PadKeys.None;
            if ((r[3] & 0x08) != 0) keys |= PadKeys.Accept;
            if ((r[3] & 0x04) != 0) keys |= PadKeys.Back;
            if ((r[3] & 0x01) != 0) keys |= PadKeys.Restore;
            if ((r[3] & 0x40) != 0) keys |= PadKeys.Next;
            if ((r[4] & 0x02) != 0) keys |= PadKeys.Start;
            if ((r[5] & 0x01) != 0) keys |= PadKeys.Down;
            if ((r[5] & 0x02) != 0) keys |= PadKeys.Up;
            if ((r[5] & 0x04) != 0) keys |= PadKeys.Right;
            if ((r[5] & 0x08) != 0) keys |= PadKeys.Left;
            if ((r[5] & 0x40) != 0) keys |= PadKeys.Previous;
            var x = r[6] | (r[7] & 0x0F) << 8;
            var y = r[7] >> 4 | r[8] << 4;
            return keys | Stick((x - 2048) / 1500.0, (2048 - y) / 1500.0);
        }
        return null;
    }

    private static PadKeys Sony(byte x, byte y, byte face, byte shoulders)
    {
        var keys = Hat(face & 0x0F) | Stick((x - 128) / 127.0, (y - 128) / 127.0);
        if ((face & 0x20) != 0) keys |= PadKeys.Accept;
        if ((face & 0x40) != 0) keys |= PadKeys.Back;
        if ((face & 0x10) != 0) keys |= PadKeys.Restore;
        if ((shoulders & 0x01) != 0) keys |= PadKeys.Previous;
        if ((shoulders & 0x02) != 0) keys |= PadKeys.Next;
        if ((shoulders & 0x20) != 0) keys |= PadKeys.Start;
        return keys;
    }

    /// <summary>0 is up and it turns clockwise; from 8 on it is loose.</summary>
    internal static PadKeys Hat(int hat) => hat switch
    {
        0 => PadKeys.Up, 1 => PadKeys.Up | PadKeys.Right, 2 => PadKeys.Right, 3 => PadKeys.Down | PadKeys.Right, 4 => PadKeys.Down,
        5 => PadKeys.Down | PadKeys.Left, 6 => PadKeys.Left, 7 => PadKeys.Up | PadKeys.Left, _ => PadKeys.None,
    };

    /// <summary>One direction only, and well past the middle: a worn stick must not walk by itself.</summary>
    internal static PadKeys Stick(double x, double y)
    {
        if (Math.Max(Math.Abs(x), Math.Abs(y)) < 0.55) return PadKeys.None;
        return Math.Abs(x) > Math.Abs(y) ? x > 0 ? PadKeys.Right : PadKeys.Left : y > 0 ? PadKeys.Down : PadKeys.Up;
    }

    /// <summary>The buttons of XInput.</summary>
    internal static PadKeys Xbox(ushort b, short x, short y)
    {
        var keys = Stick(x / 32767.0, -y / 32767.0);
        ReadOnlySpan<(int Bit, PadKeys Key)> map =
        [
            (0x0001, PadKeys.Up), (0x0002, PadKeys.Down), (0x0004, PadKeys.Left), (0x0008, PadKeys.Right), (0x0010, PadKeys.Start),
            (0x0100, PadKeys.Previous), (0x0200, PadKeys.Next), (0x1000, PadKeys.Accept), (0x2000, PadKeys.Back), (0x4000, PadKeys.Restore),
        ];
        foreach (var (bit, key) in map) if ((b & bit) != 0) keys |= key;
        return keys;
    }
}
