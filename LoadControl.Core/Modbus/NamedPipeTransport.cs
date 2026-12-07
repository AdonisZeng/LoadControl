using System.IO.Pipes;

namespace LoadControl.Core.Modbus;

/// <summary>
/// 基于命名管道的 Modbus RTU 传输链路，用于与设备模拟器进程联调。
/// </summary>
public sealed class NamedPipeTransport : StreamModbusTransport
{
    private readonly string _pipeName;
    private readonly int _connectTimeoutMs;

    /// <summary>
    /// 创建命名管道传输链路。
    /// </summary>
    /// <param name="pipeName">管道名称，需与模拟器参数一致。</param>
    /// <param name="connectTimeoutMs">等待模拟器就绪的最长时间。</param>
    public NamedPipeTransport(string pipeName, int connectTimeoutMs = 3000)
    {
        if (string.IsNullOrWhiteSpace(pipeName))
        {
            throw new ArgumentException("管道名称不能为空。", nameof(pipeName));
        }

        _pipeName = pipeName;
        _connectTimeoutMs = connectTimeoutMs;
    }

    /// <inheritdoc />
    public override string DisplayName => $"模拟器[{_pipeName}]";

    /// <inheritdoc />
    public override void Open()
    {
        Close();

        var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.None);
        pipe.Connect(_connectTimeoutMs);
        Stream = pipe;
    }

    /// <inheritdoc />
    public override void Close()
    {
        Stream?.Dispose();
        Stream = null;
    }
}
