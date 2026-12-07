using System.Text;

namespace LoadControl.Core.Modbus;

/// <summary>
/// 报文在链路上的方向，错误事件用于记录未形成合法应答帧的失败尝试。
/// </summary>
public enum ModbusTraceDirection
{
    /// <summary>上位机发出的请求帧。</summary>
    Send,

    /// <summary>从站返回的应答帧。</summary>
    Receive,

    /// <summary>一次尝试在获得合法应答前失败（超时、CRC 错误等）。</summary>
    Error,
}

/// <summary>
/// 一条 Modbus 通讯追踪记录，供界面还原总线上的收发过程。
/// </summary>
/// <param name="Direction">报文方向或错误事件。</param>
/// <param name="Timestamp">记录产生时刻（本地时间）。</param>
/// <param name="FrameHex">完整帧的十六进制文本；错误事件为空串。</param>
/// <param name="Description">功能码、寄存器与数值的可读解释。</param>
public readonly record struct ModbusTraceEntry(
    ModbusTraceDirection Direction,
    DateTime Timestamp,
    string FrameHex,
    string Description)
{
    /// <summary>
    /// 创建一条追踪记录，并把帧格式化为空格分隔的大写十六进制。
    /// </summary>
    /// <param name="direction">报文方向或错误事件。</param>
    /// <param name="frame">完整帧；错误事件传空数组。</param>
    /// <param name="description">可读解释。</param>
    /// <returns>追踪记录。</returns>
    public static ModbusTraceEntry Create(
        ModbusTraceDirection direction,
        ReadOnlySpan<byte> frame,
        string description)
    {
        return new ModbusTraceEntry(direction, DateTime.Now, FrameToHex(frame), description);
    }

    /// <summary>
    /// 把帧格式化为空格分隔的大写十六进制，便于与说明书示例逐字节比对。
    /// </summary>
    /// <param name="frame">待格式化的字节序列。</param>
    /// <returns>形如 "01 03 00 00 00 01 84 0A" 的文本。</returns>
    public static string FrameToHex(ReadOnlySpan<byte> frame)
    {
        if (frame.IsEmpty)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(frame.Length * 3 - 1);
        for (int i = 0; i < frame.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(' ');
            }

            builder.Append(frame[i].ToString("X2"));
        }

        return builder.ToString();
    }
}
