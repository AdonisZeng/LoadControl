using System.IO.Ports;

namespace LoadControl.Core.Modbus;

/// <summary>
/// 基于物理串口（USB-RS485 转换器）的 Modbus RTU 传输链路。
/// </summary>
public sealed class SerialPortTransport : StreamModbusTransport
{
    private readonly SerialPort _port;

    /// <summary>
    /// 创建串口传输链路。
    /// </summary>
    /// <param name="portName">串口号，例如 COM3。</param>
    /// <param name="baudRate">波特率，CSM-500 固定为 19200。</param>
    public SerialPortTransport(string portName, int baudRate = 19200)
    {
        if (string.IsNullOrWhiteSpace(portName))
        {
            throw new ArgumentException("串口号不能为空。", nameof(portName));
        }

        _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
        {
            Handshake = Handshake.None,
            ReadTimeout = 500,
            WriteTimeout = 500,
            DtrEnable = false,
            RtsEnable = false,
        };
    }

    /// <inheritdoc />
    public override string DisplayName => $"{_port.PortName} @ {_port.BaudRate}";

    /// <inheritdoc />
    public override void Open()
    {
        if (!_port.IsOpen)
        {
            _port.Open();
        }

        // 基类以 Stream 是否为 null 判断链路状态并执行收发，漏挂数据流会让所有帧
        // 在 Exchange 里直接以“链路尚未打开”失败，因此打开后必须立即绑定 BaseStream。
        Stream = _port.BaseStream;
    }

    /// <inheritdoc />
    public override void Close()
    {
        if (_port.IsOpen)
        {
            _port.Close();
        }

        Stream = null;
    }

    /// <summary>
    /// 清空串口接收缓冲区。上一次请求超时后缓冲区里可能残留半帧，
    /// 不清理会被下一次 Reads 当成本次应答的前缀，导致帧错位与 CRC 失败。
    /// </summary>
    protected override void DiscardInput()
    {
        if (_port.IsOpen)
        {
            _port.DiscardInBuffer();
        }
    }
}
