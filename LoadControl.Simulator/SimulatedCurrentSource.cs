using LoadControl.Core.Modbus;

namespace LoadControl.Simulator;

/// <summary>
/// 模拟的 CSM 电流源内部寄存器模型。
/// </summary>
public sealed class SimulatedCurrentSource
{
    private const int RegisterCount = 12;

    private readonly int[] _registers = new int[RegisterCount];
    private readonly int _lagMs;
    private double _actualCh1;
    private double _actualCh2;
    private DateTime _lastUpdate = DateTime.UtcNow;

    /// <summary>
    /// 创建模拟设备。
    /// </summary>
    /// <param name="lagMs">输出电流的一阶滞后时间常数，0 表示立即跟随。</param>
    public SimulatedCurrentSource(int lagMs)
    {
        _lagMs = lagMs;
    }

    /// <summary>从站地址。</summary>
    public byte SlaveAddress { get; set; } = 1;

    /// <summary>是否模拟 3/4 脚存在外部输入信号，此时设备只采用 SET2。</summary>
    public bool ExternalSignalPresent { get; set; }

    /// <summary>
    /// 处理一帧请求并生成应答。
    /// </summary>
    /// <param name="request">完整的请求帧。</param>
    /// <param name="response">生成的应答帧。</param>
    /// <returns>需要应答时返回 true。</returns>
    public bool TryHandle(byte[] request, out byte[] response)
    {
        response = Array.Empty<byte>();

        if (request.Length < 8 || !Crc16.Verify(request))
        {
            // 校验码错误的报文按噪声丢弃，与真实设备的常见行为一致
            return false;
        }

        byte address = request[0];
        byte functionCode = request[1];
        ushort registerAddress = (ushort)((request[2] << 8) | request[3]);
        ushort value = (ushort)((request[4] << 8) | request[5]);

        if (address != SlaveAddress)
        {
            // 总线上其他从站的报文不予回应
            return false;
        }

        UpdateActual();

        switch (functionCode)
        {
            case 0x03:
                response = BuildReadResponse(registerAddress, value);
                return true;
            case 0x06:
                response = BuildWriteResponse(registerAddress, value);
                return true;
            default:
                response = BuildExceptionResponse(functionCode);
                return true;
        }
    }

    /// <summary>
    /// 构造读寄存器应答。
    /// </summary>
    private byte[] BuildReadResponse(ushort startAddress, ushort count)
    {
        if (count == 0 || count > 125)
        {
            return BuildExceptionResponse(0x03);
        }

        var body = new List<byte> { SlaveAddress, 0x03, (byte)(count * 2) };
        for (int i = 0; i < count; i++)
        {
            int index = startAddress + i;
            int registerValue = index >= 0 && index < RegisterCount ? _registers[index] : 0;
            body.Add((byte)(registerValue >> 8));
            body.Add((byte)(registerValue & 0xFF));
        }

        return Crc16.AppendCrc(body.ToArray());
    }

    /// <summary>
    /// 构造写单寄存器应答，写入后立即生效。
    /// </summary>
    private byte[] BuildWriteResponse(ushort registerAddress, ushort value)
    {
        if (registerAddress < RegisterCount)
        {
            _registers[registerAddress] = value;
        }

        UpdateActual();

        byte[] body =
        {
            SlaveAddress, 0x06,
            (byte)(registerAddress >> 8), (byte)(registerAddress & 0xFF),
            (byte)(value >> 8), (byte)(value & 0xFF),
        };

        return Crc16.AppendCrc(body);
    }

    /// <summary>
    /// 构造异常应答。
    /// </summary>
    private byte[] BuildExceptionResponse(byte functionCode)
    {
        byte[] body = { SlaveAddress, (byte)(functionCode | 0x80), 0x01 };
        return Crc16.AppendCrc(body);
    }

    /// <summary>
    /// 按一阶滞后更新实时电流寄存器。
    /// </summary>
    private void UpdateActual()
    {
        double elapsed = (DateTime.UtcNow - _lastUpdate).TotalSeconds;
        _lastUpdate = DateTime.UtcNow;

        double targetCh1 = EffectiveSetpointCh1;
        double targetCh2 = EffectiveSetpointCh2;

        if (_lagMs <= 0)
        {
            _actualCh1 = targetCh1;
            _actualCh2 = targetCh2;
        }
        else
        {
            double alpha = 1 - Math.Exp(-elapsed / (_lagMs / 1000.0));
            _actualCh1 += (targetCh1 - _actualCh1) * alpha;
            _actualCh2 += (targetCh2 - _actualCh2) * alpha;
        }

        _registers[0] = (int)Math.Round(_actualCh1);
        _registers[1] = (int)Math.Round(_actualCh2);
    }

    /// <summary>第一通道当前生效的设定值。</summary>
    private int EffectiveSetpointCh1 => ExternalSignalPresent ? _registers[8] : _registers[4];

    /// <summary>第二通道当前生效的设定值。</summary>
    private int EffectiveSetpointCh2 => ExternalSignalPresent ? _registers[9] : _registers[5];
}
