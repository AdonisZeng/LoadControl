namespace LoadControl.Core.Modbus;

/// <summary>
/// Modbus RTU 帧尾 CRC16 校验（多项式 0xA001，校验码低字节在前）。
/// </summary>
public static class Crc16
{
    /// <summary>
    /// 计算数据的 CRC16 校验码。
    /// </summary>
    /// <param name="data">不含校验码的帧内容。</param>
    /// <returns>16 位校验码。</returns>
    public static ushort Compute(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        foreach (byte b in data)
        {
            crc = (ushort)(crc ^ b);
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
            }
        }
        return crc;
    }

    /// <summary>
    /// 为不含校验码的帧追加 CRC，字节顺序为低字节在前（Modbus RTU 线路顺序）。
    /// </summary>
    /// <param name="frameWithoutCrc">待校验的帧内容。</param>
    /// <returns>带 CRC 的完整帧。</returns>
    public static byte[] AppendCrc(byte[] frameWithoutCrc)
    {
        ArgumentNullException.ThrowIfNull(frameWithoutCrc);

        ushort crc = Compute(frameWithoutCrc);
        byte[] frame = new byte[frameWithoutCrc.Length + 2];
        frameWithoutCrc.CopyTo(frame, 0);
        frame[^2] = (byte)(crc & 0xFF);
        frame[^1] = (byte)(crc >> 8);
        return frame;
    }

    /// <summary>
    /// 校验一帧数据的 CRC 是否正确。
    /// </summary>
    /// <param name="frameWithCrc">包含帧尾 CRC 的完整帧。</param>
    /// <returns>CRC 正确时返回 <c>true</c>。</returns>
    public static bool Verify(ReadOnlySpan<byte> frameWithCrc)
    {
        if (frameWithCrc.Length < 4)
        {
            return false;
        }

        ushort expected = Compute(frameWithCrc[..^2]);
        ushort actual = (ushort)(frameWithCrc[^2] | (frameWithCrc[^1] << 8));
        return expected == actual;
    }
}
