namespace LoadControl.Core.Device;

/// <summary>
/// 斜坡控制器：把目标刻度转换成受最大变化率约束的下发序列。
/// </summary>
public sealed class SetpointController
{
    private readonly CurrentSourceProfile _profile;

    /// <summary>
    /// 创建斜坡控制器。
    /// </summary>
    /// <param name="profile">量程描述。</param>
    public SetpointController(CurrentSourceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profile = profile;
    }

    /// <summary>
    /// 目标刻度值。
    /// </summary>
    public int TargetScale { get; set; }

    /// <summary>
    /// 已成功下发给设备的刻度值。
    /// </summary>
    public int AppliedScale { get; private set; }

    /// <summary>
    /// 允许的最大变化率（mA/s）。
    /// </summary>
    public double RampMilliAmpPerSecond { get; set; } = 200;

    /// <summary>
    /// 计算本次推进应下发的刻度值。
    /// </summary>
    /// <param name="elapsed">距离上次推进经过的时间。</param>
    /// <returns>需要下发的刻度值；无需下发时返回 <c>null</c>。</returns>
    public int? NextScaleToApply(TimeSpan elapsed)
    {
        if (elapsed <= TimeSpan.Zero)
        {
            return null;
        }

        int remaining = TargetScale - AppliedScale;
        if (remaining == 0)
        {
            return null;
        }

        double scalePerSecond = _profile.MilliAmpPerScale > 0
            ? RampMilliAmpPerSecond / _profile.MilliAmpPerScale
            : double.PositiveInfinity;

        int maxDelta = (int)Math.Floor(scalePerSecond * elapsed.TotalSeconds);
        if (maxDelta < 1)
        {
            // 速率极低时也要保证能推进，否则目标值与实际值之间会永久僵持
            maxDelta = 1;
        }

        int next = Math.Abs(remaining) <= maxDelta
            ? TargetScale
            : AppliedScale + Math.Sign(remaining) * maxDelta;

        return next == AppliedScale ? null : next;
    }

    /// <summary>
    /// 标记一次成功下发。
    /// </summary>
    /// <param name="scale">已下发的刻度值。</param>
    public void MarkApplied(int scale)
    {
        AppliedScale = scale;
    }

    /// <summary>
    /// 直接把已下发值对齐到目标值，用于跳过斜坡的场景。
    /// </summary>
    public void SyncToTarget()
    {
        AppliedScale = TargetScale;
    }
}
