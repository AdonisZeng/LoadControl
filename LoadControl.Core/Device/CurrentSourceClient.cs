using LoadControl.Core.Modbus;

namespace LoadControl.Core.Device;

/// <summary>
/// CSM 系列智能电流源的寄存器级客户端，封装说明书中的内部寄存器定义。
/// </summary>
public sealed class CurrentSourceClient
{
    /// <summary>第一通道实时电流值。</summary>
    public const int RegisterActualCurrentCh1 = 0;

    /// <summary>第二通道实时电流值。</summary>
    public const int RegisterActualCurrentCh2 = 1;

    /// <summary>第一通道 SET1 设定值。</summary>
    public const int RegisterSetpointCh1Set1 = 4;

    /// <summary>第二通道 SET1 设定值。</summary>
    public const int RegisterSetpointCh2Set1 = 5;

    /// <summary>第一通道 SET2 设定值。</summary>
    public const int RegisterSetpointCh1Set2 = 8;

    /// <summary>第二通道 SET2 设定值。</summary>
    public const int RegisterSetpointCh2Set2 = 9;

    private readonly ModbusRtuClient _modbus;

    /// <summary>
    /// 创建电流源客户端。
    /// </summary>
    /// <param name="modbus">Modbus RTU 主站。</param>
    public CurrentSourceClient(ModbusRtuClient modbus)
    {
        ArgumentNullException.ThrowIfNull(modbus);
        _modbus = modbus;
    }

    /// <summary>
    /// 量程描述，决定刻度与毫安的换算关系。
    /// </summary>
    public CurrentSourceProfile Profile { get; set; } = new();

    /// <summary>
    /// 目标通道，1 为第一通道，2 为第二通道。
    /// </summary>
    public int Channel { get; set; } = 1;

    /// <summary>
    /// 是否同时写入 SET1 与 SET2 两个设定寄存器。
    /// </summary>
    /// <remarks>
    /// 说明书指出 3/4 脚存在外部输入信号时设备改用 SET2，否则使用 SET1；
    /// 双写可同时覆盖两种现场接线，代价是多一帧报文。
    /// </remarks>
    public bool WriteBothSetpointRegisters { get; set; } = true;

    /// <summary>
    /// 读取当前通道的实时电流。
    /// </summary>
    /// <remarks>
    /// 说明书示例中实时电流寄存器 0 返回 <c>00 64</c> 即表示 100mA，可见该寄存器
    /// 直接以毫安为单位，与设定值寄存器的 0~250 刻度不同；若同样按刻度换算，
    /// 显示值会被放大“满量程/250”倍（CSM-500 为 2 倍），与目标值明显对不上。
    /// </remarks>
    /// <returns>实时电流（mA）。</returns>
    public int ReadActualMilliAmp()
    {
        ushort[] values = _modbus.ReadHoldingRegisters((ushort)ActualCurrentRegister, 1);
        return values[0];
    }

    /// <summary>
    /// 读取当前通道已保存的设定值刻度。
    /// </summary>
    /// <returns>设定值刻度。</returns>
    public int ReadSetpointScale()
    {
        int set1 = ReadRegister(SetpointRegisterSet1);
        if (set1 != 0)
        {
            return set1;
        }

        // SET1 为 0 时设备可能正处于外部信号模式而改用 SET2，回退读取以免开机状态失真
        int set2 = ReadRegister(SetpointRegisterSet2);
        return set2 != 0 ? set2 : set1;
    }

    /// <summary>
    /// 写入设定值，并按需回读校验。
    /// </summary>
    /// <param name="scale">目标刻度值。</param>
    /// <param name="verify">是否回读校验。</param>
    /// <returns>写入校验结果。</returns>
    public SetpointWriteResult WriteSetpointScale(int scale, bool verify)
    {
        int clamped = Math.Clamp(scale, 0, CurrentSourceProfile.ScaleMax);
        ushort value = (ushort)clamped;

        _modbus.WriteSingleRegister((ushort)SetpointRegisterSet1, value);
        if (WriteBothSetpointRegisters)
        {
            _modbus.WriteSingleRegister((ushort)SetpointRegisterSet2, value);
        }

        if (!verify)
        {
            return new SetpointWriteResult(true, clamped, clamped);
        }

        // 两个设定寄存器中只要有一个与目标一致即认为设备已接受，双写策略下二者本应相同
        int readSet1 = ReadRegister(SetpointRegisterSet1);
        int readSet2 = ReadRegister(SetpointRegisterSet2);
        bool accepted = readSet1 == clamped || readSet2 == clamped;
        return new SetpointWriteResult(accepted, clamped, accepted ? clamped : readSet1);
    }

    /// <summary>
    /// 读取指定寄存器。
    /// </summary>
    private int ReadRegister(int register)
    {
        ushort[] values = _modbus.ReadHoldingRegisters((ushort)register, 1);
        return values[0];
    }

    /// <summary>
    /// 当前通道对应的实时电流寄存器。
    /// </summary>
    private int ActualCurrentRegister => Channel == 2 ? RegisterActualCurrentCh2 : RegisterActualCurrentCh1;

    /// <summary>
    /// 当前通道对应的 SET1 设定寄存器。
    /// </summary>
    private int SetpointRegisterSet1 => Channel == 2 ? RegisterSetpointCh2Set1 : RegisterSetpointCh1Set1;

    /// <summary>
    /// 当前通道对应的 SET2 设定寄存器。
    /// </summary>
    private int SetpointRegisterSet2 => Channel == 2 ? RegisterSetpointCh2Set2 : RegisterSetpointCh1Set2;
}
