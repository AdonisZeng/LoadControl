namespace LoadControl.Core.Device;

/// <summary>
/// 电流源的量程描述，负责把设备内部的 0~250 刻度换算成实际毫安。
/// </summary>
/// <remarks>
/// 说明书 P01/P02 的调节范围为 0~250，且 250 对应最大电流，因此内部寄存器使用的是
/// 与旋钮一致的刻度值而非毫安；毫安 = 刻度 / 250 × 满量程。
/// </remarks>
public sealed class CurrentSourceProfile
{
    /// <summary>
    /// 设备内部刻度上限，对应旋钮的最大档位与最大输出电流。
    /// </summary>
    public const int ScaleMax = 250;

    /// <summary>
    /// 设备型号名称。
    /// </summary>
    public string ModelName { get; set; } = "CSM-500";

    /// <summary>
    /// 当前量程下的满量程电流（mA）。S1 拨码 OFF 时为型号额定值，ON 时为其一半。
    /// </summary>
    public double FullScaleMilliAmp { get; set; } = 500;

    /// <summary>
    /// 每档（1 个刻度）对应的电流增量（mA）。
    /// </summary>
    public double MilliAmpPerScale => FullScaleMilliAmp / ScaleMax;

    /// <summary>
    /// 把刻度值换算为毫安。
    /// </summary>
    /// <param name="scale">设备内部刻度。</param>
    /// <returns>对应的电流（mA）。</returns>
    public double ScaleToMilliAmp(int scale)
    {
        return Clamp(scale, 0, ScaleMax) * MilliAmpPerScale;
    }

    /// <summary>
    /// 把毫安换算为刻度值。
    /// </summary>
    /// <param name="milliAmp">目标电流（mA）。</param>
    /// <returns>对应的刻度值，超出量程时按边界截断。</returns>
    public int MilliAmpToScale(double milliAmp)
    {
        if (MilliAmpPerScale <= 0)
        {
            return 0;
        }

        double scale = milliAmp / MilliAmpPerScale;
        int rounded = (int)Math.Round(scale, MidpointRounding.AwayFromZero);
        return Clamp(rounded, 0, ScaleMax);
    }

    /// <summary>
    /// 把数值限制在给定区间内。
    /// </summary>
    private static int Clamp(int value, int min, int max)
    {
        if (value < min)
        {
            return min;
        }

        return value > max ? max : value;
    }
}
