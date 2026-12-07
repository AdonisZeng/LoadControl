using System.Text.Json;

namespace LoadControl.Core.Settings;

/// <summary>
/// 上位机本地配置，保存通讯参数与操作习惯。
/// </summary>
public sealed class AppSettings
{
    /// <summary>串口号。</summary>
    public string PortName { get; set; } = "COM3";

    /// <summary>波特率，设备固定 19200。</summary>
    public int BaudRate { get; set; } = 19200;

    /// <summary>从站地址，对应设备参数 P03。</summary>
    public int SlaveAddress { get; set; } = 1;

    /// <summary>是否使用内置模拟器链路。</summary>
    public bool UseSimulator { get; set; }

    /// <summary>模拟器命名管道名。</summary>
    public string SimulatorPipeName { get; set; } = "LoadControl.Sim";

    /// <summary>设备型号名称。</summary>
    public string ModelName { get; set; } = "CSM-500";

    /// <summary>满量程电流（mA）。</summary>
    public double FullScaleMilliAmp { get; set; } = 500;

    /// <summary>Ctrl + 方向键的单次步进档数。</summary>
    public int CtrlStep { get; set; } = 10;

    /// <summary>方向键单次步进的电流（mA）。</summary>
    public int KeyStepMilliAmp { get; set; } = 1;

    /// <summary>斜坡最大变化率（mA/s）。</summary>
    public double RampMilliAmpPerSecond { get; set; } = 200;

    /// <summary>写入后是否回读校验。</summary>
    public bool VerifyAfterWrite { get; set; } = true;

    /// <summary>目标通道，1 或 2。</summary>
    public int Channel { get; set; } = 1;

    /// <summary>
    /// 从本地文件读取配置，文件缺失或损坏时返回默认配置。
    /// </summary>
    /// <param name="path">配置文件路径。</param>
    public static AppSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new AppSettings();
            }

            string json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch (Exception)
        {
            // 配置损坏不应阻止程序启动，退回默认值更安全
            return new AppSettings();
        }
    }

    /// <summary>
    /// 保存配置到本地文件。
    /// </summary>
    /// <param name="path">配置文件路径。</param>
    public void Save(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(path, JsonSerializer.Serialize(this, options));
    }
}
