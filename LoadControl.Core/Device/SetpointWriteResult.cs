namespace LoadControl.Core.Device;

/// <summary>
/// 写入设定值后的校验结果。
/// </summary>
/// <param name="Verified">设备是否已确认接受目标设定值。</param>
/// <param name="ExpectedScale">期望写入的刻度值。</param>
/// <param name="DeviceScale">回读到的设备刻度值，未通过校验时代表设备实际采用的值。</param>
public readonly record struct SetpointWriteResult(bool Verified, int ExpectedScale, int DeviceScale);
