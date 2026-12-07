using System.IO.Ports;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LoadControl;

/// <summary>
/// 一个可用串口条目，附带 USB 转串口芯片类型（如 CH340）供界面显示。
/// </summary>
/// <param name="PortName">端口名，如 COM5。</param>
/// <param name="ChipType">芯片类型简称；原生串口、蓝牙或无法识别时为 null。</param>
internal sealed record SerialPortEntry(string PortName, string? ChipType)
{
    /// <inheritdoc />
    public override string ToString()
    {
        return ChipType is null ? PortName : PortName + " (" + ChipType + ")";
    }
}

/// <summary>
/// 串口枚举器。芯片类型只能靠启发式推断：先看设备描述里的型号关键字，再看 USB VID/PID。
/// 数据来源为 WMI 与注册表双通道——WMI 会被安全策略或服务状态影响，
/// 而注册表总能反映真实安装的端口，两者互补后再与系统可打开端口取交集。
/// </summary>
internal static class SerialPortEnumerator
{
    private const int RegistryScanDepth = 4;

    private static readonly Regex PortInNameRegex =
        new(@"\((COM\d+)\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ComNameRegex =
        new(@"^COM\d+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex VidPidRegex =
        new(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// 驱动通常把型号写进设备描述，优先按关键字采信；长型号排在前面，避免被短前缀抢先匹配。
    /// </summary>
    private static readonly string[] NameKeywords =
    {
        "CH343", "CH342", "CH344", "CH347", "CH341", "CH340",
        "CH9103", "CH9102", "CH9101",
        "CP2102", "CP2105", "CP2108", "CP2101", "CP2103", "CP2104", "CP2109",
        "FT2232", "FT4232", "FT232", "FT231", "FT234",
        "PL2303", "PL2302",
    };

    /// <summary>蓝牙虚拟串口没有 USB VID，只能靠名称识别。</summary>
    private static readonly string[] BluetoothKeywords = { "Bluetooth", "蓝牙" };

    /// <summary>设备描述不含型号时的精确兜底，键为 VID:PID。</summary>
    private static readonly Dictionary<string, string> ChipByVidPid = new()
    {
        ["1A86:7523"] = "CH340",
        ["1A86:5523"] = "CH341",
        ["1A86:55D3"] = "CH343",
        ["1A86:55D4"] = "CH9102",
        ["0403:6001"] = "FT232R",
        ["0403:6010"] = "FT2232",
        ["0403:6011"] = "FT4232",
        ["0403:6014"] = "FT232H",
        ["0403:6015"] = "FT231X",
        ["10C4:EA60"] = "CP2102",
        ["10C4:EA70"] = "CP2105",
        ["10C4:EA71"] = "CP2108",
        ["067B:2303"] = "PL2303",
    };

    /// <summary>只知道厂商、不知道具体型号时的归类标签。</summary>
    private static readonly Dictionary<string, string> ChipByVid = new()
    {
        ["1A86"] = "WCH",
        ["0403"] = "FTDI",
        ["10C4"] = "CP210x",
        ["067B"] = "PL2303",
    };

    /// <summary>
    /// 枚举当前系统可用串口，按 COM 序号升序排列。
    /// </summary>
    /// <returns>串口条目列表，不会为 null。</returns>
    public static IReadOnlyList<SerialPortEntry> Enumerate()
    {
        var found = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string?> item in FromWmi())
        {
            found[item.Key] = item.Value;
        }

        // 系统实际能打开的端口才是最终依据，注册表里还有大量已拔出的历史设备
        string[] present = SerialPort.GetPortNames()
            .Select(p => p.Trim().ToUpperInvariant())
            .Where(p => ComNameRegex.IsMatch(p))
            .Distinct()
            .ToArray();

        if (present.Any(p => !found.ContainsKey(p)))
        {
            foreach (KeyValuePair<string, string?> item in FromRegistry(present))
            {
                if (!found.ContainsKey(item.Key))
                {
                    found[item.Key] = item.Value;
                }
            }
        }

        foreach (string port in present)
        {
            if (!found.ContainsKey(port))
            {
                found[port] = null;
            }
        }

        return found
            .OrderBy(pair => ComIndex(pair.Key))
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new SerialPortEntry(pair.Key, pair.Value))
            .ToList();

        static int ComIndex(string portName)
        {
            return int.TryParse(portName.AsSpan(3), out int index) ? index : int.MaxValue;
        }
    }

    /// <summary>
    /// 通过 WMI 取 PnP 端口设备及其类型。
    /// </summary>
    private static Dictionary<string, string?> FromWmi()
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, DeviceID FROM Win32_PnPEntity WHERE PNPClass = 'Ports'");
            foreach (ManagementBaseObject obj in searcher.Get())
            {
                string name = obj["Name"] as string ?? string.Empty;
                Match match = PortInNameRegex.Match(name);
                if (!match.Success)
                {
                    continue;
                }

                string port = match.Groups[1].Value.ToUpperInvariant();
                string? chip = ResolveChipType(name, obj["DeviceID"] as string);
                if (chip is null)
                {
                    // 未识别时留下原始描述，方便事后确认是原生串口还是没收录的芯片
                    AppLog.Info("串口 " + port + " 类型未识别，设备描述：" + name);
                }

                result[port] = chip;
            }
        }
        catch (Exception ex)
        {
            // 精简版系统、组策略限制或 WMI 服务异常都会走到这里，交给注册表兜底
            AppLog.Warn("WMI 枚举串口失败，改用注册表：" + ex.Message);
            result.Clear();
        }

        return result;
    }

    /// <summary>
    /// 扫描注册表 Enum 下各总线，补齐 WMI 漏掉的端口。
    /// </summary>
    /// <param name="wanted">系统当前实际存在的端口，用于过滤历史残留设备。</param>
    private static Dictionary<string, string?> FromRegistry(IReadOnlyCollection<string> wanted)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        string[] buses =
        {
            @"SYSTEM\CurrentControlSet\Enum\USB",
            @"SYSTEM\CurrentControlSet\Enum\ACPI",
            @"SYSTEM\CurrentControlSet\Enum\ROOT",
            @"SYSTEM\CurrentControlSet\Enum\BTHENUM",
        };

        foreach (string bus in buses)
        {
            try
            {
                using RegistryKey? root = Registry.LocalMachine.OpenSubKey(bus);
                if (root is null)
                {
                    continue;
                }

                foreach (string child in root.GetSubKeyNames())
                {
                    try
                    {
                        using RegistryKey? key = root.OpenSubKey(child);
                        if (key is not null)
                        {
                            ScanNode(key, bus + "\\" + child, 0, wanted, result);
                        }
                    }
                    catch (Exception)
                    {
                        // Enum 下大量设备键受 ACL 保护，读不了就跳过；
                        // 容错必须精确到每个设备，否则一个受限键会中断整条总线。
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn("扫描注册表 " + bus + " 失败：" + ex.Message);
            }
        }

        return result;
    }

    /// <summary>
    /// 递归查找携带 PortName 的设备节点。串口驱动统一把端口号放在 Device Parameters 子键下。
    /// </summary>
    private static void ScanNode(
        RegistryKey key,
        string path,
        int depth,
        IReadOnlyCollection<string> wanted,
        Dictionary<string, string?> output)
    {
        if (TryReadPortName(key, out string port))
        {
            string upper = port.ToUpperInvariant();
            if (wanted.Contains(upper, StringComparer.OrdinalIgnoreCase) && !output.ContainsKey(upper))
            {
                string description = ReadDescription(key) ?? string.Empty;
                string? chip = ResolveChipType(description, path);
                if (chip is null)
                {
                    AppLog.Info("串口 " + upper + " 类型未识别（注册表），设备描述：" + description);
                }

                output[upper] = chip;
            }

            return;
        }

        if (depth >= RegistryScanDepth)
        {
            return;
        }

        string[] children;
        try
        {
            children = key.GetSubKeyNames();
        }
        catch (Exception)
        {
            return;
        }

        foreach (string child in children)
        {
            try
            {
                using RegistryKey? sub = key.OpenSubKey(child);
                if (sub is not null)
                {
                    ScanNode(sub, path + "\\" + child, depth + 1, wanted, output);
                }
            }
            catch (Exception)
            {
                // 同上：单个子键不可读不影响其余设备的匹配
            }
        }
    }

    /// <summary>
    /// 读取设备节点的端口号；无权限或不是串口设备时返回 false。
    /// </summary>
    private static bool TryReadPortName(RegistryKey key, out string portName)
    {
        portName = string.Empty;
        try
        {
            using RegistryKey? parameters = key.OpenSubKey("Device Parameters");
            if (parameters?.GetValue("PortName") is string value && ComNameRegex.IsMatch(value))
            {
                portName = value;
                return true;
            }
        }
        catch (Exception)
        {
            // 访问被拒绝等价于“这里不是可读的串口配置”
        }

        return false;
    }

    /// <summary>
    /// 读取设备节点的可读名称。
    /// </summary>
    private static string? ReadDescription(RegistryKey key)
    {
        return CleanIndirect(key.GetValue("FriendlyName") as string)
               ?? CleanIndirect(key.GetValue("DeviceDesc") as string);
    }

    /// <summary>
    /// 设备描述可能是 "@usbser.inf,%name%;USB-SERIAL CH340" 形式的间接字符串，
    /// 取出分号后的可读文本；拿不到可读部分就返回 null，避免把资源键当成型号。
    /// </summary>
    private static string? CleanIndirect(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        int semicolon = raw.LastIndexOf(';');
        if (semicolon >= 0 && semicolon < raw.Length - 1)
        {
            return raw[(semicolon + 1)..].Trim();
        }

        return raw.StartsWith('@') ? null : raw.Trim();
    }

    /// <summary>
    /// 从设备描述或 VID/PID 推断芯片类型简称。
    /// </summary>
    /// <param name="name">设备描述，可能为空。</param>
    /// <param name="deviceId">设备实例路径，WMI 与注册表两种来源格式都兼容。</param>
    /// <returns>类型简称；蓝牙、原生串口或完全无法识别时返回 null 或归类标签。</returns>
    private static string? ResolveChipType(string name, string? deviceId)
    {
        foreach (string keyword in BluetoothKeywords)
        {
            if (name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return "蓝牙";
            }
        }

        foreach (string keyword in NameKeywords)
        {
            if (name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return keyword;
            }
        }

        if (deviceId is null)
        {
            return null;
        }

        if (deviceId.Contains("BTHENUM", StringComparison.OrdinalIgnoreCase))
        {
            return "蓝牙";
        }

        Match match = VidPidRegex.Match(deviceId);
        if (match.Success)
        {
            string key = match.Groups[1].Value.ToUpperInvariant() + ":" +
                         match.Groups[2].Value.ToUpperInvariant();
            if (ChipByVidPid.TryGetValue(key, out string? exact))
            {
                return exact;
            }

            string vid = key[..4];
            if (ChipByVid.TryGetValue(vid, out string? vendor))
            {
                return vendor;
            }

            // 未知厂商的 USB 转串口，至少标注为 USB 以区别于主板原生串口
            return "USB";
        }

        bool isUsb = deviceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)
                     || deviceId.Contains(@"\Enum\USB\", StringComparison.OrdinalIgnoreCase);
        return isUsb ? "USB" : null;
    }
}
