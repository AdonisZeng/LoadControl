using LoadControl.Core.Modbus;

namespace LoadControl.Core.Device;

/// <summary>
/// 设备会话：持有一条链路并串行化所有设备访问，避免并发读写导致帧交错。
/// </summary>
public sealed partial class DeviceSession : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IModbusTransport? _transport;
    private CurrentSourceClient? _client;

    /// <summary>
    /// 当前是否已连接设备。
    /// </summary>
    public bool IsConnected => _transport is { IsOpen: true } && _client is not null;

    /// <summary>
    /// 链路名称，用于界面显示。
    /// </summary>
    public string DisplayName => _transport?.DisplayName ?? "未连接";

    /// <summary>
    /// 逐帧上报 Modbus 收发过程，供界面显示通讯状况。
    /// </summary>
    /// <remarks>
    /// 事件在后台线程触发，订阅方需自行编组到界面线程；断开连接后不会再产生新事件。
    /// </remarks>
    public event Action<ModbusTraceEntry>? Traced;

    /// <summary>
    /// 目标通道，1 为第一通道，2 为第二通道。
    /// </summary>
    public int Channel
    {
        get => _client?.Channel ?? 1;
        set
        {
            if (_client is not null)
            {
                _client.Channel = value;
            }
        }
    }

    /// <summary>
    /// 建立会话并打开链路。
    /// </summary>
    /// <param name="transport">底层传输链路。</param>
    /// <param name="slaveAddress">从站地址。</param>
    /// <param name="profile">量程描述。</param>
    public void Connect(IModbusTransport transport, byte slaveAddress, CurrentSourceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(profile);

        _gate.Wait();
        try
        {
            DisconnectCore();

            transport.Open();

            var modbus = new ModbusRtuClient(transport) { SlaveAddress = slaveAddress };
            modbus.Traced += OnClientTraced;
            _transport = transport;
            _client = new CurrentSourceClient(modbus) { Profile = profile };
        }
        catch
        {
            transport.Dispose();
            _transport = null;
            _client = null;
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// 断开会话并释放链路。
    /// </summary>
    public void Disconnect()
    {
        _gate.Wait();
        try
        {
            DisconnectCore();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// 读取当前通道的实时电流（mA）。
    /// </summary>
    public Task<int> ReadActualMilliAmpAsync(CancellationToken cancellationToken = default)
    {
        return RunAsync(cancellationToken, client => client.ReadActualMilliAmp());
    }

    /// <summary>
    /// 读取设备当前设定值刻度。
    /// </summary>
    public Task<int> ReadSetpointScaleAsync(CancellationToken cancellationToken = default)
    {
        return RunAsync(cancellationToken, client => client.ReadSetpointScale());
    }

    /// <summary>
    /// 写入设定值。
    /// </summary>
    /// <param name="scale">目标刻度值。</param>
    /// <param name="verify">是否回读校验。</param>
    public Task<SetpointWriteResult> WriteSetpointScaleAsync(int scale, bool verify, CancellationToken cancellationToken = default)
    {
        return RunAsync(cancellationToken, client => client.WriteSetpointScale(scale, verify));
    }

    /// <summary>
    /// 把客户端的追踪事件转发给界面订阅者。
    /// </summary>
    /// <param name="entry">通讯追踪记录。</param>
    private void OnClientTraced(ModbusTraceEntry entry)
    {
        Traced?.Invoke(entry);
    }

    /// <summary>
    /// 关闭链路并清理状态。
    /// </summary>
    private void DisconnectCore()
    {
        _client = null;

        if (_transport is null)
        {
            return;
        }

        try
        {
            _transport.Close();
        }
        catch (Exception)
        {
            // 关闭失败不应阻断界面退出的流程
        }
        finally
        {
            _transport.Dispose();
            _transport = null;
        }
    }

    /// <summary>
    /// 串行执行一次设备访问。
    /// </summary>
    private async Task<T> RunAsync<T>(CancellationToken cancellationToken, Func<CurrentSourceClient, T> action)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            CurrentSourceClient client = _client ?? throw new ModbusException("设备尚未连接。");

            // 串口读写是阻塞调用，放到线程池执行以免卡住界面消息循环
            return await Task.Run(() => action(client), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Disconnect();
        _gate.Dispose();
    }
}
