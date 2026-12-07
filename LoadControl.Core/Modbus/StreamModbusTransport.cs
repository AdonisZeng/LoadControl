namespace LoadControl.Core.Modbus;

/// <summary>
/// 基于字节流的 Modbus RTU 传输基类，负责请求应答与帧边界解析。
/// </summary>
public abstract class StreamModbusTransport : IModbusTransport
{
    /// <summary>
    /// 当前底层字节流，未建立链路时为 <c>null</c>。
    /// </summary>
    protected Stream? Stream { get; set; }

    /// <inheritdoc />
    public abstract string DisplayName { get; }

    /// <inheritdoc />
    public bool IsOpen => Stream is not null;

    /// <inheritdoc />
    public abstract void Open();

    /// <inheritdoc />
    public abstract void Close();

    /// <inheritdoc />
    public void Dispose()
    {
        Close();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    public byte[] Exchange(byte[] request, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(request);

        Stream stream = Stream ?? throw new ModbusException("传输链路尚未打开。");

        try
        {
            // 重试或上一帧超时后，接收侧可能残留不完整的旧帧；先丢弃再发送，
            // 否则本次应答会读到旧字节前缀并造成帧错位。
            DiscardInput();
            stream.Write(request, 0, request.Length);
            stream.Flush();
            return ReadFrame(stream, timeout);
        }
        catch (TimeoutException ex)
        {
            throw new ModbusTimeoutException("等待从站应答超时。", ex);
        }
        catch (IOException ex)
        {
            throw new ModbusException("链路读写失败，请检查设备供电与接线。", ex);
        }
        catch (ObjectDisposedException ex)
        {
            throw new ModbusException("链路已关闭。", ex);
        }
    }

    /// <summary>
    /// 清空接收侧残留数据。默认实现不做处理；串口等字节流介质应覆盖本方法。
    /// </summary>
    protected virtual void DiscardInput()
    {
    }

    /// <summary>
    /// 按 Modbus RTU 的帧结构读取一帧应答：先取地址与功能码，再据功能码推断剩余长度。
    /// </summary>
    /// <param name="stream">数据源。</param>
    /// <param name="timeout">整体等待时限。</param>
    /// <returns>完整的应答帧。</returns>
    protected static byte[] ReadFrame(Stream stream, TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        List<byte> frame = new(16);

        frame.AddRange(ReadExact(stream, 2, deadline));
        byte functionCode = frame[1];

        if ((functionCode & 0x80) != 0)
        {
            // 异常应答固定为：地址 + 功能码 + 异常码 + CRC
            frame.AddRange(ReadExact(stream, 3, deadline));
            return frame.ToArray();
        }

        if (functionCode == 0x03)
        {
            // 读寄存器应答：字节数 + 寄存器数据 + CRC
            frame.AddRange(ReadExact(stream, 1, deadline));
            int byteCount = frame[2];
            frame.AddRange(ReadExact(stream, byteCount + 2, deadline));
            return frame.ToArray();
        }

        // 写单寄存器为定长回显：地址2 + 数据2 + CRC2
        frame.AddRange(ReadExact(stream, 6, deadline));
        return frame.ToArray();
    }

    /// <summary>
    /// 精确读取指定字节数，超出时限则判定为通信超时。
    /// </summary>
    private static byte[] ReadExact(Stream stream, int count, DateTime deadline)
    {
        byte[] buffer = new byte[count];
        int read = 0;

        while (read < count)
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new ModbusTimeoutException($"等待应答超时（已收到 {read}/{count} 字节）。");
            }

            int n = stream.Read(buffer, read, count - read);
            if (n <= 0)
            {
                throw new IOException("链路返回 0 字节，通常表示设备已断电或线缆松动。");
            }

            read += n;
        }

        return buffer;
    }
}
