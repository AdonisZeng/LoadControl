namespace LoadControl.Core.Modbus;

/// <summary>
/// Modbus RTU 主站协议实现，仅覆盖说明书要求的 03（读）与 06（写单寄存器）功能码。
/// </summary>
public sealed class ModbusRtuClient
{
    private readonly IModbusTransport _transport;

    /// <summary>
    /// 创建 Modbus RTU 主站。
    /// </summary>
    /// <param name="transport">底层传输链路。</param>
    public ModbusRtuClient(IModbusTransport transport)
    {
        ArgumentNullException.ThrowIfNull(transport);
        _transport = transport;
    }

    /// <summary>
    /// 从站地址，对应设备参数 P03（取值 0~128，0 为广播地址不可用于读写）。
    /// </summary>
    public byte SlaveAddress { get; set; } = 1;

    /// <summary>
    /// 单次应答的最长等待时间。
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// 失败后的重试次数。
    /// </summary>
    public int RetryCount { get; set; } = 2;

    /// <summary>
    /// 逐帧上报收发过程，供界面显示通讯状况。
    /// </summary>
    /// <remarks>
    /// 事件在发起通讯的线程上同步触发（通常是线程池线程），订阅方需自行编组到界面线程；
    /// 不在这里做异步投递，是为了让记录顺序与总线时序严格一致。
    /// </remarks>
    public event Action<ModbusTraceEntry>? Traced;

    /// <summary>
    /// 读取连续寄存器（功能码 03）。
    /// </summary>
    /// <param name="startAddress">起始寄存器地址。</param>
    /// <param name="count">读取数量。</param>
    /// <returns>按寄存器顺序返回的数值。</returns>
    public ushort[] ReadHoldingRegisters(ushort startAddress, ushort count)
    {
        if (count == 0 || count > 125)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "一次最多读取 125 个寄存器。");
        }

        byte[] request = BuildRequest(0x03, startAddress, count);
        byte[] response = ExchangeWithRetry(request, $"读保持寄存器：起始 #{startAddress}，数量 {count}");

        if (response[1] != 0x03)
        {
            throw new ModbusFrameException($"应答功能码不符（期望 0x03，实际 0x{response[1]:X2}）。");
        }

        int byteCount = response[2];
        if (byteCount != count * 2)
        {
            throw new ModbusFrameException($"应答字节数不符（期望 {count * 2}，实际 {byteCount}）。");
        }

        // 地址+功能码+字节数+数据+CRC，长度不足时继续索引会抛越界而不是可读的帧错误
        if (response.Length < byteCount + 5)
        {
            throw new ModbusFrameException(
                $"应答帧长度不足（期望至少 {byteCount + 5} 字节，实际 {response.Length} 字节）。");
        }

        ushort[] values = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = (ushort)((response[3 + i * 2] << 8) | response[4 + i * 2]);
        }

        return values;
    }

    /// <summary>
    /// 写入单个寄存器（功能码 06）。
    /// </summary>
    /// <param name="address">寄存器地址。</param>
    /// <param name="value">写入数值。</param>
    public void WriteSingleRegister(ushort address, ushort value)
    {
        byte[] request = BuildRequest(0x06, address, value);
        byte[] response = ExchangeWithRetry(request, $"写单寄存器：#{address} = {value}");

        if (response[1] != 0x06)
        {
            throw new ModbusFrameException($"应答功能码不符（期望 0x06，实际 0x{response[1]:X2}）。");
        }

        if (response.Length < 8)
        {
            throw new ModbusFrameException($"写应答帧长度不足（{response.Length} 字节）。");
        }

        // 写寄存器的应答为请求回显，值不一致说明总线上的设备并非预期的从站
        ushort echoedAddress = (ushort)((response[2] << 8) | response[3]);
        ushort echoedValue = (ushort)((response[4] << 8) | response[5]);
        if (echoedAddress != address || echoedValue != value)
        {
            throw new ModbusFrameException(
                $"写寄存器回显不一致（期望 {address}={value}，实际 {echoedAddress}={echoedValue}）。");
        }
    }

    /// <summary>
    /// 组装请求帧并追加 CRC。
    /// </summary>
    private byte[] BuildRequest(byte functionCode, ushort address, ushort value)
    {
        byte[] body = new byte[6];
        body[0] = SlaveAddress;
        body[1] = functionCode;
        body[2] = (byte)(address >> 8);
        body[3] = (byte)(address & 0xFF);
        body[4] = (byte)(value >> 8);
        body[5] = (byte)(value & 0xFF);

        return Crc16.AppendCrc(body);
    }

    /// <summary>
    /// 发送请求并按重试策略等待应答，同时校验应答帧的合法性与 CRC。
    /// </summary>
    /// <param name="request">完整的请求帧（含 CRC）。</param>
    /// <param name="requestDescription">请求的可读解释，写入追踪记录。</param>
    private byte[] ExchangeWithRetry(byte[] request, string requestDescription)
    {
        ModbusException? lastError = null;

        for (int attempt = 0; attempt <= RetryCount; attempt++)
        {
            string description = attempt == 0
                ? requestDescription
                : requestDescription + $"（第 {attempt + 1} 次尝试）";
            Traced?.Invoke(ModbusTraceEntry.Create(ModbusTraceDirection.Send, request, description));

            try
            {
                byte[] response = _transport.Exchange(request, Timeout);
                Traced?.Invoke(ModbusTraceEntry.Create(
                    ModbusTraceDirection.Receive, response, DescribeResponse(request, response)));
                ValidateResponse(response);
                return response;
            }
            catch (ModbusException ex)
            {
                Traced?.Invoke(ModbusTraceEntry.Create(
                    ModbusTraceDirection.Error, Array.Empty<byte>(), ex.Message));
                lastError = ex;
            }
        }

        throw lastError ?? new ModbusException("Modbus 通信失败。");
    }

    /// <summary>
    /// 把应答帧翻译成便于现场判断的解释文本。
    /// </summary>
    /// <param name="request">对应的请求帧，用于还原读起始地址。</param>
    /// <param name="response">收到的应答帧。</param>
    private static string DescribeResponse(byte[] request, byte[] response)
    {
        if (response.Length < 4)
        {
            return "应答帧长度非法。";
        }

        byte functionCode = response[1];
        if ((functionCode & 0x80) != 0)
        {
            return response.Length >= 5
                ? $"异常应答：功能码 0x{(byte)(functionCode & 0x7F):X2}，异常码 0x{response[2]:X2}"
                : "异常应答帧不完整。";
        }

        if (functionCode == 0x03 && response.Length >= 5)
        {
            int registerCount = response[2] / 2;
            var values = new string[registerCount];
            for (int i = 0; i < registerCount; i++)
            {
                int offset = 3 + i * 2;
                if (offset + 1 >= response.Length)
                {
                    return "读应答帧不完整。";
                }

                values[i] = ((response[offset] << 8) | response[offset + 1]).ToString();
            }

            ushort startAddress = (ushort)((request[2] << 8) | request[3]);
            return $"读应答：起始 #{startAddress}，值 [{string.Join(", ", values)}]";
        }

        if (functionCode == 0x06 && response.Length >= 8)
        {
            ushort address = (ushort)((response[2] << 8) | response[3]);
            ushort value = (ushort)((response[4] << 8) | response[5]);
            return $"写应答回显：#{address} = {value}";
        }

        return $"功能码 0x{functionCode:X2} 应答。";
    }

    /// <summary>
    /// 校验应答帧的地址、CRC 与异常功能码。
    /// </summary>
    private void ValidateResponse(byte[] response)
    {
        if (response.Length < 4)
        {
            throw new ModbusFrameException($"应答帧长度非法（{response.Length} 字节）。");
        }

        if (response[0] != SlaveAddress)
        {
            throw new ModbusFrameException(
                $"应答地址 0x{response[0]:X2} 与目标地址 {SlaveAddress} 不一致，请检查总线上是否有其他设备。");
        }

        if (!Crc16.Verify(response))
        {
            throw new ModbusFrameException("应答 CRC 校验失败，可能存在干扰或波特率不匹配。");
        }

        if ((response[1] & 0x80) != 0)
        {
            throw new ModbusExceptionResponseException((byte)(response[1] & 0x7F), response[2]);
        }
    }
}
