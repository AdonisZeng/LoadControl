namespace LoadControl.Simulator;

/// <summary>
/// 模拟器命令行参数。
/// </summary>
public sealed class SimulatorOptions
{
    /// <summary>命名管道名。</summary>
    public string PipeName { get; set; } = "LoadControl.Sim";

    /// <summary>从站地址。</summary>
    public byte SlaveAddress { get; set; } = 1;

    /// <summary>满量程电流（mA）。</summary>
    public int FullScaleMilliAmp { get; set; } = 500;

    /// <summary>是否模拟 3/4 脚外部输入信号（此时设备只采用 SET2）。</summary>
    public bool ExternalSignalPresent { get; set; }

    /// <summary>随机丢弃应答的概率。</summary>
    public double DropRate { get; set; }

    /// <summary>返回错误 CRC 的概率。</summary>
    public double CrcErrorRate { get; set; }

    /// <summary>应答延迟（毫秒）。</summary>
    public int DelayMs { get; set; }

    /// <summary>输出电流的一阶滞后时间常数（毫秒），0 表示立即跟随。</summary>
    public int LagMs { get; set; }

    /// <summary>
    /// 解析命令行参数。
    /// </summary>
    /// <param name="args">命令行参数。</param>
    public static SimulatorOptions Parse(string[] args)
    {
        var options = new SimulatorOptions();

        for (int i = 0; i < args.Length; i++)
        {
            string key = args[i];
            string value = i + 1 < args.Length ? args[i + 1] : string.Empty;

            switch (key)
            {
                case "--pipe":
                    options.PipeName = value;
                    i++;
                    break;
                case "--address":
                    options.SlaveAddress = byte.Parse(value);
                    i++;
                    break;
                case "--full-scale":
                    options.FullScaleMilliAmp = int.Parse(value);
                    i++;
                    break;
                case "--ext-signal":
                    options.ExternalSignalPresent = true;
                    break;
                case "--drop-rate":
                    options.DropRate = double.Parse(value);
                    i++;
                    break;
                case "--crc-error-rate":
                    options.CrcErrorRate = double.Parse(value);
                    i++;
                    break;
                case "--delay-ms":
                    options.DelayMs = int.Parse(value);
                    i++;
                    break;
                case "--lag-ms":
                    options.LagMs = int.Parse(value);
                    i++;
                    break;
                default:
                    break;
            }
        }

        return options;
    }
}
