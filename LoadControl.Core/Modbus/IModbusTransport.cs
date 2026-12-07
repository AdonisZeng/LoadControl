namespace LoadControl.Core.Modbus;

/// <summary>
/// Modbus RTU 传输链路抽象，屏蔽串口与命名管道等物理介质的差异。
/// </summary>
public interface IModbusTransport : IDisposable
{
    /// <summary>
    /// 用于界面显示的链路名称。
    /// </summary>
    string DisplayName { get; }

    /// <summary>
    /// 链路是否已就绪。
    /// </summary>
    bool IsOpen { get; }

    /// <summary>
    /// 建立链路。
    /// </summary>
    void Open();

    /// <summary>
    /// 关闭链路，释放底层资源。
    /// </summary>
    void Close();

    /// <summary>
    /// 发送一帧请求并等待对应的一帧应答。
    /// </summary>
    /// <param name="request">完整的请求帧（含 CRC）。</param>
    /// <param name="timeout">等待应答的最长时间。</param>
    /// <returns>完整的应答帧（含 CRC）。</returns>
    byte[] Exchange(byte[] request, TimeSpan timeout);
}
