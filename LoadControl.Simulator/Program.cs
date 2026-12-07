using System.IO.Pipes;

namespace LoadControl.Simulator;

/// <summary>
/// CSM 智能电流源 Modbus 模拟器，通过命名管道提供 RTU 帧服务。
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        SimulatorOptions options = SimulatorOptions.Parse(args);
        var device = new SimulatedCurrentSource(options.LagMs)
        {
            SlaveAddress = options.SlaveAddress,
            ExternalSignalPresent = options.ExternalSignalPresent,
        };

        using var server = new NamedPipeServerStream(
            options.PipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous);

        Console.WriteLine("CSM 智能电流源模拟器已启动");
        Console.WriteLine("  管道名称: " + options.PipeName);
        Console.WriteLine("  从站地址: " + options.SlaveAddress);
        Console.WriteLine("  满量程  : " + options.FullScaleMilliAmp + " mA");
        Console.WriteLine("  外部信号: " + (options.ExternalSignalPresent ? "有（设备只采用 SET2）" : "无（设备只采用 SET1）"));
        Console.WriteLine("  故障注入: 丢包 " + options.DropRate + "，CRC 错误 " + options.CrcErrorRate + "，延迟 " + options.DelayMs + " ms");
        Console.WriteLine("等待上位机连接...");

        var random = new Random();

        while (true)
        {
            server.WaitForConnection();
            Console.WriteLine("[模拟器] 上位机已连接。");

            try
            {
                ServeClient(server, device, options, random);
            }
            catch (IOException)
            {
                // 上位机异常断开，重新等待连接即可
            }
            catch (ObjectDisposedException)
            {
                return 0;
            }

            Console.WriteLine("[模拟器] 上位机已断开。");
        }
    }

    /// <summary>
    /// 处理单个客户端的请求循环。
    /// </summary>
    private static void ServeClient(NamedPipeServerStream server, SimulatedCurrentSource device, SimulatorOptions options, Random random)
    {
        byte[] request = new byte[8];

        while (true)
        {
            if (!ReadExact(server, request, request.Length))
            {
                return;
            }

            bool hasResponse = device.TryHandle(request, out byte[] response);

            if (hasResponse && random.NextDouble() < options.DropRate)
            {
                Console.WriteLine("[模拟器] 注入故障：丢弃本次应答。");
                hasResponse = false;
            }

            if (!hasResponse)
            {
                continue;
            }

            if (options.DelayMs > 0)
            {
                Thread.Sleep(options.DelayMs);
            }

            if (random.NextDouble() < options.CrcErrorRate)
            {
                response[^1] ^= 0xFF;
                Console.WriteLine("[模拟器] 注入故障：应答 CRC 错误。");
            }

            server.Write(response, 0, response.Length);
            server.Flush();
        }
    }

    /// <summary>
    /// 精确读取指定字节数，返回 false 表示对端已关闭。
    /// </summary>
    private static bool ReadExact(Stream stream, byte[] buffer, int count)
    {
        int read = 0;

        while (read < count)
        {
            int n = stream.Read(buffer, read, count - read);
            if (n <= 0)
            {
                return false;
            }

            read += n;
        }

        return true;
    }
}
