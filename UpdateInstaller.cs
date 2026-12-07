using System.Diagnostics;

namespace LoadControl;

/// <summary>
/// 更新器：新版本 exe 以 --apply-update 参数启动后，
/// 等待旧进程退出、原子替换目标 exe，再重新启动程序。
/// </summary>
/// <remarks>
/// Windows 不允许覆盖正在运行的 exe，替换动作必须交给独立进程完成。
/// 这里直接复用下载的新版本 exe 充当更新器，既不用额外打包安装器，
/// 也避免依赖 cmd / PowerShell 脚本与路径转义。
/// </remarks>
internal static class UpdateInstaller
{
    private const string ApplySwitch = "--apply-update";
    private const int OldProcessWaitMs = 60_000;
    private const int ReplaceRetryCount = 30;
    private const int ReplaceRetryDelayMs = 200;

    /// <summary>
    /// 更新包下载根目录。
    /// </summary>
    private static string UpdateRoot =>
        Path.Combine(Path.GetTempPath(), "LoadControl", "updates");

    /// <summary>
    /// 生成指定版本的更新包临时路径。
    /// </summary>
    /// <param name="version">目标版本。</param>
    /// <returns>更新包保存路径。</returns>
    public static string CreateDownloadPath(Version version)
    {
        return Path.Combine(UpdateRoot, version.ToString(3), "LoadControl.exe");
    }

    /// <summary>
    /// 用已下载的新版本 exe 启动更新器进程。
    /// </summary>
    /// <param name="downloadedExe">已下载的新版本 exe。</param>
    /// <exception cref="InvalidOperationException">无法确定当前程序路径。</exception>
    public static void Launch(string downloadedExe)
    {
        string targetExe = Environment.ProcessPath
                           ?? throw new InvalidOperationException("无法确定当前程序路径。");

        var startInfo = new ProcessStartInfo(downloadedExe)
        {
            // 目标路径可能含空格，整体加引号后由系统命令行解析
            Arguments = ApplySwitch + " \"" + targetExe + "\" " + Environment.ProcessId,
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(downloadedExe) ?? Environment.CurrentDirectory,
        };

        Process.Start(startInfo);
    }

    /// <summary>
    /// 如果当前进程以更新器模式启动，则执行安装。
    /// </summary>
    /// <param name="args">命令行参数。</param>
    /// <returns>处于更新器模式时返回 true，调用方不应再启动界面。</returns>
    public static bool TryRunApplyMode(string[] args)
    {
        if (args.Length < 3
            || !string.Equals(args[0], ApplySwitch, StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(args[2], out int oldProcessId))
        {
            return false;
        }

        Apply(args[1], oldProcessId);
        return true;
    }

    /// <summary>
    /// 清理上次更新遗留的临时文件。
    /// </summary>
    /// <remarks>
    /// 更新器可能仍在退出过程中占用 exe，删除失败时留到下次启动再清。
    /// </remarks>
    public static void CleanupStaleDownloads()
    {
        try
        {
            if (Directory.Exists(UpdateRoot))
            {
                Directory.Delete(UpdateRoot, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("清理更新临时文件失败：" + ex.Message);
        }
    }

    /// <summary>
    /// 等待旧进程退出并替换目标 exe，成功后启动新版本。
    /// </summary>
    /// <param name="targetExe">需要被替换的程序路径。</param>
    /// <param name="oldProcessId">旧进程号。</param>
    private static void Apply(string targetExe, int oldProcessId)
    {
        if (!WaitForExit(oldProcessId))
        {
            AppLog.Warn("等待旧进程退出超时，放弃本次更新。");
            return;
        }

        string self = Environment.ProcessPath ?? string.Empty;
        if (self.Length == 0)
        {
            AppLog.Error("无法定位更新器自身路径，放弃本次更新。");
            return;
        }

        // 先拷到同目录暂存名再 Move 覆盖：同卷 Move 的替换是原子的，
        // 避免直接覆盖写到一半时断电或异常把旧版本也一起破坏
        string staging = targetExe + ".new";
        bool replaced = false;
        for (int attempt = 0; attempt < ReplaceRetryCount; attempt++)
        {
            try
            {
                File.Copy(self, staging, overwrite: true);
                File.Move(staging, targetExe, overwrite: true);
                replaced = true;
                break;
            }
            catch (UnauthorizedAccessException ex)
            {
                // 目录不可写时重试没有意义，直接走失败提示
                AppLog.Error("替换程序文件失败（权限不足）", ex);
                break;
            }
            catch (IOException)
            {
                // 旧进程刚退出或杀软扫描时目标可能短暂被占用，稍后重试
                Thread.Sleep(ReplaceRetryDelayMs);
            }
        }

        if (!replaced)
        {
            TryDelete(staging);
            AppLog.Error("替换程序文件失败：" + targetExe);
            MessageBox.Show(
                "更新安装失败：无法写入 " + targetExe + "。\n"
                + "请关闭占用该文件的程序或以管理员身份运行后重试。",
                "LoadControl 更新",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);

            // 旧版本文件仍然完好，重新拉起它，避免程序直接从用户眼前消失
            TryStart(targetExe);
            return;
        }

        AppLog.Info("更新文件替换完成：" + targetExe);
        TryStart(targetExe);
        ScheduleSelfDelete(self);
    }

    /// <summary>
    /// 等待指定进程退出。
    /// </summary>
    /// <param name="processId">进程号。</param>
    /// <returns>进程已退出返回 true，等待超时返回 false。</returns>
    private static bool WaitForExit(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            return process.WaitForExit(OldProcessWaitMs);
        }
        catch (ArgumentException)
        {
            // 进程已经退出时 GetProcessById 会抛此异常
            return true;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    /// <summary>
    /// 启动目标程序，失败时给出提示。
    /// </summary>
    /// <param name="targetExe">程序路径。</param>
    private static void TryStart(string targetExe)
    {
        try
        {
            Process.Start(new ProcessStartInfo(targetExe)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(targetExe) ?? Environment.CurrentDirectory,
            });
        }
        catch (Exception ex)
        {
            AppLog.Error("启动程序失败", ex);
            MessageBox.Show(
                "更新已安装，但自动启动失败：" + ex.Message + "\n请手动运行 " + targetExe + "。",
                "LoadControl 更新",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    /// <summary>
    /// 安排删除临时目录中的更新器自身。
    /// </summary>
    /// <param name="selfPath">更新器 exe 路径。</param>
    /// <remarks>
    /// 运行中的 exe 无法自删，交给 cmd 在本进程退出后执行；
    /// 清理失败只会残留一个临时文件，不影响下次更新。
    /// </remarks>
    private static void ScheduleSelfDelete(string selfPath)
    {
        try
        {
            string command = "/c ping -n 3 127.0.0.1 >nul & del /q \"" + selfPath + "\"";
            Process.Start(new ProcessStartInfo("cmd.exe", command)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            });
        }
        catch (Exception ex)
        {
            AppLog.Warn("安排清理更新器临时文件失败：" + ex.Message);
        }
    }

    /// <summary>
    /// 尽力删除文件，失败不阻断流程。
    /// </summary>
    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception)
        {
            // 删除失败只会留下临时文件，不影响更新结果
        }
    }
}
